using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using Path = Avalonia.Controls.Shapes.Path;

namespace PadShift.Lab.Widgets;

/// <summary>
///     The controller as the whole page: a quiet word beside each button, and in large letters what the selected one
///     does. A button that does nothing has no word, but can still be selected.
/// </summary>
internal sealed class StageWidget(AppWindow app) : HomeScreen(app) {
    private const string ExtrasId = "extras";

    // Where the highest point of every controller is, below the tabs.
    private const double Top = 76;
    private const double HintsTop = 672;
    private const double LabelSize = 15;
    private const double LabelHeight = 28;
    private const double Highest = 62;
    private const double Dim = 0.62;

    // Between a word and the controller.
    private const double Gap = 14;

    // Lower than this on the sheet, the word of a stick is below the controller instead of beside it.
    private const double LowStick = 240;
    public static readonly Size Size = DeskLayout.Sheet;

    // Smaller while widgets stand in a row below it. The words keep their size.
    private bool IsSmall => App.Desk.HasRow;
    private double PadWidth => IsSmall ? 620 : 1040;
    private double Scale => PadWidth / ControllerArt.SheetWidth;
    private double Left => (Size.Width - PadWidth) / 2;
    private double HeadlineTop => IsSmall ? 394 : 582;

    private readonly Panel _headline = new() { Width = Size.Width };
    private readonly Dictionary<PadControl, ActionButton> _labels = [];
    private EyesView? _eyes;
    private PadView? _pad;
    private PadState _reading;
    private PadSelection? _selection;

    public override string Title => Texts.Of("controller.controller");

    private ControllerType Type => App.Library.Shown;

    // On the page, for the shown type.
    private double PadTop => Top - (TopOf(ControllerArt.Of(Type)) + PadView.Headroom) * Scale;

    public override bool Handle(AppCommand command, string focus) {
        if (!IsCarrying) return Pages.Handle(App, command, Pages.Controller);
        if (command != AppCommand.Back) return false;
        Cancel();
        return true;
    }

    public override void Focused(string id) {
        FocusedId = id;
        ShowSelected();
        if (_eyes is null) return;
        var art = ControllerArt.Of(Type);
        Vector way = PartOf(id) is { } part && !PadControls.IsTouchpadHalf(part)
            ? art.BoxOf(part).Center - art.Face.Center
            : default;
        _eyes.Look = way == default ? default : way / Math.Max(1, way.Length);
    }

    public override void LookAway(Vector direction) {
        if (_eyes is not null) _eyes.Look = direction;
    }

    public override void Live(in PadState reading) {
        if (_pad is not null) _pad.Reading = reading;
        _selection?.Follow(reading);
        var before = _reading;
        _reading = reading;
        foreach (var control in _labels.Keys)
            if (IsDown(control, before) != IsDown(control, reading)) {
                ShowLabels();
                return;
            }
    }

    /// <summary>What nothing else may cover: the controller with its words, the large words, and what the buttons do.</summary>
    public static Rect[] SolidParts(bool isSmall) {
        return isSmall
            ? [new Rect(170, 60, 940, 334), new Rect(400, 394, 480, 78), new Rect(980, 668, 300, 52)]
            : [new Rect(90, 60, 1100, 380), new Rect(210, 440, 860, 110), new Rect(400, 550, 480, 118), new Rect(980, 668, 300, 52)];
    }

    /// <summary>Only the controller, without its words.</summary>
    public override Control BuildCard() {
        var sheet = NewSheet();
        Place(sheet, new PadView(Type, Theme, PadWidth), Left, PadTop);
        return sheet;
    }

    public override Control Build() {
        var allowed = Carried is { } carried ? ControlMap.SameKind(carried).ToHashSet() : null;
        var isAwake = App.Session.View.State == SessionState.Running || Type != App.Library.Connected;
        var sheet = NewSheet();
        _pad = new PadView(Type, Theme, PadWidth) {
            Clear = allowed, IsAwake = isAwake, IsHitTestVisible = false,
            Reading = Type == App.Library.Connected ? App.Monitor.Latest : default
        };
        Place(sheet, _pad, Left, PadTop);
        Place(sheet, BuildSpots(allowed, isAwake), Left, PadTop + PadView.Headroom * Scale);
        AddLabels(sheet, allowed);
        (_headline.Parent as Panel)?.Children.Remove(_headline);
        _headline.Height = IsSmall ? 78 : 90;
        Place(sheet, _headline, 0, HeadlineTop);
        Place(sheet, BuildHints(), 0, HintsTop);
        if (Type.Extras.Count > 0 && !IsCarrying) Place(sheet, BuildExtras(), DeskLayout.Margin - 10, HintsTop);
        ShowSelected();
        return sheet;
    }

