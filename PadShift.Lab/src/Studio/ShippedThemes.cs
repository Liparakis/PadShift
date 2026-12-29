using PadShift.Lab.Sharing;

namespace PadShift.Lab.Studio;

/// <summary>The front pages that come with PadShift as a theme file, the same kind that anyone can make.</summary>
internal static class ShippedThemes {
    /// <summary>The page that is used while widgets stand in a row below the controller.</summary>
    public const string Small = "small";

    private static readonly Lazy<Design> ReadModern = new(() => Read("modern"));

    /// <summary>What <c>themes/modern</c> is packed to when PadShift is built.</summary>
    public static Design Modern => ReadModern.Value;

    /// <summary>The whole file, as it could be sent to someone.</summary>
    public static byte[] FileOf(string name) {
        using var source = typeof(ShippedThemes).Assembly.GetManifestResourceStream(name + ".padshift")!;
        using var all = new MemoryStream();
        source.CopyTo(all);
        return all.ToArray();
    }

    // Read like any file from outside, only that its ID stays the same.
    private static Design Read(string name) {
        return SharedLookFormat.Read(FileOf(name)).Designs.Single(d => d.Design.IsPage).Design with {
            Id = "padshift:theme/" + name
        };
    }
}
