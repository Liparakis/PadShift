using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PadShift.Voice.Messages;

/// <summary>Writes and reads the messages between PadShift and the voice process: four bytes for the length, then JSON.</summary>
/// <remarks>Both sides come from the same build. Not safe for two writers or two readers at once.</remarks>
public static class VoiceWire
{
    /// <summary>Far more than a minute of speech. Anything longer is not a message.</summary>
    public const int LongestMessage = 64 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
    };

    /// <exception cref="IOException">The other side is gone.</exception>
    public static void Write<T>(Stream stream, T message)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(message, Options);
        if (body.Length > LongestMessage) throw new InvalidDataException("The message is too long.");
        var frame = new byte[body.Length + 4];
        BinaryPrimitives.WriteInt32LittleEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        stream.Write(frame);
        stream.Flush();
    }

    /// <summary>Waits for the next message. Null when the other side has closed.</summary>
    /// <exception cref="InvalidDataException">This is not a message. The connection cannot be used any more.</exception>
    public static T? Read<T>(Stream stream) where T : class
    {
        Span<byte> head = stackalloc byte[4];
        var got = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        if (got == 0) return null;
        var length = BinaryPrimitives.ReadInt32LittleEndian(head);
        if (got < head.Length || length is <= 0 or > LongestMessage) throw new InvalidDataException("This is not a message.");
        var body = new byte[length];
        if (stream.ReadAtLeast(body, length, throwOnEndOfStream: false) < length) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(body, Options) ?? throw new InvalidDataException("This is not a message.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("This is not a message.", e);
        }
    }
}
