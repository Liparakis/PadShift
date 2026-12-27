using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace PadShift.Core.Settings;

/// <summary>Turns a profile into a short text and back. The text is the whole profile, so nothing is stored anywhere.</summary>
/// <remarks>
///     The same profile always gives the same code, and a code always gives that exact profile. A code is the
///     profile's JSON with only the values that differ from their defaults, then four bytes of its SHA-256, written
///     in base 62. Letters and digits survive every chat app. It is not compressed, because a newer
///     compressor could give another code for the same profile.
///     A code relies on the defaults of <see cref="LabSettings" />. Changing one needs a new prefix, with the old
///     defaults kept for codes that have this one.
/// </remarks>
public static class ShareCode {
    private const string Prefix = "PADSHIFT1";
    private const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const int ChecksumLength = 4;

    // Every value changed and every control remapped takes about 3,000. This also bounds the work for a hostile code.
    private const int LongestCode = 8000;

    /// <exception cref="ConfigurationFormatException">The profile holds too many unknown values.</exception>
    public static string Write(LabConfiguration configuration) {
        var content = Encoding.UTF8.GetBytes(ConfigurationFormat.WriteChanges(configuration));
        if (content.Length > LongestCode) throw TooLarge();
        var number = new BigInteger((byte[]) [.. content, .. Checksum(content)], true, true);
        var digits = new StringBuilder();
        while (!number.IsZero && digits.Length <= LongestCode) {
            number = BigInteger.DivRem(number, Digits.Length, out var digit);
            digits.Insert(0, Digits[(int) digit]);
        }

        if (Prefix.Length + digits.Length > LongestCode) throw TooLarge();
        return Prefix + digits;
    }

    /// <summary>Reads a code from outside. Spaces and line breaks are ignored.</summary>
    /// <exception cref="ConfigurationFormatException">It is not a code, or it was changed or cut off.</exception>
    public static LabConfiguration Read(string text) {
        if (text.Length > 2 * LongestCode)
            throw new ConfigurationFormatException(Texts.Of("share_code.that_is_not_a_padshift"));
        var code = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
        if (!code.StartsWith(Prefix, StringComparison.Ordinal)) {
            throw new ConfigurationFormatException(
                code.StartsWith("PADSHIFT", StringComparison.Ordinal)
                    ? Texts.Of("share_code.this_code_is_from_another")
                    : Texts.Of("share_code.that_is_not_a_padshift")
            );
        }

        var number = BigInteger.Zero;
        foreach (var letter in code.AsSpan(Prefix.Length)) {
            var digit = Digits.IndexOf(letter, StringComparison.Ordinal);
            if (digit < 0 || code.Length > LongestCode) throw Damaged();
            number = number * Digits.Length + digit;
        }

        var bytes = number.ToByteArray(true, true);
        if (bytes.Length <= ChecksumLength) throw Damaged();
        var content = bytes.AsSpan(0, bytes.Length - ChecksumLength);
        if (!Checksum(content).AsSpan().SequenceEqual(bytes.AsSpan(content.Length))) throw Damaged();
        return ConfigurationFormat.Read(Encoding.UTF8.GetString(content));
    }

    private static byte[] Checksum(ReadOnlySpan<byte> content) {
        return SHA256.HashData(content)[..ChecksumLength];
    }

    private static ConfigurationFormatException TooLarge() {
        return new ConfigurationFormatException(Texts.Of("share_code.this_profile_is_too_large"));
    }

    private static ConfigurationFormatException Damaged() {
        return new ConfigurationFormatException(Texts.Of("share_code.part_of_this_code_is"));
    }
}
