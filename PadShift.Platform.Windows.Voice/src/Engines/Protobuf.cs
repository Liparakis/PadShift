using System.Text;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <param name="Value">For whole numbers.</param>
/// <param name="Data">For everything else: text, bytes, or a message of its own.</param>
internal readonly record struct ProtobufField(int Number, int Kind, ulong Value, ReadOnlyMemory<byte> Data) {
    public string Text => Encoding.UTF8.GetString(Data.Span);

    public static ProtobufField Of(int number, long value) {
        return new ProtobufField(number, 0, (ulong) value, default);
    }

    public static ProtobufField Of(int number, string text) {
        return new ProtobufField(number, 2, 0, Encoding.UTF8.GetBytes(text));
    }

    public static ProtobufField Of(int number, IEnumerable<ProtobufField> message) {
        return new ProtobufField(number, 2, 0, Protobuf.Write(message));
    }
}

/// <summary>
///     Reads and writes the format model files are in, without knowing what the fields mean:
///     https://protobuf.dev/programming-guides/encoding/
/// </summary>
internal static class Protobuf {
    /// <exception cref="InvalidDataException">This is no such message.</exception>
    public static List<ProtobufField> Read(ReadOnlyMemory<byte> message) {
        var fields = new List<ProtobufField>();
        try {
            for (var at = 0; at < message.Length;) {
                var key = ReadNumber(message.Span, ref at);
                var (number, kind) = ((int) (key >> 3), (int) (key & 7));
                if (kind == 0) {
                    fields.Add(new ProtobufField(number, kind, ReadNumber(message.Span, ref at), default));
                    continue;
                }

                var length = kind switch {
                    1 => 8, 5 => 4, 2 => checked((int) ReadNumber(message.Span, ref at)),
                    _ => throw new InvalidDataException("Unknown kind of field.")
                };
                fields.Add(new ProtobufField(number, kind, 0, message.Slice(at, length)));
                at += length;
            }
        } catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException) {
            throw new InvalidDataException("The message ends too early.", e);
        }

        return fields;
    }

    public static byte[] Write(IEnumerable<ProtobufField> fields) {
        using var message = new MemoryStream();
        foreach (var field in fields) {
            WriteNumber(message, ((ulong) field.Number << 3) | (uint) field.Kind);
            if (field.Kind == 0) WriteNumber(message, field.Value);
            if (field.Kind == 2) WriteNumber(message, (ulong) field.Data.Length);
            message.Write(field.Data.Span);
        }

        return message.ToArray();
    }

    /// <summary>Whole numbers can be stored one by one or packed together. This reads both.</summary>
    public static IEnumerable<long> Numbers(IEnumerable<ProtobufField> fields, int number) {
        foreach (var field in fields.Where(f => f.Number == number)) {
            if (field.Kind == 0) yield return (long) field.Value;
            for (var at = 0; at < field.Data.Length;) yield return (long) ReadNumber(field.Data.Span, ref at);
        }
    }

    private static ulong ReadNumber(ReadOnlySpan<byte> data, ref int at) {
        var number = 0ul;
        for (var shift = 0; shift < 64; shift += 7) {
            var part = data[at++];
            number |= (ulong) (part & 0x7F) << shift;
            if (part < 0x80) return number;
        }

        throw new InvalidDataException("The number is too long.");
    }

    private static void WriteNumber(Stream target, ulong number) {
        for (; number >= 0x80; number >>= 7) target.WriteByte((byte) (number | 0x80));
        target.WriteByte((byte) number);
    }
}
