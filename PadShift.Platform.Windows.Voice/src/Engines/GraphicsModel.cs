using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>
///     Writes a prepared encoder again for a graphics card. Ours calculates with 8 bit numbers, which is fast on a
///     processor and slow on a
///     graphics card. This puts the weights back to what they stand for, as 16 bit floating point numbers.
/// </summary>
/// <remarks>
///     Only knows what our one model contains. The numbers of the fields are from
///     https://github.com/onnx/onnx/blob/main/onnx/onnx.proto:
///     a graph has nodes (1), weights (5) and types it can work out itself (13). A node has inputs (1), outputs (2), an
///     operation (4) and
///     attributes (5). Weights have sizes (1), a type (2), a name (8), and their data as floating point numbers (4), whole
///     numbers (5),
///     bytes (9) or a place in another file (13, 14).
/// </remarks>
internal sealed class GraphicsModel {
    private const int FloatType = 1, ByteType = 2, HalfType = 10, Smallest = 1024, Page = 4096;

    private const string Input = "audio_signal",
        Output = "outputs",
        HalfInput = "half_input",
        HalfOutput = "half_output";

    private readonly Dictionary<string, Node> _makers = [];
    private readonly List<Node> _nodes;
    private readonly Dictionary<string, byte[]> _restored = [];
    private readonly FileStream _source, _target;
    private readonly Dictionary<string, List<Node>> _users = [];

    private readonly Dictionary<string, Weights> _weights;

    private GraphicsModel(List<ProtobufField> graph, FileStream source, FileStream target) {
        (_source, _target) = (source, target);
        _weights = graph.Where(f => f.Number == 5).Select(f => new Weights(Protobuf.Read(f.Data)))
                        .ToDictionary(w => w.Name);
        _nodes = [.. graph.Where(f => f.Number == 1).Select(f => new Node(Protobuf.Read(f.Data)))];
        foreach (var node in _nodes) {
            foreach (var output in node.Outputs) _makers[output] = node;
            foreach (var input in node.Inputs)
                (_users.TryGetValue(input, out var users) ? users : _users[input] = []).Add(node);
        }
    }

    /// <param name="source">
    ///     A model made by <see cref="OnnxModel.Prepare" />, with its weights beside it. The new one gets
    ///     them beside it too.
    /// </param>
    /// <exception cref="InvalidDataException">It is not built as expected.</exception>
    public static void Convert(string source, string target) {
        var model = Protobuf.Read(File.ReadAllBytes(source));
        var graph = Protobuf.Read(model.Single(f => f.Number == 7).Data);
        using var from = File.OpenRead(Path.ChangeExtension(source, ".weights"));
        using var to = File.Create(Path.ChangeExtension(target, ".weights"));
        var converted = new GraphicsModel(graph, from, to).Convert(Path.GetFileName(to.Name));
        // Only the sets of functions that are used. An older library does not know the newest version of the others.
        var sets = model.Where(f =>
            f.Number == 8 && Protobuf.Read(f.Data).FirstOrDefault(d => d.Number == 1).Text is "" or "com.microsoft"
        );
        File.WriteAllBytes(
            target,
            Protobuf.Write(
                [
                    .. model.Where(f => f.Number is not (7 or 8)), .. sets,
                    ProtobufField.Of(7, [.. converted, .. graph.Where(f => f.Number is not (1 or 5 or 13))])
                ]
            )
        );
    }

    private List<ProtobufField> Convert(string weightsName) {
        List<Node> nodes = [
            Cast(Input, HalfInput, HalfType), .. _nodes.SelectMany(Rewrite).Select(n => n.WithHalves()),
            Cast(HalfOutput, Output, FloatType)
        ];
        nodes = WithoutUnused(nodes);
        var used = nodes.SelectMany(n => n.Inputs).ToHashSet();
        return [
            .. nodes.Select(n => ProtobufField.Of(1, n.Fields)),
            .. _weights.Values.Where(w => used.Contains(w.Name))
                       .Select(w => ProtobufField.Of(5, Store(w, weightsName)))
        ];
    }

