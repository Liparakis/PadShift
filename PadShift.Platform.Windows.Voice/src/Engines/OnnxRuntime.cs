using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>The few functions of ONNX Runtime that are needed, called through its table of functions.</summary>
/// <remarks>
/// The places in the table never change, new functions are only added at its end:
/// https://github.com/microsoft/onnxruntime/blob/v1.28.2/include/onnxruntime/core/session/onnxruntime_c_api.h, <c>struct OrtApi</c>.
/// Every function returns null, or a status that says what went wrong.
/// </remarks>
internal sealed unsafe class OnnxRuntime
{
    private const uint ApiVersion = 17;
    private const int OnlyErrors = 3;
    private const int DisableMemoryPattern = 17, FindProvider = 195;
    private static readonly Lazy<OnnxRuntime> OfPadShift = new(() => new OnnxRuntime(Path.Combine(AppContext.BaseDirectory, "onnxruntime.dll")));
    // Every Windows since 1809 has it, for its own use of models. It is older, but the only one that can use every graphics card.
    private static readonly Lazy<OnnxRuntime> OfWindows = new(() => new OnnxRuntime(Path.Combine(System.Environment.SystemDirectory, "onnxruntime.dll")));

    private readonly void** _table;
    private readonly nint _environment, _cpuMemory;
    private readonly bool _usesGraphicsCard;

