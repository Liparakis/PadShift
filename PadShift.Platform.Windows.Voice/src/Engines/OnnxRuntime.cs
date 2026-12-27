using System.Runtime.InteropServices;
using System.Text;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>The few functions of ONNX Runtime that are needed, called through its table of functions.</summary>
/// <remarks>
///     The places in the table never change, new functions are only added at its end:
///     https://github.com/microsoft/onnxruntime/blob/v1.28.2/include/onnxruntime/core/session/onnxruntime_c_api.h,
///     <c>struct OrtApi</c>.
///     Every function returns null, or a status that says what went wrong.
/// </remarks>
internal sealed unsafe class OnnxRuntime {
    private const uint ApiVersion = 17;

    private const int OnlyErrors = 3;

    // Places in the table.
    private const int GetErrorMessage = 2,
        CreateEnvironment = 3,
        DisableTelemetry = 6,
        CreateSession = 7,
        RunSession = 9,
        CreateOptions = 10,
        SetSavePath = 11,
        DisableMemoryPattern = 17,
        DisableMemoryPool = 19,
        SetOptimization = 23,
        SetThreads = 24,
        CreateTensor = 49,
        GetData = 51,
        GetCount = 64,
        GetShape = 65,
        CreateCpuMemory = 69,
        ReleaseStatus = 93,
        ReleaseSession = 95,
        ReleaseTensor = 96,
        ReleaseShape = 99,
        ReleaseOptions = 100,
        AddSetting = 130,
        FindProvider = 195;

    private static readonly Lazy<OnnxRuntime> OfPadShift = new(() => new OnnxRuntime(
            AppContext.BaseDirectory, false
        )
    );

    // Every Windows since 1809 has it, for its own use of models. It is older, but the only one that can use every
    // graphics card.
    private static readonly Lazy<OnnxRuntime> OfWindows = new(() => new OnnxRuntime(
            Environment.SystemDirectory, true
        )
    );

    private readonly nint _environment, _cpuMemory;

    private readonly void** _table;
    private readonly bool _usesGraphicsCard;

    private OnnxRuntime(string folder, bool usesGraphicsCard) {
        _table = LoadTable(Path.Combine(folder, "onnxruntime.dll"));
        _environment = MakeEnvironment();
        _cpuMemory = MakeCpuMemory();
        _usesGraphicsCard = usesGraphicsCard;
    }

    /// <summary>The one that comes with PadShift. Runs models on the processor.</summary>
    public static OnnxRuntime Processor => OfPadShift.Value;

    /// <summary>The one of Windows, which runs models on the graphics card. Tensors of one do not fit the other.</summary>
    /// <exception cref="DllNotFoundException">This Windows has none.</exception>
    public static OnnxRuntime Graphics => OfWindows.Value;

    /// <param name="threads">0 for one on every core of the processor, each kept on its own.</param>
    /// <param name="saveAs">Where to write the optimized model, or null.</param>
    /// <param name="card">See <see cref="GraphicsCard.Place" />. Only for <see cref="Graphics" />.</param>
    /// <exception cref="InvalidOperationException">The model cannot be used.</exception>
    public nint Open(
        string path,
        int threads,
        string? saveAs,
        ReadOnlySpan<(string Key, string Value)> settings,
        int card = 0
    ) {
        nint options, session;
        Check(((delegate* unmanaged<nint*, nint>) _table[CreateOptions])(&options));
        try {
            // A model that was saved is optimized already.
            const int nothing = 0, everythingThatFitsAnyProcessor = 2;
            Check(
                ((delegate* unmanaged<nint, int, nint>) _table[SetOptimization])(
                    options, saveAs is null && !_usesGraphicsCard ? nothing : everythingThatFitsAnyProcessor
                )
            );
            Check(((delegate* unmanaged<nint, int, nint>) _table[SetThreads])(options, threads));
            // It keeps memory for later runs, which is not worth it for one sentence now and then.
            Check(((delegate* unmanaged<nint, nint>) _table[DisableMemoryPool])(options));
            if (_usesGraphicsCard) UseGraphicsCard(options, card);
            foreach (var (key, value) in settings) {
                fixed (byte* k = Text(key), v = Text(value))
                    Check(((delegate* unmanaged<nint, byte*, byte*, nint>) _table[AddSetting])(options, k, v));
            }

            if (saveAs is not null) {
                fixed (char* target =
                           saveAs)
                    Check(((delegate* unmanaged<nint, char*, nint>) _table[SetSavePath])(options, target));
            }

            fixed (char* source =
                       path) {
                Check(
                    ((delegate* unmanaged<nint, char*, nint, nint*, nint>) _table[CreateSession])(
                        _environment, source, options, &session
                    )
                );
            }

            return session;
        } finally {
            ((delegate* unmanaged<nint, void>) _table[ReleaseOptions])(options);
        }
    }

