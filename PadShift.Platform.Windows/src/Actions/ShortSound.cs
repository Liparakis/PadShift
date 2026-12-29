using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Actions;

/// <summary>Plays a short WAV file from memory, at the volume that PadShift has in Windows.</summary>
/// <remarks>
///     Can be called from any thread and returns at once, since opening the speakers can take a moment. A new sound
///     ends
///     the one before. See
///     <see
///     href="https://learn.microsoft.com/windows/win32/api/playsoundapi/nf-playsoundapi-playsoundw">PlaySound</see>.
/// </remarks>
public static class ShortSound {
    // Do not wait, no other sound when it fails, and it lies in memory.
    private const uint Flags = 0x0001 | 0x0002 | 0x0004;
    private static readonly Lock Gate = new();

    // Windows reads from it while it plays, so it must neither move nor go.
    private static byte[] _playing = [];

    public static void Play(byte[] wave) {
        ThreadPool.QueueUserWorkItem(_ => {
                var next = GC.AllocateUninitializedArray<byte>(wave.Length, true);
                wave.CopyTo(next, 0);
                lock (Gate) {
                    // Returns once the one before has ended.
                    Win32.PlaySound(Marshal.UnsafeAddrOfPinnedArrayElement(next, 0), 0, Flags);
                    _playing = next;
                }
            }
        );
    }
}