    // Everything on the controller itself, on the controller's own sheet.
    private Canvas BuildSpots(HashSet<PadControl>? allowed, bool isAwake) {
        var spots = new Canvas {
            Width = ControllerArt.SheetWidth, Height = ControllerArt.SheetHeight,
            RenderTransform = new ScaleTransform(Scale, Scale), RenderTransformOrigin = RelativePoint.TopLeft
        };
        var face = ButtonOutline.OfFace(Type).Box;
        _eyes = new EyesView(Math.Min(7.5, Math.Min(face.Width / 16, face.Height / 5.5))) {
            IsOpen = isAwake, IsTall = true, IsHitTestVisible = false, Width = face.Width, Height = face.Height
        };
        Place(spots, _eyes, face.X, face.Y);
        Place(spots, _selection = new PadSelection(Type, Theme), 0, 0);
        foreach (var control in ControllerArt.SpotsOf(Type).Where(c => allowed?.Contains(c) != false)) {
            var outline = ButtonOutline.Of(control, Type);
            Place(
                spots, new ActionButton(
                    IdOf(control), ButtonLook.Spot, Theme, new Panel(), () => Press(control),
                    $"{ButtonNames.Of(control, Type)}: {Job(control, false)}"
                ) {
                    Outline = outline, HasOwnLight = true, Width = outline.Box.Width, Height = outline.Box.Height,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Stretch
                }, outline.Box.X, outline.Box.Y
            );
        }

        return spots;
    }

