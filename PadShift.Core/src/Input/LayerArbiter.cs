using System.Numerics;

namespace PadShift.Core.Input;

public enum InputLayer
{
    Base,
    /// <summary>LB held: window manipulation.</summary>
    Window,
    /// <summary>View held: lab controls.</summary>
    Lab,
}

/// <summary>
/// Decides which layer owns each input. An input belongs to the layer in which it was engaged until
/// it is released, so pressing or releasing LB never redirects a stick or button already in use.
/// </summary>
/// <remarks>
/// A modifier has no hold threshold. The first other input engaged while it is held activates the
/// layer in the same update. A modifier released with nothing else engaged reports a tap.
/// </remarks>
public sealed class LayerArbiter
{
    // A stick must fall well below the claim threshold to count as released. Otherwise it could
    // flicker between owners while held near the threshold.
    private const double ReleaseRatio = 0.6;

    private readonly PadButtons[] _held = new PadButtons[3];
    private readonly PadButtons[] _pressed = new PadButtons[3];
    private readonly PadButtons[] _released = new PadButtons[3];
    private InputLayer? _leftOwner;
    private InputLayer? _rightOwner;
    private PadButtons _previous;
    private bool _modifierUsed;

    /// <summary>The layer whose modifier is held, or <see cref="InputLayer.Base"/>.</summary>
    public InputLayer Modifier { get; private set; }

    /// <summary>True once another input was engaged under the held modifier.</summary>
    public bool ModifierUsed => Modifier != InputLayer.Base && _modifierUsed;

    public bool LeftBumperTapped { get; private set; }
    public bool ViewTapped { get; private set; }

    public bool Pressed(InputLayer layer, PadButtons button) => (_pressed[(int)layer] & button) != 0;
    public bool Released(InputLayer layer, PadButtons button) => (_released[(int)layer] & button) != 0;
    public bool Held(InputLayer layer, PadButtons button) => (_held[(int)layer] & button) != 0;
    public PadButtons HeldButtons(InputLayer layer) => _held[(int)layer];
    public bool OwnsLeftStick(InputLayer layer) => _leftOwner == layer;
    public bool OwnsRightStick(InputLayer layer) => _rightOwner == layer;

    /// <param name="hasWindowLayer">False while LB is an ordinary button, such as during typing.</param>
    public void Update(in PadState state, bool triggerPressed, double chordThreshold, bool hasWindowLayer = true)
    {
        var pressed = state.Buttons & ~_previous;
        var released = _previous & ~state.Buttons;
        _previous = state.Buttons;
        LeftBumperTapped = ViewTapped = false;

        // The modifier starts first so another input arriving in the same update counts as a chord.
        if (Modifier == InputLayer.Base)
        {
            if (hasWindowLayer && (pressed & PadButtons.LeftBumper) != 0) Begin(InputLayer.Window, state, chordThreshold);
            else if ((pressed & PadButtons.View) != 0) Begin(InputLayer.Lab, state, chordThreshold);
        }

        // Under one modifier, the other modifier's button is an ordinary button.
        var ordinary = ~(Modifier switch
        {
            InputLayer.Window => PadButtons.LeftBumper,
            InputLayer.Lab => PadButtons.View,
            _ => hasWindowLayer ? PadButtons.LeftBumper | PadButtons.View : PadButtons.View,
        });
        AssignButtons(pressed & ordinary, released & ordinary);
        _leftOwner = Claim(_leftOwner, state.LeftStick.Length(), chordThreshold);
        _rightOwner = Claim(_rightOwner, state.RightStick.Length(), chordThreshold);
        if (triggerPressed && Modifier != InputLayer.Base) _modifierUsed = true;

        var modifierButton = Modifier switch
        {
            InputLayer.Window => PadButtons.LeftBumper,
            InputLayer.Lab => PadButtons.View,
            _ => PadButtons.None,
        };
        if (modifierButton != PadButtons.None && (state.Buttons & modifierButton) == 0)
        {
            if (!_modifierUsed)
            {
                LeftBumperTapped = Modifier == InputLayer.Window;
                ViewTapped = Modifier == InputLayer.Lab;
            }

            Modifier = InputLayer.Base;
        }
    }

    /// <summary>Forgets all ownership. Buttons still held are ignored until pressed again.</summary>
    public void Reset(in PadState current)
    {
        Array.Clear(_held);
        Array.Clear(_pressed);
        Array.Clear(_released);
        _previous = current.Buttons;
        _leftOwner = _rightOwner = null;
        Modifier = InputLayer.Base;
        _modifierUsed = LeftBumperTapped = ViewTapped = false;
    }

    private void Begin(InputLayer layer, in PadState state, double threshold)
    {
        Modifier = layer;
        _modifierUsed = false;

        // A stick below the claim threshold is at rest or drifting, so it is free for the new layer.
        // A stick beyond it is in deliberate use and stays with its current owner.
        if (state.LeftStick.Length() < threshold) _leftOwner = null;
        else _leftOwner ??= InputLayer.Base;
        if (state.RightStick.Length() < threshold) _rightOwner = null;
        else _rightOwner ??= InputLayer.Base;
    }

    private void AssignButtons(PadButtons pressed, PadButtons released)
    {
        for (var i = 0; i < _held.Length; i++)
        {
            _released[i] = _held[i] & released;
            _held[i] &= ~released;
            _pressed[i] = i == (int)Modifier ? pressed : PadButtons.None;
            _held[i] |= _pressed[i];
        }

        if (pressed != PadButtons.None) _modifierUsed = true;
    }

    private InputLayer? Claim(InputLayer? owner, double magnitude, double threshold)
    {
        var releaseLevel = threshold * ReleaseRatio;
        if (Modifier == InputLayer.Base)
        {
            // Outside a modifier the base layer sees everything, including small movements, except a
            // stick still held from a layer that just ended.
            return owner is null or InputLayer.Base || magnitude < releaseLevel ? InputLayer.Base : owner;
        }

        if (owner is not null && owner != Modifier && magnitude < releaseLevel) owner = null;
        if (owner == Modifier && magnitude < releaseLevel) return null;
        if (owner is null && magnitude >= threshold)
        {
            _modifierUsed = true;
            return Modifier;
        }

        return owner;
    }
}
