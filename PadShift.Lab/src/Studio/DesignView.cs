using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>Shows a design. Its pieces with an action are buttons.</summary>
internal sealed class DesignView : Canvas {
    // The clock and the battery do not need more, and this keeps an idle page from working.
    private const long TextPause = 500;

    private static readonly TimeSpan Flash = TimeSpan.FromMilliseconds(130);

    private readonly AppWindow _app;
    private readonly List<(ElementView View, Element Element, LiveText? Text)> _pieces = [];
    private long _nextTexts;

    /// <param name="isUsed">Whether its buttons can be pressed. Otherwise it is only a picture.</param>
    /// <param name="skin">The one it is shown in, when that is not the one in use.</param>
    public DesignView(AppWindow app, Design design, bool isUsed, Theme? skin = null) {
        _app = app;
        var theme = skin ?? app.Skin;
        (Width, Height, ClipToBounds) = (design.Width, design.Height, false);
        // The window scales its sheet, so a picture needs more pixels than the sheet has.
        var scale = Math.Clamp(app.Bounds.Width / 1280 * app.RenderScaling, 1, 2.5);
        foreach (var element in design.Elements) {
            var view = new ElementView(element, design, app.Studio, theme, app.Library.Shown, scale);
            var text = element is { Kind: ElementKind.Text, Text: { } written } ? new LiveText(written) : null;
            _pieces.Add((view, element, text?.IsLive == true ? text : null));
            Control part = isUsed && element.Action is not null ? BuildButton(design, element, view, theme) : view;
            if (part == view && element.Turn != 0) part = new Panel { Children = { view } };
            if (element.Turn != 0)
                (part.RenderTransform, part.RenderTransformOrigin) = (
                    new RotateTransform(element.Turn), RelativePoint.Center
                );
            SetLeft(part, element.X);
            SetTop(part, element.Y);
            Children.Add(part);
        }

        ShowTexts();
    }

    /// <summary>What is focused to press a piece.</summary>
    public static string IdOf(Design design, Element element) {
        return $"{design.Id}#{element.Id}";
    }

    public void Live(in PadState reading) {
        foreach (var (view, _, _) in _pieces) view.Live(reading, _app.Monitor.Battery, _app.PrefersStillness);
        if (Environment.TickCount64 >= _nextTexts) ShowTexts();
    }

    private void ShowTexts() {
        _nextTexts = Environment.TickCount64 + TextPause;
        foreach (var (view, _, text) in _pieces)
            if (text is not null) view.Text = text.Fill(ValueOf);
    }

    private string ValueOf(string name) {
        return name switch {
            "time" => DateTime.Now.ToString("t", CultureInfo.CurrentCulture),
            "date" => DateTime.Now.ToString("D", CultureInfo.CurrentCulture),
            "battery" => _app.Monitor.Battery is { } battery ? $"{battery.Percent} %" : "–",
            "controller" => _app.Library.Shown.Name,
            "profile" => _app.Library.Current.Name,
            _ => _app.Studio.Scripts.Of(name[LiveText.Script.Length..])
        };
    }

    private ActionButton BuildButton(Design design, Element element, ElementView view, Theme theme) {
        var label = element is { Kind: ElementKind.Text, Text: { Length: > 0 } text }
            ? text
            : _app.Actions.NameOf(element.Action!);
        var button = new ActionButton(
            IdOf(design, element), ButtonLook.Spot, theme, view, () => {
                view.Press(true, _app.PrefersStillness);
                DispatcherTimer.RunOnce(() => view.Press(false, _app.PrefersStillness), Flash);
                WindowActions.Run(_app, element.Action!);
            }, label
        ) {
            // Without a look of its own for that, the usual outline shows what is selected.
            LightsUp = element.Selected is not null && element.Selected != Change.None,
            Width = element.Width, Height = element.Height, CornerRadius = new CornerRadius(element.Round)
        };
        button.GotFocus += (_, _) => view.Select(true, _app.PrefersStillness);
        button.LostFocus += (_, _) => view.Select(false, _app.PrefersStillness);
        button.PropertyChanged += (_, e) => {
            if (e.Property == Button.IsPressedProperty) view.Press(button.IsPressed, _app.PrefersStillness);
        };
        return button;
    }
}