    private void AddLabels(Canvas sheet, HashSet<PadControl>? allowed) {
        _labels.Clear();
        var art = ControllerArt.Of(Type);
        var body = ButtonOutline.OfBody(Type);
        var dPad = allowed?.Contains(PadControl.DPad) == true
            ? [PadControl.DPad]
            : ControlMap.SameKind(PadControl.DPadUp);
        List<PadControl> sides = [
            PadControl.LeftTrigger, PadControl.RightTrigger, PadControl.LeftBumper, PadControl.RightBumper,
            PadControl.Y, PadControl.B, PadControl.X, PadControl.A, .. dPad
        ];
        foreach (var stick in new[] { PadControl.LeftStick, PadControl.RightStick }) {
            var box = art.BoxOf(stick);
            var at = OnPage(new Point(box.Center.X, body.BottomAt(box.Center.X)));
            if (box.Center.Y < LowStick || at.Y + LabelHeight > HeadlineTop) sides.Add(stick);
            else if (Label(stick) is { } below) Place(sheet, below, at.X - below.Width / 2, at.Y + 6);
        }

        // Between the shoulder buttons is only room for two words while the controller is large.
        if (IsSmall) sides.AddRange([PadControl.View, PadControl.Menu]);
        foreach (var isLeft in new[] { true, false }) AddSide(isLeft);
        if (IsSmall) return;
        AddSmall(PadControl.View, true);
        AddSmall(PadControl.Menu, false);
        return;

        // In the order of the buttons, along the edge of the controller.
        void AddSide(bool isLeft) {
            var column = sides.Where(c => art.BoxOf(c).Center.X < ControllerArt.SheetWidth / 2 == isLeft)
                              .OrderBy(c => Math.Round(art.BoxOf(c).Center.Y / 12))
                              .ThenBy(c => isLeft ? art.BoxOf(c).X : -art.BoxOf(c).X)
                              .Select(c => (Control: c, View: Label(c))).Where(l => l.View is not null).ToList();
            var tops = Spread([.. column.Select(l => OnPage(art.BoxOf(l.Control).Center).Y - LabelHeight / 2)]);
            for (var i = 0; i < column.Count; i++) {
                var (control, view) = column[i];
                var y = (tops[i] + LabelHeight / 2 - PadTop) / Scale - PadView.Headroom;
                var edge = EdgeAt(y, isLeft);
                var x = OnPage(new Point(edge, 0)).X;
                Place(sheet, view!, isLeft ? x - Gap - view!.Width : x + Gap, tops[i]);
            }
        }

        // The outermost of the body and the shoulder buttons.
        double EdgeAt(double y, bool isLeft) {
            var edges = new[] {
                body, ButtonOutline.Of(isLeft ? PadControl.LeftBumper : PadControl.RightBumper, Type),
                ButtonOutline.Of(isLeft ? PadControl.LeftTrigger : PadControl.RightTrigger, Type)
            }.Where(o => o.Box.Top <= y && y <= o.Box.Bottom).Select(o => o.EdgeAt(y, isLeft).X).DefaultIfEmpty(
                isLeft ? body.Box.Left : body.Box.Right
            );
            return isLeft ? edges.Min() : edges.Max();
        }

        // Above the controller, in the room between the shoulder buttons.
        void AddSmall(PadControl control, bool isLeft) {
            if (Label(control) is not { } view) return;
            var width = view.Width;
            // Where the shoulder buttons end at the height of the word.
            var low = body.TopAt(art.BoxOf(control).Center.X) - 4 / Scale;
            var ends = new[] { low, low - LabelHeight / 2 / Scale, low - LabelHeight / Scale }.SelectMany(y =>
                (isLeft
                    ? new[] { PadControl.LeftBumper, PadControl.LeftTrigger }
                    : [PadControl.RightBumper, PadControl.RightTrigger])
                .Select(c => ButtonOutline.Of(c, Type)).Where(o => o.Box.Top < y && y < o.Box.Bottom)
                .Select(o => o.EdgeAt(y, !isLeft).X)
            ).DefaultIfEmpty(isLeft ? body.Box.Left : body.Box.Right).ToList();
            var (from, to) = isLeft
                ? (OnPage(new Point(ends.Max(), 0)).X + Gap, Size.Width / 2 - 2 * Gap)
                : (Size.Width / 2 + 2 * Gap, OnPage(new Point(ends.Min(), 0)).X - Gap);
            var middle = OnPage(art.BoxOf(control).Center).X - width / 2;
            // The shoulder buttons matter more than the gap in the middle, when there is little room.
            var x = isLeft
                ? Math.Max(from, Math.Min(middle, to - width))
                : Math.Min(to - width, Math.Max(middle, from));
            var edge = Math.Min(body.TopAt(OnSheet(x)), body.TopAt(OnSheet(x + width)));
            Place(sheet, view, x, OnPage(new Point(0, edge)).Y - LabelHeight - 4);
        }

        // Without a word there is no label. It is measured, so it can be put beside something.
        ActionButton? Label(PadControl control) {
            var isStick = control is PadControl.LeftStick or PadControl.RightStick;
            if (!isStick && Map.ActionOf(control) == BuiltInActions.Nothing) return null;
            var isLeft = art.BoxOf(control).Center.X < ControllerArt.SheetWidth / 2;
            var text = Text(Job(control, true), LabelSize);
            (text.TextWrapping, text.FontFamily) = (TextWrapping.NoWrap, App.FontFamily);
            var glyph = new GlyphView(control, Type.Symbols, 16);
            var content = isLeft ? Row(8, text, glyph) : Row(8, glyph, text);
            // The button itself has no size before it is on the page.
            content.Measure(Size.Infinity);
            var label = _labels[control] = new ActionButton(
                LabelPrefix + control, ButtonLook.Quiet, Theme, content,
                () => Press(control)
            ) {
                Width = Math.Ceiling(content.DesiredSize.Width) + 12, Height = LabelHeight, Padding = default, LightsUp = true,
                StandsFor = IdOf(control), IsHitTestVisible = allowed?.Contains(control) != false,
                Focusable = control == PadControl.DPad
            };
            return label;
        }
    }

    // Moves words that would touch apart, evenly around where they belong.
    private static double[] Spread(double[] tops) {
        const double step = LabelHeight + 6;
        for (var pass = 0; pass < tops.Length * 4; pass++) {
            for (var i = 1; i < tops.Length; i++) {
                var missing = step - (tops[i] - tops[i - 1]);
                if (missing <= 0) continue;
                (tops[i - 1], tops[i]) = (tops[i - 1] - missing / 2, tops[i] + missing / 2);
            }
        }

        // A long list would reach the tabs.
        var up = tops.Length > 0 ? Math.Max(0, Highest - tops[0]) : 0;
        return [.. tops.Select(t => t + up)];
    }

    // The keys that do something here, on the controller in use.
    private Panel BuildHints() {
        return IsCarrying
            ? Pages.BuildHints(
                App, new Hint(PadControl.A, Texts.Of("stage.put_here")),
                new Hint(PadControl.B, Texts.Of("common.cancel"), Cancel)
            )
            : Pages.BuildHints(App, new Hint(PadControl.A, Texts.Of("stage.change"), ChangeSelected));
    }

