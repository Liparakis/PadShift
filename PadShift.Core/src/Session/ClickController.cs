using PadShift.Core.Diagnostics;
using PadShift.Core.Discovery;
using PadShift.Core.Scene;

namespace PadShift.Core.Session;

public enum ClickResult { None, Pressed, Refused }

/// <summary>
/// Sends clicks. A click on a target the user jumped to is checked with the app first, because the
/// target may have moved since it was read. A click placed by hand is sent at once.
/// </summary>
public sealed class ClickController(IDesktop desktop, IDiscovery discovery, LabTimings timings)
{
    private PointerButton _waitingButton;
    private bool _waiting;
    private bool _releaseWhenPressed;
    private double _waitingSince;

    /// <summary>True while the primary button is held on the desktop.</summary>
    public bool IsHeld { get; private set; }
    public bool IsWaiting => _waiting;

    public ClickResult Press(PointerButton button, Target? jumpedTo, double now)
    {
        if (_waiting) return ClickResult.None;
        if (jumpedTo is null) return Send(button);
        discovery.BeginCheck(jumpedTo);
        _waiting = true;
        _waitingButton = button;
        _waitingSince = now;
        _releaseWhenPressed = false;
        return ClickResult.None;
    }

    public void Release()
    {
        // A quick pull can end before the check does. The click still completes.
        if (_waiting && _waitingButton == PointerButton.Primary) _releaseWhenPressed = true;
        else ReleaseHeld();
    }

    public ClickResult Update(double now, double timeoutSeconds)
    {
        if (!_waiting) return ClickResult.None;
        var result = discovery.PollCheck();
        var expired = now - _waitingSince >= timeoutSeconds;
        if (result == CheckResult.Pending && !expired) return ClickResult.None;

        _waiting = false;
        timings.Verification.Add((now - _waitingSince) * 1000);
        if (result != CheckResult.Confirmed) return ClickResult.Refused;
        Send(_waitingButton);
        if (_releaseWhenPressed) ReleaseHeld();
        return ClickResult.Pressed;
    }

    /// <summary>Drops any waiting click and releases the button. Safe to call at any time.</summary>
    public void Cancel()
    {
        _waiting = false;
        ReleaseHeld();
    }

    private ClickResult Send(PointerButton button)
    {
        // A and RT can overlap. The button is already down.
        if (button == PointerButton.Primary && IsHeld) return ClickResult.None;
        desktop.SetButton(button, true);
        if (button == PointerButton.Primary) IsHeld = true;
        else desktop.SetButton(button, false);
        return ClickResult.Pressed;
    }

    private void ReleaseHeld()
    {
        if (!IsHeld) return;
        IsHeld = false;
        desktop.SetButton(PointerButton.Primary, false);
    }
}