    private void UseGraphicsCard(nint options, int card) {
        void** graphics;
        Check(((delegate* unmanaged<nint, nint>) _table[DisableMemoryPattern])(options));
        fixed (byte* name = "DML\0"u8) {
            Check(
                ((delegate* unmanaged<byte*, uint, void***, nint>) _table[FindProvider])(name, ApiVersion, &graphics)
            );
        }

        Check(((delegate* unmanaged<nint, int, nint>) graphics[0])(options, card));
    }

    public void Close(nint session) {
        ((delegate* unmanaged<nint, void>) _table[ReleaseSession])(session);
    }

    public void Run(
        nint session,
        byte** inputNames,
        nint* inputs,
        int inputCount,
        byte** outputNames,
        nint* outputs,
        int outputCount
    ) {
        Check(
            ((delegate* unmanaged<nint, nint, byte**, nint*, nuint, byte**, nuint, nint*, nint>) _table[RunSession])(
                session, 0, inputNames, inputs, (nuint) inputCount, outputNames, (nuint) outputCount, outputs
            )
        );
    }

    /// <summary>A tensor on top of memory that stays the caller's, and must not move or go before the tensor is freed.</summary>
    public nint MakeTensor<T>(T* data, params ReadOnlySpan<long> shape) where T : unmanaged {
        nint tensor;
        var bytes = (long) sizeof(T);
        foreach (var size in shape) bytes *= size;
        var type = typeof(T) == typeof(float) ? 1 :
            typeof(T) == typeof(int) ? 6 :
            typeof(T) == typeof(long) ? 7 : throw new NotSupportedException();
        fixed (long* sizes =
                   shape) {
            Check(
                ((delegate* unmanaged<nint, void*, nuint, long*, nuint, int, nint*, nint>) _table[CreateTensor])(
                    _cpuMemory, data, (nuint) bytes, sizes, (nuint) shape.Length, type, &tensor
                )
            );
        }

        return tensor;
    }

    public void* DataOf(nint tensor) {
        void* data;
        Check(((delegate* unmanaged<nint, void**, nint>) _table[GetData])(tensor, &data));
        return data;
    }

    /// <summary>How many numbers it holds, whatever its shape.</summary>
    public int CountOf(nint tensor) {
        nint info;
        nuint count;
        Check(((delegate* unmanaged<nint, nint*, nint>) _table[GetShape])(tensor, &info));
        var status = ((delegate* unmanaged<nint, nuint*, nint>) _table[GetCount])(info, &count);
        ((delegate* unmanaged<nint, void>) _table[ReleaseShape])(info);
        Check(status);
        return checked((int) count);
    }

    /// <summary>Frees a tensor and forgets it. Nothing happens when there is none.</summary>
    public void Free(ref nint tensor) {
        if (tensor != 0) ((delegate* unmanaged<nint, void>) _table[ReleaseTensor])(tensor);
        tensor = 0;
    }

    private static byte[] Text(string text) {
        return Encoding.UTF8.GetBytes(text + '\0');
    }

    private static void** LoadTable(string library) {
        var start = (delegate* unmanaged<void**>) NativeLibrary.GetExport(NativeLibrary.Load(library), "OrtGetApiBase");
        var table = ((delegate* unmanaged<uint, void**>) start()[0])(ApiVersion);
        return table is null ? throw new InvalidOperationException("This ONNX Runtime is too old.") : table;
    }

    private nint MakeEnvironment() {
        nint environment;
        fixed (byte* name = "PadShift\0"u8) {
            Check(
                ((delegate* unmanaged<int, byte*, nint*, nint>) _table[CreateEnvironment])(
                    OnlyErrors, name, &environment
                )
            );
        }

        // Nothing about the use of voice leaves this process.
        Check(((delegate* unmanaged<nint, nint>) _table[DisableTelemetry])(environment));
        return environment;
    }

    private nint MakeCpuMemory() {
        nint memory;
        Check(((delegate* unmanaged<int, int, nint*, nint>) _table[CreateCpuMemory])(0, 0, &memory));
        return memory;
    }

    private void Check(nint status) {
        if (status == 0) return;
        var text = Marshal.PtrToStringUTF8(((delegate* unmanaged<nint, nint>) _table[GetErrorMessage])(status));
        ((delegate* unmanaged<nint, void>) _table[ReleaseStatus])(status);
        throw new InvalidOperationException(text);
    }
}
