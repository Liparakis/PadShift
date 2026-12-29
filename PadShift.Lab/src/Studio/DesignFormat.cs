using System.Text.Json;
using System.Text.Json.Serialization;

namespace PadShift.Lab.Studio;

/// <summary>Reads and writes a design. It is made to be edited by hand too, so a mistake is named instead of
/// ignored.</summary>
internal static class DesignFormat {
    private const int Version = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) {
        WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        // Not what is zero, since that is not always the usual value.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
    };

    public static string Write(Design design) {
        return JsonSerializer.Serialize(
            new DesignFile(
                Version, design.Name, design.IsPage, design.Width, design.Height, design.Elements,
                design.Sheets.Count == 0 ? null : design.Sheets,
                design.Colors.SequenceEqual(Design.UsualColors) ? null : design.Colors, design.Adapts ? true : null
            ), Options
        );
    }

    /// <param name="folder">Where its pictures and fonts are.</param>
    /// <exception cref="JsonException">It is damaged, holds something impossible, or is from a newer
    /// version.</exception>
    public static Design Read(string text, string id, string folder) {
        // The version first, since a newer one can hold what is a mistake here.
        using (
            var whole = JsonDocument.Parse(
                text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }
            )
        ) {
            if (whole.RootElement.ValueKind != JsonValueKind.Object ||
                !whole.RootElement.TryGetProperty("version", out var version) || !version.TryGetInt32(out var number))
                throw new JsonException(Texts.Of("design.it_has_no_version"));
            if (number != Version) throw new JsonException(Texts.Of("look.this_needs_a_newer_padshift"));
        }

        var file = JsonSerializer.Deserialize<DesignFile>(text, Options)!;
        var elements = file.Elements ?? [];
        var design = new Design(id, file.Name!, file.Width, file.Height, elements, folder) {
            IsPage = file.IsPage, Sheets = file.Sheets ?? [], Colors = file.Colors ?? Design.UsualColors,
            Adapts = file.Adapts == true
        };
        if (design.IsValid()) return design;
        var wrong = elements.FirstOrDefault(e => e?.IsValid() != true) ??
                    elements.FirstOrDefault(e => !design.IsOnAPage(e));
        throw new JsonException(
            wrong is not null || elements.Any(e => e is null)
                ? Texts.Of("design.this_piece_is_not_valid", wrong?.Id ?? "?")
                : Texts.Of("design.its_name_size_or_ids")
        );
    }

    private sealed record DesignFile(
        int Version, string? Name, bool IsPage, double Width, double Height, IReadOnlyList<Element>? Elements,
        IReadOnlyList<Sheet>? Sheets = null, IReadOnlyList<string>? Colors = null, bool? Adapts = null
    );
}
