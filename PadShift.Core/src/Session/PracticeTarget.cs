using System.Numerics;
using PadShift.Core.Scene;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <param name="Abilities">What helps to hit it, whatever the session itself uses.</param>
public sealed record PracticeTarget(Target Target, Abilities Abilities) {
    internal Target? Near(Vector2 pointer, double radius) {
        return Vector2.Distance(Target.Visible.Clamp(pointer), pointer) <= radius ? Target : null;
    }
}