    private IEnumerable<Node> Rewrite(Node node) {
        switch (node.Operation) {
            // What goes in, weights, their scale, their zero point, and what is added at the end.
            case "DynamicQuantizeMatMul":
                Restore(node.Inputs[1], node.Inputs[2], node.Inputs[3]);
                if (node.Inputs is not [_, _, _, _, { Length: > 0 } added])
                    return [Node.Of("MatMul", [node.Inputs[0], node.Inputs[1]], node.Outputs[0])];
                var product = node.Outputs[0] + "_product";
                return [
                    Node.Of("MatMul", [node.Inputs[0], node.Inputs[1]], product),
                    Node.Of("Add", [product, added], node.Outputs[0])
                ];
            case "MatMulIntegerToFloat" when node.Inputs.Count == 6:
                Restore(node.Inputs[1], node.Inputs[3], node.Inputs[5]);
                return [Node.Of("MatMul", [BeforeQuantizing(node.Inputs[0]), node.Inputs[1]], node.Outputs[0])];
            // The result is turned into a normal number, and scaled by the product of both scales.
            case "ConvInteger":
                var number = _users[node.Outputs[0]].Single().Outputs[0];
                var scaled = _users[number].Single();
                var scales = _makers[scaled.Inputs.Single(i => i != number)];
                Restore(node.Inputs[1], scales.Inputs.Single(_weights.ContainsKey), node.Inputs[3]);
                scaled.IsReplaced = true;
                return [
                    Node.Of(
                        "Conv", [BeforeQuantizing(node.Inputs[0]), node.Inputs[1]], scaled.Outputs[0],
                        node.Fields.Where(f => f.Number == 5)
                    )
                ];
            case "MatMulInteger" or "MatMulIntegerToFloat":
                throw new InvalidDataException("The model is not built as expected.");
            default:
                return node.IsReplaced ? [] : [node];
        }
    }

    private string BeforeQuantizing(string quantized) {
        return _makers[quantized] is { Operation: "DynamicQuantizeLinear" } maker
            ? maker.Inputs[0]
            : throw new InvalidDataException("The model is not built as expected.");
    }

    // One scale and zero point for all.
    private void Restore(string name, string scale, string zero) {
        if (_restored.ContainsKey(name)) return;
        var scales = MemoryMarshal.Cast<byte, float>(Load(_weights[scale]));
        var zeros = Load(_weights[zero]);
        if (scales.Length != 1 || zeros.Length != 1 || _weights[name].Type != ByteType)
            throw new InvalidDataException("The model is not built as expected.");
        var halves = new byte[256 * 2];
        for (var i = 0; i < 256; i++)
            MemoryMarshal.Cast<byte, Half>(halves.AsSpan())[i] = (Half) ((i - zeros[0]) * scales[0]);
        _restored[name] = halves;
    }

    private byte[] Load(Weights weights) {
        if (weights.Data is { } data) return data;
        var loaded = new byte[weights.Length];
        _source.Position = weights.Offset;
        _source.ReadExactly(loaded);
        return loaded;
    }

    private List<ProtobufField> Store(Weights weights, string file) {
        var data = Load(weights);
        var type = weights.Type == FloatType || _restored.ContainsKey(weights.Name) ? HalfType : weights.Type;
        if (_restored.TryGetValue(weights.Name, out var table)) {
            var halves = new byte[data.Length * 2];
            var meanings = MemoryMarshal.Cast<byte, ushort>(table);
            var target = MemoryMarshal.Cast<byte, ushort>(halves.AsSpan());
            for (var i = 0; i < data.Length; i++) target[i] = meanings[data[i]];
            data = halves;
        } else if (weights.Type == FloatType) data = ToHalves(data);

        List<ProtobufField> fields = [
            .. weights.Sizes.Select(s => ProtobufField.Of(1, s)), ProtobufField.Of(2, type),
            ProtobufField.Of(8, weights.Name)
        ];
        if (data.Length < Smallest) return [.. fields, new ProtobufField(9, 2, 0, data)];
        _target.Position = (_target.Position + Page - 1) / Page * Page;
        var offset = _target.Position;
        _target.Write(data);
        return [
            .. fields, Place("location", file), Place("offset", $"{offset}"), Place("length", $"{data.Length}"),
            ProtobufField.Of(14, 1)
        ];
    }