    private OnnxRuntime(string library)
    {
        _table = LoadTable(library);
        _environment = MakeEnvironment();
        _cpuMemory = MakeCpuMemory();
        _usesGraphicsCard = library.StartsWith(System.Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The one that comes with PadShift. Runs models on the processor.</summary>
    public static OnnxRuntime Processor => OfPadShift.Value;

    /// <summary>The one of Windows, which runs models on the graphics card. Tensors of one do not fit the other.</summary>
    /// <exception cref="DllNotFoundException">This Windows has none.</exception>
    public static OnnxRuntime Graphics => OfWindows.Value;

    /// <param name="threads">0 for one on every core of the processor, each kept on its own.</param>
    /// <param name="saveAs">Where to write the optimized model, or null.</param>
    /// <param name="card">See <see cref="GraphicsCard.Place"/>. Only for <see cref="Graphics"/>.</param>
    /// <exception cref="InvalidOperationException">The model cannot be used.</exception>
    public nint Open(string path, int threads, string? saveAs, ReadOnlySpan<(string Key, string Value)> settings, int card = 0)
    {
        nint options, session;
        Check(((delegate* unmanaged<nint*, nint>)_table[10])(&options));
        try
        {
            // A model that was saved is optimized already.
            const int nothing = 0, everythingThatFitsAnyProcessor = 2;
            Check(((delegate* unmanaged<nint, int, nint>)_table[23])(options, saveAs is null && !_usesGraphicsCard ? nothing : everythingThatFitsAnyProcessor));
            Check(((delegate* unmanaged<nint, int, nint>)_table[24])(options, threads));
            // It keeps memory for later runs, which is not worth it for one sentence now and then.
            Check(((delegate* unmanaged<nint, nint>)_table[19])(options));
            if (_usesGraphicsCard) UseGraphicsCard(options, card);
            foreach (var (key, value) in settings)
            {
                fixed (byte* k = Text(key), v = Text(value)) Check(((delegate* unmanaged<nint, byte*, byte*, nint>)_table[130])(options, k, v));
            }

            if (saveAs is not null)
            {
                fixed (char* target = saveAs) Check(((delegate* unmanaged<nint, char*, nint>)_table[11])(options, target));
            }

            fixed (char* source = path) Check(((delegate* unmanaged<nint, char*, nint, nint*, nint>)_table[7])(_environment, source, options, &session));
            return session;
        }
        finally
        {
            ((delegate* unmanaged<nint, void>)_table[100])(options);
        }
    }

    private void UseGraphicsCard(nint options, int card)
    {
        void** graphics;
        Check(((delegate* unmanaged<nint, nint>)_table[DisableMemoryPattern])(options));
        fixed (byte* name = "DML\0"u8) Check(((delegate* unmanaged<byte*, uint, void***, nint>)_table[FindProvider])(name, ApiVersion, &graphics));
        Check(((delegate* unmanaged<nint, int, nint>)graphics[0])(options, card));
    }

    public void Close(nint session) => ((delegate* unmanaged<nint, void>)_table[95])(session);

    public void Run(nint session, byte** inputNames, nint* inputs, int inputCount, byte** outputNames, nint* outputs, int outputCount) =>
        Check(((delegate* unmanaged<nint, nint, byte**, nint*, nuint, byte**, nuint, nint*, nint>)_table[9])(session, 0, inputNames, inputs, (nuint)inputCount, outputNames, (nuint)outputCount, outputs));

    /// <summary>A tensor on top of memory that stays the caller's, and must not move or go before the tensor is freed.</summary>
    public nint MakeTensor<T>(T* data, params ReadOnlySpan<long> shape) where T : unmanaged
    {
        nint tensor;
        var bytes = (long)sizeof(T);
        foreach (var size in shape) bytes *= size;
        var type = typeof(T) == typeof(float) ? 1 : typeof(T) == typeof(int) ? 6 : typeof(T) == typeof(long) ? 7 : throw new NotSupportedException();
        fixed (long* sizes = shape) Check(((delegate* unmanaged<nint, void*, nuint, long*, nuint, int, nint*, nint>)_table[49])(_cpuMemory, data, (nuint)bytes, sizes, (nuint)shape.Length, type, &tensor));
        return tensor;
    }

    public void* DataOf(nint tensor)
    {
        void* data;
        Check(((delegate* unmanaged<nint, void**, nint>)_table[51])(tensor, &data));
        return data;
    }

    /// <summary>How many numbers it holds, whatever its shape.</summary>
    public int CountOf(nint tensor)
    {
        nint info;
        nuint count;
        Check(((delegate* unmanaged<nint, nint*, nint>)_table[65])(tensor, &info));
        var status = ((delegate* unmanaged<nint, nuint*, nint>)_table[64])(info, &count);
        ((delegate* unmanaged<nint, void>)_table[99])(info);
        Check(status);
        return checked((int)count);
    }

    /// <summary>Frees a tensor and forgets it. Nothing happens when there is none.</summary>
    public void Free(ref nint tensor)
    {
        if (tensor != 0) ((delegate* unmanaged<nint, void>)_table[96])(tensor);
        tensor = 0;
    }

    public static byte[] Text(string text) => Encoding.UTF8.GetBytes(text + '\0');

    private static void** LoadTable(string library)
    {
        var start = (delegate* unmanaged<void**>)NativeLibrary.GetExport(NativeLibrary.Load(library), "OrtGetApiBase");
        var table = ((delegate* unmanaged<uint, void**>)start()[0])(ApiVersion);
        return table is null ? throw new InvalidOperationException("This ONNX Runtime is too old.") : table;
    }

    private nint MakeEnvironment()
    {
        nint environment;
        fixed (byte* name = "PadShift\0"u8) Check(((delegate* unmanaged<int, byte*, nint*, nint>)_table[3])(OnlyErrors, name, &environment));
        // Nothing about the use of voice leaves this process.
        Check(((delegate* unmanaged<nint, nint>)_table[6])(environment));
        return environment;
    }

    private nint MakeCpuMemory()
    {
        nint memory;
        Check(((delegate* unmanaged<int, int, nint*, nint>)_table[69])(0, 0, &memory));
        return memory;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Check(nint status)
    {
        if (status != 0) Throw(status);
    }

    private void Throw(nint status)
    {
        var text = Marshal.PtrToStringUTF8(((delegate* unmanaged<nint, nint>)_table[2])(status));
        ((delegate* unmanaged<nint, void>)_table[93])(status);
        throw new InvalidOperationException(text);
    }
}
