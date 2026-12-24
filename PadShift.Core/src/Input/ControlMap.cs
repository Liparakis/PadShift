namespace PadShift.Core.Input;

/// <summary>A control named by its place on an Xbox controller. Its number is never saved.</summary>
/// <remarks>Any number of extra buttons follows after <see cref="Extra1"/>, see <see cref="PadControls.Extra"/>. They come last, since <see cref="ControlMap"/> finds the first control with a role.</remarks>
public enum PadControl
{
    A, B, X, Y, LeftBumper, RightBumper, LeftTrigger, RightTrigger, View, Menu, LeftStick, RightStick, DPad,
    LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight,
    RightStickUp, RightStickDown, RightStickLeft, RightStickRight,
    DPadUp, DPadDown, DPadLeft, DPadRight,
    LeftStickClick, RightStickClick,
    LeftPaddle1, RightPaddle1, LeftPaddle2, RightPaddle2, Extra1,
}

/// <summary>
/// Which control plays which role. A role is named after the control that has it by default, so
/// <see cref="PadControl.A"/> as a role means what A does until it is remapped.
/// </summary>
/// <remarks>
/// Roles are only ever swapped between controls of the same kind. Every role therefore always has
/// exactly one control, and nothing can become unreachable. Extra buttons are the exception: each
/// repeats the role of another button, or has its own, which does nothing. A direction's role is a
/// direction of the same stick or D-pad. A button can also run a custom action. It keeps its role
/// underneath, so taking the action away brings everything back. Immutable, with value equality.
/// </remarks>
public sealed class ControlMap : IEquatable<ControlMap>
{
    private static readonly PadControl[][] Kinds =
    [
        [PadControl.A, PadControl.B, PadControl.X, PadControl.Y],
        [PadControl.LeftBumper, PadControl.RightBumper],
        [PadControl.LeftTrigger, PadControl.RightTrigger],
        [PadControl.View, PadControl.Menu],
        [PadControl.LeftStick, PadControl.RightStick, PadControl.DPad],
        [PadControl.LeftStickUp, PadControl.LeftStickDown, PadControl.LeftStickLeft, PadControl.LeftStickRight],
        [PadControl.RightStickUp, PadControl.RightStickDown, PadControl.RightStickLeft, PadControl.RightStickRight],
        [PadControl.DPadUp, PadControl.DPadDown, PadControl.DPadLeft, PadControl.DPadRight],
        [PadControl.LeftStickClick], [PadControl.RightStickClick],
    ];

    private readonly PadControl[] _roles;

    private ControlMap(PadControl[] roles, IEnumerable<(PadControl Control, string Action)> actions)
    {
        _roles = roles;
        Actions = [.. actions.OrderBy(a => a.Control)];
    }

    public static ControlMap Default { get; } = new([.. PadControls.All], []);

    /// <summary>The controls that run a custom action, by its ID. The action may not exist on this computer.</summary>
    public IReadOnlyList<(PadControl Control, string Action)> Actions { get; }

    /// <summary>The roles an extra button can repeat.</summary>
    public static IReadOnlyList<PadControl> ExtraRoles { get; } =
    [
        PadControl.A, PadControl.B, PadControl.X, PadControl.Y, PadControl.LeftBumper, PadControl.RightBumper, PadControl.LeftTrigger, PadControl.RightTrigger,
        PadControl.View, PadControl.Menu, PadControl.LeftStickClick, PadControl.RightStickClick,
        PadControl.DPadUp, PadControl.DPadDown, PadControl.DPadLeft, PadControl.DPadRight,
    ];

    /// <summary>The controls a role can move between, including its own. Not for extra buttons.</summary>
    public static IReadOnlyList<PadControl> SameKind(PadControl control) => Kinds.First(k => k.Contains(control));

    private static bool CanTake(PadControl control, PadControl role) =>
        PadControls.IsExtra(control) ? role == control || ExtraRoles.Contains(role) : SameKind(control).Contains(role);

    /// <summary>Whether a control can run a custom action. A stick and a whole D-pad cannot, since they are not pressed.</summary>
    public static bool CanRun(PadControl control) =>
        control is not (PadControl.LeftStick or PadControl.RightStick or PadControl.DPad or (>= PadControl.LeftStickUp and <= PadControl.RightStickRight));

    public string? ActionOf(PadControl control)
    {
        foreach (var (from, action) in Actions)
        {
            if (from == control) return action;
        }

        return null;
    }

    /// <summary>Lets a control run a custom action, or gives it back its role when the action is null.</summary>
    public ControlMap WithAction(PadControl control, string? action)
    {
        if (!CanRun(control)) throw new ArgumentException($"{control} cannot run an action.", nameof(control));
        var others = Actions.Where(a => a.Control != control);
        return new ControlMap(_roles, action is null ? others : others.Append((control, action)));
    }

    public PadControl RoleOf(PadControl control) => _roles[(int)control];
    public PadControl ControlFor(PadControl role) => (PadControl)Array.IndexOf(_roles, role);

    /// <summary>Builds a map from changed controls only, or returns null when a role is missing, doubled, or of another kind.</summary>
    public static ControlMap? FromChanges(IReadOnlyDictionary<PadControl, PadControl> changes, IReadOnlyDictionary<PadControl, string> actions)
    {
        var roles = (PadControl[])Default._roles.Clone();
        foreach (var (control, role) in changes)
        {
            if (!CanTake(control, role)) return null;
            roles[(int)control] = role;
        }

        if (!actions.Keys.All(CanRun)) return null;
        var swapped = roles[..(int)PadControl.LeftPaddle1];
        return swapped.Distinct().Count() == swapped.Length ? new ControlMap(roles, actions.Select(a => (a.Key, a.Value))) : null;
    }

    /// <summary>
    /// Gives a role to a control. The control that had it takes over everything the other one did, except for an extra button,
    /// which only repeats the role.
    /// </summary>
    public ControlMap Assign(PadControl control, PadControl role)
    {
        if (!CanTake(control, role)) throw new ArgumentException($"{control} cannot take the role of {role}.", nameof(role));
        var roles = (PadControl[])_roles.Clone();
        if (PadControls.IsExtra(control))
        {
            roles[(int)control] = role;
            return new ControlMap(roles, Actions.Where(a => a.Control != control));
        }

        var other = ControlFor(role);
        roles[(int)other] = roles[(int)control];
        roles[(int)control] = role;
        return new ControlMap(roles, Actions.Select(a => (a.Control == control ? other : a.Control == other ? control : a.Control, a.Action)));
    }

    public bool Equals(ControlMap? other) => ReferenceEquals(this, other) ||
        other is not null && _roles.AsSpan().SequenceEqual(other._roles) && Actions.SequenceEqual(other.Actions);
    public override bool Equals(object? obj) => Equals(obj as ControlMap);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var role in _roles) hash.Add(role);
        foreach (var action in Actions) hash.Add(action);
        return hash.ToHashCode();
    }
}
