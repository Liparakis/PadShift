using PadShift.Core.Actions;

namespace PadShift.Core.Input;

/// <summary>A control named by its place on an Xbox controller. Its number is never saved.</summary>
/// <remarks>Any number of extra buttons follows after <see cref="Extra1"/>, see <see cref="PadControls.Extra"/>. They come last, since <see cref="ControlMap"/> finds the first control with a role.</remarks>
public enum PadControl {
    A,
    B,
    X,
    Y,
    LeftBumper,
    RightBumper,
    LeftTrigger,
    RightTrigger,
    View,
    Menu,
    LeftStick,
    RightStick,
    DPad,
    LeftStickUp,
    LeftStickDown,
    LeftStickLeft,
    LeftStickRight,
    RightStickUp,
    RightStickDown,
    RightStickLeft,
    RightStickRight,
    DPadUp,
    DPadDown,
    DPadLeft,
    DPadRight,
    LeftStickClick,
    RightStickClick,
    LeftPaddle1,
    RightPaddle1,
    LeftPaddle2,
    RightPaddle2,
    Extra1,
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
public sealed class ControlMap : IEquatable<ControlMap> {
    private static readonly PadControl[][] Kinds = [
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

    private ControlMap(
        PadControl[] roles,
        IEnumerable<(PadControl Control, string Action)> actions,
        IEnumerable<(PadGesture Gesture, string Action)> gestures,
        IEnumerable<(PadCombo Combo, string Action)> combos
    ) {
        _roles = roles;
        Actions = [.. actions.OrderBy(a => a.Control)];
        Gestures = [.. gestures.OrderBy(g => g.Gesture.Control).ThenBy(g => g.Gesture.Kind)];
        Combos = [
            .. combos.OrderBy(c => c.Combo.Starter).ThenBy(c => c.Combo.Buttons.Count)
                     .ThenBy(c => c.Combo.Id, StringComparer.Ordinal)
        ];
        ComboStarts = ComboNode.Build(Combos);
        var own = Gestures.Select(g => g.Gesture.Control).Concat(ComboStarts.Keys.Where(c => !IsLate(c))).ToHashSet();
        GestureControls = [
            .. PadControls.All.Where(c => !IsWindowButton(c) && (own.Contains(c) || UsualHoldOf(c) is not null))
                          .Select(c => new GestureSetup(
                                  c, ActionOf(new PadGesture(GestureKind.Hold, c)) ?? UsualHoldOf(c),
                                  ActionOf(new PadGesture(GestureKind.DoubleTap, c)),
                                  ComboStarts.ContainsKey(c), own.Contains(c)
                              )
                          )
        ];
    }

    public static ControlMap Default { get; } = new([.. PadControls.All], [], [], []);

    /// <summary>More than anyone can remember. It bounds the work for a profile from outside.</summary>
    public const int MostGestures = 256;

    /// <summary>Together with <see cref="PadCombo.Longest"/>, it keeps a profile small enough to be read again.</summary>
    public const int MostCombos = 500;

    /// <summary>The actions of holds and double taps.</summary>
    public IReadOnlyList<(PadGesture Gesture, string Action)> Gestures { get; }

    /// <summary>The actions of combos, by the button that is held and then from short to long.</summary>
    public IReadOnlyList<(PadCombo Combo, string Action)> Combos { get; }

    /// <summary>The combos by their first button, for reading them.</summary>
    internal IReadOnlyDictionary<PadControl, ComboNode> ComboStarts { get; }

    /// <summary>The gestures by control, for reading them.</summary>
    internal IReadOnlyList<GestureSetup> GestureControls { get; }

    /// <summary>The controls that run a custom action, by its ID. The action may not exist on this computer.</summary>
    public IReadOnlyList<(PadControl Control, string Action)> Actions { get; }

    /// <summary>The roles an extra button can repeat.</summary>
    public static IReadOnlyList<PadControl> ExtraRoles { get; } = [
        PadControl.A, PadControl.B, PadControl.X, PadControl.Y, PadControl.LeftBumper, PadControl.RightBumper,
        PadControl.LeftTrigger, PadControl.RightTrigger,
        PadControl.View, PadControl.Menu, PadControl.LeftStickClick, PadControl.RightStickClick,
        PadControl.DPadUp, PadControl.DPadDown, PadControl.DPadLeft, PadControl.DPadRight,
    ];

    /// <summary>The controls a role can move between, including its own. Not for extra buttons.</summary>
    public static IReadOnlyList<PadControl> SameKind(PadControl control) => Kinds.First(k => k.Contains(control));

    private static bool CanTake(PadControl control, PadControl role) =>
        PadControls.IsExtra(control) ? role == control || ExtraRoles.Contains(role) : SameKind(control).Contains(role);

    /// <summary>Whether a control can run a custom action. A stick and a whole D-pad cannot, since they are not pressed.</summary>
    public static bool CanRun(PadControl control) =>
        control is not (PadControl.LeftStick or PadControl.RightStick or PadControl.DPad
            or (>= PadControl.LeftStickUp and <= PadControl.RightStickRight));

    public string? ActionOf(PadControl control) {
        foreach (var (from, action) in Actions) {
            if (from == control) return action;
        }

        return null;
    }

    /// <summary>What holding a control does when its hold has no action of the user, see <see cref="UsualHolds"/>.</summary>
    public string? UsualHoldOf(PadControl control) => UsualHolds.Of(JobOf(control));

    /// <summary>The role a control plays in the end. Differs from <see cref="RoleOf"/> for a stick click, which goes along when the sticks are swapped,
    /// and for the halves of a touchpad, which click and right-click like on a laptop until they get another role.</summary>
    public PadControl JobOf(PadControl control) => control switch {
        PadControl.LeftStickClick when RoleOf(PadControl.LeftStick) == PadControl.RightStick => PadControl
            .RightStickClick,
        PadControl.RightStickClick when RoleOf(PadControl.RightStick) == PadControl.LeftStick => PadControl
            .LeftStickClick,
        _ when RoleOf(control) == control && PadControls.IsTouchpadHalf(control) => control == PadControls.TouchpadLeft
            ? PadControl.A
            : PadControl.X,
        _ => RoleOf(control),
    };

    public string? ActionOf(PadGesture gesture) => Gestures.FirstOrDefault(g => g.Gesture == gesture).Action;

    /// <summary>
    /// Whether a control can have a kind of gesture. LB, wherever it is, only has the double tap, since holding it controls
    /// windows at once. An extra button that repeats it can have all, since it only gets the role when it was no gesture.
    /// </summary>
    public bool Allows(PadControl control, GestureKind kind) =>
        CanRun(control) && (kind == GestureKind.DoubleTap || !IsWindowButton(control));

    private bool IsWindowButton(PadControl control) =>
        RoleOf(control) == PadControl.LeftBumper && !PadControls.IsExtra(control);

    /// <summary>Whether pressing a control does nothing until it is let go or held, because it has two jobs of its own.</summary>
    internal bool IsLate(PadControl control) =>
        !PadControls.IsExtra(control) &&
        RoleOf(control) is PadControl.B or PadControl.LeftBumper or PadControl.View or PadControl.Menu;

    public string? ActionOf(PadCombo combo) => Combos.FirstOrDefault(c => c.Combo.Equals(combo)).Action;

    /// <summary>Gives a combo an action, or takes the combo away when the action is null.</summary>
    /// <returns>The same map when there are <see cref="MostCombos"/> already.</returns>
    public ControlMap WithCombo(PadCombo combo, string? action) {
        var others = Combos.Where(c => !c.Combo.Equals(combo)).ToList();
        if (action is not null && others.Count == MostCombos) return this;
        return new ControlMap(_roles, Actions, Gestures, action is null ? others : others.Append((combo, action)));
    }

    /// <summary>Takes away every combo that starts with a control.</summary>
    public ControlMap WithoutCombos(PadControl starter) => new(
        _roles, Actions, Gestures, Combos.Where(c => c.Combo.Starter != starter)
    );

    /// <summary>Gives a gesture an action, or takes it away when the action is null.</summary>
    /// <returns>The same map when there are <see cref="MostGestures"/> already.</returns>
    public ControlMap WithGesture(PadGesture gesture, string? action) {
        if (!Allows(gesture.Control, gesture.Kind))
            throw new ArgumentException($"{gesture.Id} is not possible.", nameof(gesture));
        var others = Gestures.Where(g => g.Gesture != gesture).ToList();
        if (action is not null && others.Count == MostGestures) return this;
        return new ControlMap(_roles, Actions, action is null ? others : others.Append((gesture, action)), Combos);
    }

    /// <summary>Lets a control run a custom action, or gives it back its role when the action is null.</summary>
    public ControlMap WithAction(PadControl control, string? action) {
        if (!CanRun(control)) throw new ArgumentException($"{control} cannot run an action.", nameof(control));
        var others = Actions.Where(a => a.Control != control);
        return new ControlMap(_roles, action is null ? others : others.Append((control, action)), Gestures, Combos);
    }

    /// <summary>Whether a control runs the same actions in another map: when pressed, in gestures, and in the combos it starts.</summary>
    public bool RunsTheSame(PadControl control, ControlMap other) => ActionOf(control) == other.ActionOf(control)
                                                                     && Gestures.Where(g => g.Gesture.Control == control
                                                                     ).SequenceEqual(
                                                                         other.Gestures.Where(g =>
                                                                             g.Gesture.Control == control
                                                                         )
                                                                     )
                                                                     && Combos.Where(c => c.Combo.Starter == control)
                                                                              .SequenceEqual(
                                                                                  other.Combos.Where(c =>
                                                                                      c.Combo.Starter == control
                                                                                  )
                                                                              );

    public PadControl RoleOf(PadControl control) => _roles[(int) control];
    public PadControl ControlFor(PadControl role) => (PadControl) Array.IndexOf(_roles, role);

    /// <summary>Builds a map from changed controls only, or returns null when a role is missing, doubled, or of another kind.</summary>
    public static ControlMap? FromChanges(
        IReadOnlyDictionary<PadControl, PadControl> changes,
        IReadOnlyDictionary<PadControl, string> actions,
        IReadOnlyDictionary<PadGesture, string>? gestures = null,
        IReadOnlyDictionary<PadCombo, string>? combos = null
    ) {
        var roles = (PadControl[]) Default._roles.Clone();
        foreach (var (control, role) in changes) {
            if (!CanTake(control, role)) return null;
            roles[(int) control] = role;
        }

        if (!actions.Keys.All(CanRun)) return null;
        var swapped = roles[..(int) PadControl.LeftPaddle1];
        if (swapped.Distinct().Count() != swapped.Length || gestures?.Count > MostGestures ||
            combos?.Count > MostCombos) return null;
        var map = new ControlMap(
            roles, actions.Select(a => (a.Key, a.Value)), gestures?.Select(g => (g.Key, g.Value)) ?? [],
            combos?.Select(c => (c.Key, c.Value)) ?? []
        );
        return map.Gestures.All(g => map.Allows(g.Gesture.Control, g.Gesture.Kind)) ? map : null;
    }

    /// <summary>
    /// Gives a role to a control. The control that had it takes over everything the other one did, except for an extra button,
    /// which only repeats the role.
    /// </summary>
    public ControlMap Assign(PadControl control, PadControl role) {
        if (!CanTake(control, role))
            throw new ArgumentException($"{control} cannot take the role of {role}.", nameof(role));
        var roles = (PadControl[]) _roles.Clone();
        if (PadControls.IsExtra(control)) {
            roles[(int) control] = role;
            return new ControlMap(roles, Actions.Where(a => a.Control != control), Gestures, Combos);
        }

        var other = ControlFor(role);
        roles[(int) other] = roles[(int) control];
        roles[(int) control] = role;
        return new ControlMap(
            roles, Actions.Select(a => (Moved(a.Control), a.Action)),
            Gestures.Select(g => (g.Gesture.Moved(Moved), g.Action)),
            Combos.Select(c => (c.Combo.Moved(Moved), c.Action))
        );

        PadControl Moved(PadControl from) => from == control ? other : from == other ? control : from;
    }

    public bool Equals(ControlMap? other) => ReferenceEquals(this, other) ||
                                             other is not null && _roles.AsSpan().SequenceEqual(other._roles) &&
                                             Actions.SequenceEqual(other.Actions) &&
                                             Gestures.SequenceEqual(other.Gestures) &&
                                             Combos.SequenceEqual(other.Combos);

    public override bool Equals(object? obj) => Equals(obj as ControlMap);

    public override int GetHashCode() {
        var hash = new HashCode();
        foreach (var role in _roles) hash.Add(role);
        foreach (var action in Actions) hash.Add(action);
        foreach (var gesture in Gestures) hash.Add(gesture);
        foreach (var combo in Combos) hash.Add(combo);
        return hash.ToHashCode();
    }
}

/// <summary>What a control waits for before it does its usual job.</summary>
/// <param name="IsStarter">Whether a combo starts with it.</param>
/// <param name="IsOwn">Whether the user gave it a gesture or a combo. If not, it only has its usual hold.</param>
internal readonly record struct GestureSetup(
    PadControl Control,
    string? Hold,
    string? DoubleTap,
    bool IsStarter,
    bool IsOwn
);
