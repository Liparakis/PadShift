using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>One opened model and the names of what goes in and comes out. One run at a time.</summary>
internal sealed unsafe class OnnxModel : IDisposable {
    // Threads that wait would otherwise keep their cores busy, which used more than half of the processor time.
    private static readonly (string, string)[] Settings =
        [("session.intra_op.allow_spinning", "0"), ("session.inter_op.allow_spinning", "0")];

    private readonly int _inputCount, _outputCount;

    private readonly byte** _inputs, _outputs;
    private readonly OnnxRuntime _runtime;
    private nint _session;

    /// <param name="runtime">Every tensor for this model has to come from it.</param>
    /// <param name="threads">See <see cref="OnnxRuntime.Open" />.</param>
    public OnnxModel(OnnxRuntime runtime, string path, int threads, string[] inputs, string[] outputs, int card = 0) {
        _runtime = runtime;
        _session = runtime.Open(path, threads, null, Settings, card);
        _inputs = Copy(inputs);
        _outputs = Copy(outputs);
        (_inputCount, _outputCount) = (inputs.Length, outputs.Length);
    }

    public void Dispose() {
        if (_session == 0) return;
        _runtime.Close(_session);
        _session = 0;
        Free(_inputs, _inputCount);
        Free(_outputs, _outputCount);
    }

    /// <summary>
    ///     Writes a model again so that its weights lie on the disk the way this processor uses them. Opening it then maps
    ///     them instead of
    ///     copying them into memory. The folder can be moved afterwards.
    /// </summary>
    public static void Prepare(string source, string target) {
        var weights = Path.GetFileNameWithoutExtension(target) + ".weights";
        var runtime = OnnxRuntime.Processor;
        runtime.Close(
            runtime.Open(
                source, 1, target,
                [
                    ("session.optimized_model_external_initializers_file_name", weights),
                    ("session.optimized_model_external_initializers_min_size_in_bytes", "1024"),
                    ("session.save_external_prepacked_constant_initializers", "1")
                ]
            )
        );
    }

    /// <param name="outputs">Gets new tensors, which the caller frees.</param>
    public void Run(ReadOnlySpan<nint> inputs, Span<nint> outputs) {
        if (inputs.Length != _inputCount || outputs.Length != _outputCount)
            throw new ArgumentException("The model has another number of inputs or outputs.");
        outputs.Clear();
        fixed (nint* into = inputs, from =
                   outputs) _runtime.Run(_session, _inputs, into, _inputCount, _outputs, from, _outputCount);
    }

    private static byte** Copy(string[] names) {
        var all = (byte**) NativeMemory.Alloc((nuint) names.Length, (nuint) sizeof(byte*));
        for (var i = 0; i < names.Length; i++) all[i] = (byte*) Marshal.StringToCoTaskMemUTF8(names[i]);
        return all;
    }

    private static void Free(byte** names, int count) {
        for (var i = 0; i < count; i++) Marshal.FreeCoTaskMem((nint) names[i]);
        NativeMemory.Free(names);
    }
}
