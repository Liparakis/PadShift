namespace PadShift.Core.Input;

/// <summary>Decides which of several connected controllers is in use. Exactly one is, as long as any is connected.</summary>
/// <remarks>
///     Steam can add a copy of a real controller, and both then report every press. The copy is only used while there is
///     no
///     real one. Otherwise each press could move over to the other in the middle. Not thread-safe.
/// </remarks>
public sealed class ControllerChoice {
    // In the order they were connected.
    private readonly List<(uint Id, bool IsCopy)> _all = [];

    /// <summary>The one in use, or null.</summary>
    public uint? Active { get; private set; }

    /// <returns>True when another one is in use now.</returns>
    public bool Connect(uint id, bool isCopy) {
        _all.Add((id, isCopy));
        return Active is not { } active ? Use(id) : !isCopy && IsCopy(active) && Use(id);
    }

    /// <returns>True when another one, or none, is in use now.</returns>
    public bool Disconnect(uint id) {
        _all.RemoveAll(c => c.Id == id);
        return id == Active && Use(_all.Count == 0 ? null : _all.OrderBy(c => c.IsCopy).First().Id);
    }

    /// <summary>A button went down. Another controller takes over only while the one in use is at rest.</summary>
    /// <returns>True when another one is in use now.</returns>
    public bool Press(uint id, bool isActiveAtRest) {
        return id != Active && isActiveAtRest && _all.Exists(c => c.Id == id) &&
               !(IsCopy(id) && Active is { } active && !IsCopy(active)) && Use(id);
    }

    private bool IsCopy(uint id) {
        return _all.Exists(c => c.Id == id && c.IsCopy);
    }

    private bool Use(uint? id) {
        Active = id;
        return true;
    }
}