    private static ProtobufField Place(string key, string value) {
        return ProtobufField.Of(
            13, [ProtobufField.Of(1, key), ProtobufField.Of(2, value)]
        );
    }

    private static byte[] ToHalves(ReadOnlySpan<byte> floats) {
        var from = MemoryMarshal.Cast<byte, float>(floats);
        var halves = new byte[floats.Length / 2];
        var to = MemoryMarshal.Cast<byte, Half>(halves.AsSpan());
        // Masks use numbers that are too large. The largest one there is does the same.
        for (var i = 0; i < from.Length; i++)
            to[i] = (Half) Math.Clamp(from[i], (float) Half.MinValue, (float) Half.MaxValue);
        return halves;
    }

    private static Node Cast(string input, string output, int type) {
        return Node.Of(
            "Cast", [input], output,
            [ProtobufField.Of(5, [ProtobufField.Of(1, "to"), ProtobufField.Of(3, type), ProtobufField.Of(20, 2)])]
        );
    }

    // Nodes come after those they need, so going backwards once is enough.
    private static List<Node> WithoutUnused(List<Node> nodes) {
        var (used, kept) = (new HashSet<string> { Output, "encoded_lengths" }, new List<Node>());
        foreach (var node in Enumerable.Reverse(nodes)) {
            if (!node.Outputs.Any(used.Contains)) continue;
            used.UnionWith(node.Inputs);
            kept.Add(node);
        }

        kept.Reverse();
        return kept;
    }

    private sealed class Node(List<ProtobufField> fields) {
        public List<ProtobufField> Fields { get; } = fields;
        public List<string> Inputs { get; } = [.. fields.Where(f => f.Number == 1).Select(f => f.Text)];
        public List<string> Outputs { get; } = [.. fields.Where(f => f.Number == 2).Select(f => f.Text)];
        public string Operation { get; } = fields.First(f => f.Number == 4).Text;
        public bool IsReplaced { get; set; }

        public static Node Of(
            string operation,
            string[] inputs,
            string output,
            IEnumerable<ProtobufField>? attributes = null
        ) {
            return new Node(
                [
                    .. inputs.Select(i => ProtobufField.Of(1, i)), ProtobufField.Of(2, output),
                    ProtobufField.Of(4, operation), .. attributes ?? []
                ]
            );
        }

        public Node WithHalves() {
            return new Node(
                [
                    .. Fields.Select(f => f.Number switch {
                            1 when f.Text == Input => ProtobufField.Of(1, HalfInput),
                            2 when f.Text == Output => ProtobufField.Of(2, HalfOutput),
                            5 when Operation == "Cast" => ProtobufField.Of(
                                5,
                                Protobuf.Read(f.Data).Select(a =>
                                    a is { Number: 3, Value: FloatType } ? ProtobufField.Of(3, HalfType) : a
                                )
                            ),
                            _ => f
                        }
                    )
                ]
            );
        }
    }

    private sealed class Weights {
        public Weights(List<ProtobufField> fields) {
            Name = fields.FirstOrDefault(f => f.Number == 8).Text;
            Type = (int) fields.First(f => f.Number == 2).Value;
            Sizes = [.. Protobuf.Numbers(fields, 1)];
            var places = fields.Where(f => f.Number == 13).Select(f => Protobuf.Read(f.Data)).ToDictionary(
                p => p.First(f => f.Number == 1).Text, p => p.First(f => f.Number == 2).Text
            );
            if (places.Count > 0) (Offset, Length) = (long.Parse(places["offset"]), int.Parse(places["length"]));
            else if (fields.Any(f => f.Number == 9)) Data = fields.First(f => f.Number == 9).Data.ToArray();
            else if (Type == FloatType) Data = [.. fields.Where(f => f.Number == 4).SelectMany(f => f.Data.ToArray())];
            else {
                Data = Type == ByteType
                    ? [.. Protobuf.Numbers(fields, 5).Select(n => (byte) n)]
                    : throw new InvalidDataException("The model is not built as expected.");
            }
        }

        public string Name { get; }
        public int Type { get; }
        public long[] Sizes { get; }
        public long Offset { get; }
        public int Length { get; }
        public byte[]? Data { get; }
    }
}
