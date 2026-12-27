using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>A microphone of Windows, which also converts the sound. https://learn.microsoft.com/windows/win32/multimedia/waveform-audio</summary>
/// <remarks>One thread only. What was recorded is cleared from its memory when it is taken and when it closes.</remarks>
internal sealed unsafe class WaveMicrophone : IMicrophone {
    private const int Buffers = 20, BufferBytes = VoiceSession.PartSamples * 2;
    private const uint DefaultDevice = uint.MaxValue, Done = 1, AskId = 0x811, AskIdSize = 0x812;
    private readonly nint _device;
    private readonly Header*[] _headers = new Header*[Buffers];
    private int _next;
    private bool _isStopped, _isClosed;

    /// <param name="endpoint">What Windows calls it for good, or null for the default one.</param>
    /// <exception cref="InvalidOperationException">That microphone is not there, or Windows does not allow it.</exception>
    public WaveMicrophone(string? endpoint) {
        var format = new Format {
            Tag = 1, Channels = 1, Rate = VoiceSession.Rate, BytesPerSecond = VoiceSession.Rate * 2, Align = 2,
            Bits = 16
        };
        if (waveInOpen(out _device, endpoint is null ? DefaultDevice : Find(endpoint), format, 0, 0, 0) != 0)
            throw new InvalidOperationException("The microphone cannot be opened.");
        for (var i = 0; i < Buffers; i++) {
            var header = _headers[i] = (Header*) NativeMemory.AllocZeroed((nuint) sizeof(Header));
            header->Data = (nint) NativeMemory.AllocZeroed(BufferBytes);
            header->Length = BufferBytes;
            waveInPrepareHeader(_device, header, sizeof(Header));
            waveInAddBuffer(_device, header, sizeof(Header));
        }

        if (waveInStart(_device) == 0) return;
        Dispose();
        throw new InvalidOperationException("The microphone cannot be started.");
    }

    public int Take(Span<float> target) {
        var header = _headers[_next];
        if ((Volatile.Read(ref header->Flags) & Done) == 0) return 0;
        var recorded = new Span<short>((void*) header->Data, (int) header->Used / 2);
        for (var i = 0; i < recorded.Length; i++) target[i] = recorded[i] / 32768f;
        recorded.Clear();
        header->Used = 0;
        header->Flags &= ~Done;
        if (!_isStopped) waveInAddBuffer(_device, header, sizeof(Header));
        _next = (_next + 1) % Buffers;
        return recorded.Length;
    }

    // Windows then hands back every buffer, the one it was filling with what is in it.
    public void Stop() {
        _isStopped = true;
        waveInReset(_device);
    }

    public void Dispose() {
        if (_isClosed) return;
        _isClosed = true;
        waveInReset(_device);
        foreach (var header in _headers) {
            waveInUnprepareHeader(_device, header, sizeof(Header));
            NativeMemory.Clear((void*) header->Data, BufferBytes);
            NativeMemory.Free((void*) header->Data);
            NativeMemory.Free(header);
        }

        waveInClose(_device);
    }

    // Numbers change with every microphone that comes or goes, so it is looked up each time.
    // https://learn.microsoft.com/windows/win32/coreaudio/device-roles-for-legacy-windows-multimedia-applications
    private static uint Find(string endpoint) {
        for (uint i = 0; i < waveInGetNumDevs(); i++) {
            uint bytes = 0;
            if (waveInMessage((nint) i, AskIdSize, (nint) (&bytes), 0) != 0) continue;
            var id = new char[bytes / sizeof(char)];
            fixed (char* start = id)
                if (waveInMessage((nint) i, AskId, (nint) start, (nint) bytes) != 0)
                    continue;
            if (new string(id).TrimEnd('\0') == endpoint) return i;
        }

        throw new InvalidOperationException("The chosen microphone is not connected.");
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Format {
        public ushort Tag, Channels;
        public uint Rate, BytesPerSecond;
        public ushort Align, Bits, Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header {
        public nint Data;
        public uint Length, Used;
        public nint User;
        public uint Flags, Loops;
        public nint Next, Reserved;
    }

    [DllImport("winmm")]
    private static extern uint waveInGetNumDevs();

    [DllImport("winmm")]
    private static extern int waveInMessage(nint device, uint message, nint first, nint second);

    [DllImport("winmm")]
    private static extern int waveInOpen(
        out nint device,
        uint id,
        in Format format,
        nint callback,
        nint instance,
        int flags
    );

    [DllImport("winmm")]
    private static extern int waveInPrepareHeader(nint device, Header* header, int size);

    [DllImport("winmm")]
    private static extern int waveInUnprepareHeader(nint device, Header* header, int size);

    [DllImport("winmm")]
    private static extern int waveInAddBuffer(nint device, Header* header, int size);

    [DllImport("winmm")]
    private static extern int waveInStart(nint device);

    [DllImport("winmm")]
    private static extern int waveInReset(nint device);

    [DllImport("winmm")]
    private static extern int waveInClose(nint device);
}
