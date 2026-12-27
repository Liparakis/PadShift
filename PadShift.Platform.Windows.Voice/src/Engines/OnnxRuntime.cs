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
internal static unsafe class OnnxRuntime
{
    private const uint ApiVersion = 17;
    private const int OnlyErrors = 3;
    private static readonly void** Table = LoadTable();
    private static readonly nint Environment = MakeEnvironment();
    private static readonly nint CpuMemory = MakeCpuMemory();

    /// <param name="threads">0 for one on every core of the processor, each kept on its own.</param>
    /// <param name="saveAs">Where to write the optimized model, or null.</param>
    /// <exception cref="InvalidOperationException">The model cannot be used.</exception>
    public static nint Open(string path, int threads, string? saveAs, ReadOnlySpan<(string Key, string Value)> settings)
    {
        nint options, session;
        Check(((delegate* unmanaged<nint*, nint>)Table[10])(&options));
        try
        {
            // A model that was saved is optimized already.
            const int nothing = 0, everythingThatFitsAnyProcessor = 2;
            Check(((delegate* unmanaged<nint, int, nint>)Table[23])(options, saveAs is null ? nothing : everythingThatFitsAnyProcessor));
            Check(((delegate* unmanaged<nint, int, nint>)Table[24])(options, threads));
            // It keeps memory for later runs, which is not worth it for one sentence now and then.
            Check(((delegate* unmanaged<nint, nint>)Table[19])(options));
            foreach (var (key, value) in settings)
            {
                fixed (byte* k = Text(key), v = Text(value)) Check(((delegate* unmanaged<nint, byte*, byte*, nint>)Table[130])(options, k, v));
            }

            if (saveAs is not null)
            {
                fixed (char* target = saveAs) Check(((delegate* unmanaged<nint, char*, nint>)Table[11])(options, target));
            }

            fixed (char* source = path) Check(((delegate* unmanaged<nint, char*, nint, nint*, nint>)Table[7])(Environment, source, options, &session));
            return session;
        }
        finally
        {
            ((delegate* unmanaged<nint, void>)Table[100])(options);
        }
    }

    public static void Close(nint session) => ((delegate* unmanaged<nint, void>)Table[95])(session);

    public static void Run(nint session, byte** inputNames, nint* inputs, int inputCount, byte** outputNames, nint* outputs, int outputCount) =>
        Check(((delegate* unmanaged<nint, nint, byte**, nint*, nuint, byte**, nuint, nint*, nint>)Table[9])(session, 0, inputNames, inputs, (nuint)inputCount, outputNames, (nuint)outputCount, outputs));

    /// <summary>A tensor on top of memory that stays the caller's, and must not move or go before the tensor is freed.</summary>
    public static nint MakeTensor<T>(T* data, params ReadOnlySpan<long> shape) where T : unmanaged
    {
        nint tensor;
        var bytes = (long)sizeof(T);
        foreach (var size in shape) bytes *= size;
        var type = typeof(T) == typeof(float) ? 1 : typeof(T) == typeof(int) ? 6 : typeof(T) == typeof(long) ? 7 : throw new NotSupportedException();
        fixed (long* sizes = shape) Check(((delegate* unmanaged<nint, void*, nuint, long*, nuint, int, nint*, nint>)Table[49])(CpuMemory, data, (nuint)bytes, sizes, (nuint)shape.Length, type, &tensor));
        return tensor;
    }

    public static void* DataOf(nint tensor)
    {
        void* data;
        Check(((delegate* unmanaged<nint, void**, nint>)Table[51])(tensor, &data));
        return data;
    }

    /// <summary>How many numbers it holds, whatever its shape.</summary>
    public static int CountOf(nint tensor)
    {
        nint info;
        nuint count;
        Check(((delegate* unmanaged<nint, nint*, nint>)Table[65])(tensor, &info));
        var status = ((delegate* unmanaged<nint, nuint*, nint>)Table[64])(info, &count);
        ((delegate* unmanaged<nint, void>)Table[99])(info);
        Check(status);
        return checked((int)count);
    }

    /// <summary>Frees a tensor and forgets it. Nothing happens when there is none.</summary>
    public static void Free(ref nint tensor)
    {
        if (tensor != 0) ((delegate* unmanaged<nint, void>)Table[96])(tensor);
        tensor = 0;
    }

    public static byte[] Text(string text) => Encoding.UTF8.GetBytes(text + '\0');

    private static void** LoadTable()
    {
        var table = ((delegate* unmanaged<uint, void**>)OrtGetApiBase()[0])(ApiVersion);
        return table is null ? throw new InvalidOperationException("This ONNX Runtime is too old.") : table;
    }

    private static nint MakeEnvironment()
    {
        nint environment;
        fixed (byte* name = "PadShift\0"u8) Check(((delegate* unmanaged<int, byte*, nint*, nint>)Table[3])(OnlyErrors, name, &environment));
        // Nothing about the use of voice leaves this process.
        Check(((delegate* unmanaged<nint, nint>)Table[6])(environment));
        return environment;
    }

    private static nint MakeCpuMemory()
    {
        nint memory;
        Check(((delegate* unmanaged<int, int, nint*, nint>)Table[69])(0, 0, &memory));
        return memory;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Check(nint status)
    {
        if (status != 0) Throw(status);
    }

    private static void Throw(nint status)
    {
        var text = Marshal.PtrToStringUTF8(((delegate* unmanaged<nint, nint>)Table[2])(status));
        ((delegate* unmanaged<nint, void>)Table[93])(status);
        throw new InvalidOperationException(text);
    }

    // Only the one that comes with PadShift. Windows has another one, which is too old.
    [DllImport("onnxruntime"), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    private static extern void** OrtGetApiBase();
}
