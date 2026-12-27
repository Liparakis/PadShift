using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Voice.Engines;

namespace PadShift.Platform.Windows.Voice.Tests.Engines;

/// <summary>With a tiny model. The real one is too large for a test.</summary>
public sealed class GraphicsModelTests : IDisposable {
    private readonly string _folder = Directory.CreateTempSubdirectory("padshift-model-").FullName;

    public void Dispose() {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void WeightsGetTheirMeaningBackAndNothingUnusedIsLeft() {
        var weights = Enumerable.Range(0, 2048).Select(i => (byte) i).ToArray();
        File.WriteAllBytes(Path.Combine(_folder, "a.weights"), (byte[]) [9, 9, .. weights]);
        Write(
            [
                Node("DynamicQuantizeMatMul", ["audio_signal", "w", "scale", "zero", "bias"], "x"),
                Node("DynamicQuantizeLinear", ["x"], "x_quantized", "x_scale", "x_zero"),
                Node("MatMulIntegerToFloat", ["x_quantized", "w", "x_scale", "scale", "x_zero", "zero"], "y"),
                Node("Relu", ["y"], "outputs"),
                Node("Relu", ["y"], "nobody"),
                Node("Identity", ["length"], "encoded_lengths")
            ],
            [
                Tensor("w", 2, [2048], [Entry("location", "a.weights"), Entry("offset", "2"), Entry("length", "2048")]),
                Tensor("scale", 1, [], [new ProtobufField(9, 2, 0, BitConverter.GetBytes(0.5f))]),
                Tensor("zero", 2, [], [new ProtobufField(9, 2, 0, new byte[] { 128 })]),
                Tensor("bias", 1, [1], [new ProtobufField(4, 2, 0, BitConverter.GetBytes(-1e9f))])
            ]
        );

        GraphicsModel.Convert(Path.Combine(_folder, "a.onnx"), Path.Combine(_folder, "b.onnx"));

        var graph = Protobuf.Read(
            Protobuf.Read(File.ReadAllBytes(Path.Combine(_folder, "b.onnx"))).Single(f => f.Number == 7).Data
        );
        var nodes = graph.Where(f => f.Number == 1).Select(f => Protobuf.Read(f.Data)).ToList();
        Assert.Equal(
            ["Cast", "MatMul", "Add", "MatMul", "Relu", "Identity", "Cast"],
            nodes.Select(n => n.Single(f => f.Number == 4).Text)
        );
        Assert.Equal(["x", "w"], nodes[3].Where(f => f.Number == 1).Select(f => f.Text));
        var tensors = graph.Where(f => f.Number == 5).Select(f => Protobuf.Read(f.Data))
                           .ToDictionary(t => t.Single(f => f.Number == 8).Text);
        Assert.Equal(["bias", "w"], tensors.Keys.Order());
        Assert.Equal(Half.MinValue, MemoryMarshal.Read<Half>(tensors["bias"].Single(f => f.Number == 9).Data.Span));
        var halves = MemoryMarshal.Cast<byte, Half>(File.ReadAllBytes(Path.Combine(_folder, "b.weights")));
        Assert.Equal(2048, halves.Length);
        Assert.Equal(
            [(Half) (-64), (Half) (-0.5), (Half) 0, (Half) 63.5], [halves[0], halves[127], halves[128], halves[255]]
        );
    }

    [Fact]
    public void AModelThatIsBuiltInAnotherWayIsRefused() {
        File.WriteAllBytes(Path.Combine(_folder, "a.weights"), []);
        Write([Node("MatMulInteger", ["audio_signal", "w"], "outputs")], []);
        Assert.Throws<InvalidDataException>(() => GraphicsModel.Convert(
                Path.Combine(_folder, "a.onnx"), Path.Combine(_folder, "b.onnx")
            )
        );
    }

    [Theory]
    [InlineData(new byte[] { 0x0A, 0x05, 1 })]
    [InlineData(new byte[] { 0x08 })]
    [InlineData(new byte[] { 0x0F, 1 })]
    [InlineData(new byte[] { 0x0A, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01 })]
    public void ADamagedFileIsRefused(byte[] message) {
        Assert.Throws<InvalidDataException>(() => Protobuf.Read(message));
    }

    private void Write(ProtobufField[] nodes, ProtobufField[] tensors) {
        File.WriteAllBytes(
            Path.Combine(_folder, "a.onnx"),
            Protobuf.Write([ProtobufField.Of(1, 8), ProtobufField.Of(7, [.. nodes, .. tensors])])
        );
    }

    private static ProtobufField Node(string operation, string[] inputs, params string[] outputs) {
        return ProtobufField.Of(
            1,
            [
                .. inputs.Select(i => ProtobufField.Of(1, i)), .. outputs.Select(o => ProtobufField.Of(2, o)),
                ProtobufField.Of(4, operation)
            ]
        );
    }

    private static ProtobufField Tensor(string name, int type, long[] sizes, ProtobufField[] data) {
        return ProtobufField.Of(
            5,
            [
                .. sizes.Select(s => ProtobufField.Of(1, s)), ProtobufField.Of(2, type), ProtobufField.Of(8, name),
                .. data
            ]
        );
    }

    private static ProtobufField Entry(string key, string value) {
        return ProtobufField.Of(
            13, [ProtobufField.Of(1, key), ProtobufField.Of(2, value)]
        );
    }
}
