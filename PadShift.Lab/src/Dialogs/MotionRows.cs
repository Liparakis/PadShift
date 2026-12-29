using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>What can be set about how a piece of a design moves, what it reacts to, and what is heard then.</summary>
internal sealed class MotionRows(StudioDialog studio, PieceRows all) {
    public IEnumerable<RowScreen.Line> Build(Element piece) {
        yield return all.Cycle(
            "appears", Texts.Of("design.appears"), [.. Enum.GetNames<Arrival>()], piece.Appears.ToString(), NameOf,
            v => Try(p => p with { Appears = Enum.Parse<Arrival>(v!) })
        );
        if (piece.Appears != Arrival.None)
            yield return all.Slide(
                "appears-after", Texts.Of("design.after"), 0, 3000, 50, 0, piece.AppearsAfter,
                (p, v) => p with { AppearsAfter = v }, " ms"
            );
        yield return all.Cycle(
            "moves", Texts.Of("design.keeps_moving"), [.. Enum.GetNames<Drift>()], piece.Moves.ToString(), NameOf,
            v => Try(p => p with { Moves = Enum.Parse<Drift>(v!) })
        );
        if (piece.Moves != Drift.None)
            yield return all.Slide(
                "moves-time", Texts.Of("design.one_round"), 500, 20_000, 500, 4000, piece.MovesTime,
                (p, v) => p with { MovesTime = v }, " ms"
            );
        yield return all.Cycle(
            "reacts-to", Texts.Of("design.reacts_when"), [null, .. LiveValue.Events], piece.ReactsTo,
            v => v switch {
                LiveValue.Pressed => Texts.Of("design.it_is_pressed"),
                LiveValue.Chosen => Texts.Of("design.it_is_selected"),
                LiveValue.Appeared => Texts.Of("design.it_appears"),
                _ => LiveRows.NameOfState(v, Texts.Of("design.never"))
            }, v => studio.Set(p => p with { ReactsTo = v })
        );
        if (piece.ReactsTo is null) yield break;
        yield return all.Cycle(
            "reacts", Texts.Of("design.motion"), [.. Enum.GetNames<Reaction>()], piece.Reacts.ToString(), NameOf,
            v => Try(p => p with { Reacts = Enum.Parse<Reaction>(v!) })
        );
        var isFile = piece.Sound is { } sound && SoundFile.IsOne(sound);
        yield return all.Cycle(
            "sound", Texts.Of("design.sound"),
            isFile ? [null, .. DesignSounds.Own, piece.Sound] : [null, .. DesignSounds.Own], piece.Sound, NameOfSound,
            v => Try(p => p with { Sound = v })
        );
        yield return studio.WordRow(
            "sound-file", Texts.Of("design.sound_of_your_own"), Texts.Of("design.choose"), studio.Pictures.PickSound
        );
    }

    // Shown once where it is drawn, since nothing moves there otherwise.
    private void Try(Func<Element, Element> change) {
        studio.Window.Studio.Tried = studio.Piece?.Id;
        studio.Set(change);
    }

    private static string NameOfSound(string? name) {
        return name switch {
            null => Texts.Of("design.none"), "click" => Texts.Of("design.sound_click"),
            "pop" => Texts.Of("design.sound_pop"), "chime" => Texts.Of("design.sound_chime"),
            "low" => Texts.Of("design.sound_low"), _ => Texts.Of("design.your_own")
        };
    }

    private static string NameOf(string? motion) {
        return motion switch {
            nameof(Arrival.Fade) => Texts.Of("design.fades_in"), nameof(Arrival.Rise) => Texts.Of("design.rises"),
            nameof(Arrival.Drop) => Texts.Of("design.drops"),
            nameof(Arrival.FromLeft) => Texts.Of("design.comes_from_the_left"),
            nameof(Arrival.FromRight) => Texts.Of("design.comes_from_the_right"),
            nameof(Arrival.Grow) => Texts.Of("design.grows"), nameof(Drift.Float) => Texts.Of("design.floats"),
            nameof(Drift.Sway) => Texts.Of("design.sways"), nameof(Drift.Pulse) => Texts.Of("design.pulses"),
            nameof(Drift.Breathe) => Texts.Of("design.breathes"), nameof(Drift.Spin) => Texts.Of("design.spins"),
            nameof(Reaction.Bounce) => Texts.Of("design.bounces"),
            nameof(Reaction.Shake) => Texts.Of("design.shakes"), nameof(Reaction.Flash) => Texts.Of("design.flashes"),
            nameof(Reaction.Turn) => Texts.Of("design.turns_around"), _ => Texts.Of("design.none")
        };
    }
}
