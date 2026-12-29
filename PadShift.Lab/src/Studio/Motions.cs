namespace PadShift.Lab.Studio;

/// <summary>How a piece comes in when its page opens, or when it is there again.</summary>
internal enum Arrival {
    None,
    Fade,
    Rise,
    Drop,
    FromLeft,
    FromRight,
    Grow
}

/// <summary>How a piece moves all the time.</summary>
internal enum Drift {
    None,
    Float,
    Sway,
    Pulse,
    Breathe,
    Spin
}

/// <summary>What a piece does once when something happens.</summary>
internal enum Reaction {
    None,
    Bounce,
    Shake,
    Flash,
    Turn
}

/// <summary>Where a piece is and how it looks at one moment of a motion, compared with its usual place.</summary>
/// <param name="Turn">In degrees.</param>
internal readonly record struct Pose(double Opacity, double Scale, double Turn, double Right, double Down) {
    public static Pose Rest { get; } = new(1, 1, 0, 0, 0);

    /// <summary>Both at once.</summary>
    public Pose And(Pose other) {
        return new Pose(
            Opacity * other.Opacity, Scale * other.Scale, Turn + other.Turn, Right + other.Right, Down + other.Down
        );
    }
}

/// <summary>The motions that a piece can have. Each only depends on the time, so the same moment looks the
/// same.</summary>
internal static class Motions {
    /// <summary>How long coming in and reacting take, in milliseconds.</summary>
    public const int Short = 450;

    private const double Way = 48;

    /// <param name="passed">Milliseconds since it is there. Before its time a piece cannot be seen.</param>
    public static Pose Of(Arrival arrival, double passed) {
        var part = Math.Clamp(passed / Short, 0, 1);
        if (arrival == Arrival.None || part >= 1) return Pose.Rest;
        // Fast at first, and softly into its place.
        var left = Math.Pow(1 - part, 3);
        var pose = Pose.Rest with { Opacity = 1 - left };
        return arrival switch {
            Arrival.Rise => pose with { Down = Way * left }, Arrival.Drop => pose with { Down = -Way * left },
            Arrival.FromLeft =>
                pose with { Right = -Way * left }, Arrival.FromRight => pose with { Right = Way * left },
            Arrival.Grow => pose with { Scale = 1 - 0.3 * left }, _ => pose
        };
    }

    /// <param name="round">How much of a round has passed. Only the part after the point matters.</param>
    public static Pose Of(Drift drift, double round) {
        var wave = Math.Sin(round * 2 * Math.PI);
        return drift switch {
            Drift.Float => Pose.Rest with { Down = 8 * wave }, Drift.Sway => Pose.Rest with { Turn = 4 * wave },
            Drift.Pulse => Pose.Rest with { Scale = 1 + 0.04 * wave },
            Drift.Breathe => Pose.Rest with { Opacity = 0.7 + 0.3 * wave },
            Drift.Spin => Pose.Rest with { Turn = 360 * (round - Math.Floor(round)) }, _ => Pose.Rest
        };
    }

    /// <param name="passed">Milliseconds since it happened.</param>
    public static Pose Of(Reaction reaction, double passed) {
        var part = passed / Short;
        if (part is < 0 or >= 1) return Pose.Rest;
        var fading = (1 - part) * (1 - part);
        return reaction switch {
            Reaction.Bounce => Pose.Rest with { Scale = 1 + 0.2 * fading * Math.Sin(part * 3 * Math.PI) },
            Reaction.Shake => Pose.Rest with { Right = 12 * fading * Math.Sin(part * 6 * Math.PI) },
            Reaction.Flash => Pose.Rest with { Opacity = 1 - 0.8 * Math.Sin(part * Math.PI) },
            Reaction.Turn => Pose.Rest with { Turn = 360 * (1 - Math.Pow(1 - part, 3)) }, _ => Pose.Rest
        };
    }
}