    private void ChangeSelected() {
        if (FocusedId == ExtrasId) App.Open(new ExtrasDialog(App));
        else if (PartOf(FocusedId) is { } part) Press(part);
    }

    // One however many there are, since nobody can know where they are on the controller.
    private ActionButton BuildExtras() {
        var name = Type.Extras.Count == 1
            ? Texts.Of("controller.one_extra_button")
            : Texts.Of("controller.extra_buttons", Type.Extras.Count);
        return new ActionButton(
            ExtrasId, ButtonLook.Quiet, Theme, Text(name, LabelSize), () => App.Open(new ExtrasDialog(App)), name
        ) { LightsUp = true, RestOpacity = Dim };
    }

    private void ShowSelected() {
        _selection?.Show(PartOf(FocusedId), App.PrefersStillness);
        ShowLabels();
        ShowHeadline();
    }

    private void ShowLabels() {
        var selected = PartOf(FocusedId);
        foreach (var (control, label) in _labels)
            label.Opacity = !label.IsHitTestVisible ? 0.15 : control == selected || IsDown(control, _reading) ? 1 : Dim;
    }

    private void ShowHeadline() {
        _headline.Children.Clear();
        if (PartOf(FocusedId) is not { } part) {
            if (App.Session.View.State == SessionState.Stopped)
                Say(
                    Texts.Of(
                        "controller.hold_for_a_second_to", ButtonNames.Of(PadControl.View, Type),
                        ButtonNames.Of(PadControl.Menu, Type)
                    )
                );
            else if (FocusedId == ExtrasId) Say(Texts.Of("controller.paddles_and_everything_else_your"));
            return;
        }

        if (Carried is { } carried) {
            Say(
                part == carried
                    ? Texts.Of("controller.put_on_a_lit_button", Job(carried, false))
                    : Texts.Of("controller.swap_with", Job(carried, false), Job(part, false))
            );
            return;
        }

        var button = PadControls.ClickOf(part);
        var ways = ControlMap.CanRun(button)
            ? RoleTexts.Ways(button, App.Library.Current, Type, App.Actions.NameOf)
            : [];
        var isStick = part is PadControl.LeftStick or PadControl.RightStick;
        var symbol = BuildSymbol(part);
        var name = Heading(Job(part, true), IsSmall ? 32 : 44);
        name.MaxWidth = 900;
        var more = Row(8);
        var nothing = App.Actions.NameOf(BuiltInActions.Nothing);
        // A stick is named by what moving it does, so its click is one of the other ways.
        foreach (var way in ways.Skip(isStick ? 0 : 1).Where(w => w.What is not null && w.What != nothing)) {
            if (more.Children.Count > 0) more.Children.Add(new Border { Width = 14 });
            more.Children.Add(Text(way.When, LabelSize, Dim));
            more.Children.Add(Text(way.What!, LabelSize));
        }

        var all = Column(2, Row(16, symbol, name), more);
        foreach (var line in all.Children) line.HorizontalAlignment = HorizontalAlignment.Center;
        _headline.Children.Add(all);

        void Say(string line) {
            var text = Text(line, 22);
            (text.HorizontalAlignment, text.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            _headline.Children.Add(text);
        }
    }

    // The bare symbol of a button that has one, and otherwise what is written on it.
    private Control BuildSymbol(PadControl part) {
        if (ButtonGlyphs.Shape(part, Type.Symbols) is { } shape)
            return new Path {
                Data = shape, Stroke = Theme.Accent, StrokeThickness = 4, Height = 34, Stretch = Stretch.Uniform,
                StrokeJoin = PenLineJoin.Round, StrokeLineCap = PenLineCap.Round
            };
        var glyph = new GlyphView(part, Type.Symbols, 32);
        TextElement.SetForeground(glyph, Theme.Accent);
        return glyph;
    }

    private Point OnPage(Point onSheet) {
        return new Point(Left + onSheet.X * Scale, PadTop + (onSheet.Y + PadView.Headroom) * Scale);
    }

    private double OnSheet(double pageX) {
        return (pageX - Left) / Scale;
    }

    private double TopOf(ControllerArt art) {
        return Math.Min(
            ButtonOutline.Of(PadControl.LeftTrigger, Type).Box.Top, art.BoxOf(PadControl.LeftBumper).Top
        );
    }

    private static Canvas NewSheet() {
        return new Canvas { Width = Size.Width, Height = Size.Height };
    }

    private static void Place(Canvas sheet, Control control, double x, double y) {
        Canvas.SetLeft(control, x);
        Canvas.SetTop(control, y);
        sheet.Children.Add(control);
    }
}
