using System.Reflection;

namespace PadShift.Lab.App;

/// <summary>Who installed this copy of PadShift.</summary>
internal static class Edition {
    /// <summary>Steam brings new versions itself, so PadShift must not look for any.</summary>
    public static bool IsSteam { get; } = typeof(Edition).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                                                         .Any(a => a is { Key: "Edition", Value: "Steam" });
}
