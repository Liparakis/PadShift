using PadShift.Core.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Sharing;

/// <summary>A front page with its skin and buttons, on its way to someone else or from them.</summary>
/// <param name="Origin">The ID of the page of PadShift it was made from.</param>
/// <param name="Places">Where blocks are, by ID. Also those that this version does not know.</param>
/// <param name="Buttons">Those on the page.</param>
/// <param name="Actions">
///     What the buttons do that is not part of PadShift: only keys, websites, and sequences of those. Never a program
///     or a
///     script, see <see cref="SharedLookFormat" />.
/// </param>
/// <param name="Picture">Behind the window, as a JPEG.</param>
internal sealed record SharedLook(
    string Name,
    string Origin,
    IReadOnlyDictionary<string, Place> Places,
    SkinDefinition Skin,
    IReadOnlyList<OwnButton> Buttons,
    IReadOnlyList<CustomAction> Actions,
    byte[]? Picture
) {
    public const int MostEditions = 9999;

    /// <summary>What the one who made it wants to be called, if they said so.</summary>
    public string? Author { get; init; }

    /// <summary>Who made the page it was made from, if that was someone else and they said so. Nobody checked
    /// it.</summary>
    public string? Maker { get; init; }

    /// <summary>The same in every edition of a page. Null in a file from before there were any.</summary>
    /// <remarks>Anyone can write any ID, so it only ever leads to a question.</remarks>
    public string? Id { get; init; }

    /// <summary>Counts up each time the page is saved to a file.</summary>
    public int Edition { get; init; } = 1;

    /// <summary>What the user drew on the page, and the page itself when it is an empty one.</summary>
    public IReadOnlyList<SharedDesign> Designs { get; init; } = [];

    /// <summary>How many things on it can be pressed.</summary>
    public int ButtonCount => Buttons.Count + Designs.Sum(d => d.Actions.Count());

    public static bool IsId(string id) {
        return id.Length == 32 && id.All(char.IsAsciiHexDigitLower);
    }

    public CustomAction? Find(string id) {
        return Actions.FirstOrDefault(a => a.Id == id);
    }

    /// <summary>How many of its blocks need a newer PadShift.</summary>
    public int UnknownBlocks => Places.Keys.Count(k =>
        k.StartsWith(Block.Prefix, StringComparison.Ordinal) && Block.All.All(b => b.Id != k)
    );
}
