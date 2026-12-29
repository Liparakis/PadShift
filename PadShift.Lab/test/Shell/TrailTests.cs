using Avalonia.Controls;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Tests.Shell;

public sealed class TrailTests {
    private readonly Trail _trail = new();

    [Fact]
    public void BackLeadsToTheScreenBeforeWithWhatWasFocused() {
        var (settings, menu) = (new Stop("settings", true), new Stop("menu"));
        _trail.Go(settings, "page", menu);
        _trail.Go(menu, "draw", new Stop("editor", true));

        Assert.Equal(new Trail.Step(menu, "draw"), _trail.Back());
        Assert.Equal(new Trail.Step(settings, "page"), _trail.Back());
        Assert.Null(_trail.Back());
    }

    [Fact]
    public void AnEditorOpenedWhileArrangingLeadsBackToArranging() {
        var settings = new Stop("settings", true);
        _trail.Go(settings, "arrange", null);
        _trail.Go(null, "cover:a", new Stop("button", true));

        Assert.Equal(new Trail.Step(null, "cover:a"), _trail.Back());
        Assert.Equal(settings, _trail.Back()?.Screen);
    }

    [Fact]
    public void AScreenOnTheWayIsGoneBackToInsteadOfOpenedTwice() {
        _trail.Go(new Stop("a"), "", new Stop("b"));
        _trail.Go(new Stop("b"), "", new Stop("c"));
        _trail.Go(new Stop("c"), "", new Stop("a"));

        Assert.Empty(_trail.Steps);
    }

    [Fact]
    public void ShowingAChangeOrListeningForAButtonAddsNoStep() {
        _trail.Go(new Stop("a"), "", new Stop("a"));
        _trail.Go(new Stop("listening", isRecording: true), "", new Stop("b"));

        Assert.Empty(_trail.Steps);
    }

    private sealed class Stop(string name, bool isPage = false, bool isRecording = false) : Screen(null!) {
        public override string Title => name;
        public override string FirstFocus => "";
        public override bool IsPage => isPage;
        public override bool IsRecording => isRecording;
        public override object Identity => name;

        public override Control Build() => new();
    }
}
