using System.Text.Json.Serialization;

namespace PadShift.Lab.Studio;

/// <summary>What a piece of a design is. Saved by name, so a name must never change.</summary>
internal enum ElementKind {
    Text,
    Picture,
    Box,
    Circle,
    Icon,

    /// <summary>A box that is filled as far as <see cref="Element.Value" /> says.</summary>
    Bar,

    /// <summary>The controller in use, doing what the real one does.</summary>
    Controller,

    /// <summary>One of PadShift's settings, see <see cref="Element.Setting" />.</summary>
    Slider,

    /// <summary>How fast the pointer gets for every tilt of the stick.</summary>
    Curve,

    /// <summary>The other ways of pressing the selected button. Each leads to its page.</summary>
    Ways,

    /// <summary>What the buttons of the controller do on this page.</summary>
    Hints
}

/// <summary>The edge of the window that a piece stays at when the window has another shape than the page.</summary>
internal enum Edge {
    None,
    Left,
    Right,
    Top,
    Bottom,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight
}

/// <summary>In which direction a piece takes the room that a larger window has, on a page that adapts.</summary>
internal enum Growth {
    None,
    Wide,
    High,
    Both
}

internal enum Side {
    Left,
    Middle,
    Right
}

/// <summary>How a piece looks while it is selected or pressed. What is null stays as it is otherwise.</summary>
/// <param name="Color">See <see cref="Paint" />.</param>
/// <param name="Scale">In percent.</param>
/// <param name="Turn">In degrees, on top of how it is turned already.</param>
/// <param name="Right">How far it moves to the right.</param>
/// <param name="Down">How far it moves down.</param>
internal sealed record Change(
    string? Color = null,
    string? LineColor = null,
    int? Opacity = null,
    int? Scale = null,
    int? Turn = null,
    int? Right = null,
    int? Down = null
) {
    public static Change None { get; } = new();

    public bool IsValid() {
        return (Color is null || Paint.IsValid(Color)) && (LineColor is null || Paint.IsValid(LineColor)) &&
               Opacity is null or >= 0 and <= 100 && Scale is null or >= 10 and <= 400 &&
               Turn is null or >= -360 and <= 360 && Right is null or >= -2000 and <= 2000 &&
               Down is null or >= -2000 and <= 2000;
    }
}

/// <summary>One piece of a design. Only data: it names an action, and holds nothing that runs.</summary>
/// <param name="Id">Unique in its design.</param>
/// <param name="Color">Of the text, the icon, or the area. See <see cref="Paint" />.</param>
/// <param name="LineColor">Around a box or a circle, and behind what a bar fills.</param>
/// <param name="Round">The radius of the corners.</param>
/// <param name="Text">Can hold live values, see <see cref="LiveText" />.</param>
/// <param name="Font">The name of a font of this computer, or of a file beside the design. Null for the usual
/// one.</param>
/// <param name="File">The name of a picture beside the design.</param>
/// <param name="Icon">The ID of the action whose icon it shows.</param>
/// <param name="Value">What a bar shows, see <see cref="LiveValue" />.</param>
/// <param name="Follows">The stick it moves with: <c>LeftStick</c> or <c>RightStick</c>.</param>
/// <param name="Reach">How far it moves with the stick.</param>
/// <param name="Button">
///     The button of the controller that it belongs to, see <see cref="LiveValue.ButtonOf" />. It looks pressed or
///     selected together with that one, and its text can say what that one does. <see cref="LiveValue.Chosen" /> stands
///     for whichever is selected on the page.
/// </param>
/// <param name="Opens">What it opens when it is pressed and has no action, see <see cref="WindowPages" />.</param>
/// <param name="Setting">The ID of what a slider changes, see <see cref="Core.Settings.ParameterCatalog" />.</param>
/// <param name="IsUsed">Whether the buttons of a controller on a page can be selected and changed.</param>
/// <param name="While">What has to be so for the look in <paramref name="On" />, see <see cref="LiveValue.IsSo"
/// />.</param>
/// <param name="Action">The ID of what it does. Null for something that is only looked at.</param>
/// <param name="Shown">What has to be so for it to be there at all, see <see cref="LiveValue.IsSo" />.</param>
/// <param name="Group">The same for all pieces that are selected together in the editor.</param>
/// <param name="Blend">A second color that the first one turns into, or null for one color.</param>
/// <param name="BlendTurn">Where to, in degrees: 0 is to the right, and 90 is down.</param>
/// <param name="Shadow">The color of the shadow or glow around a box, a circle, a bar, or a picture.</param>
/// <param name="ShadowSize">How far the shadow fades out.</param>
/// <param name="ShadowDown">How far below the piece the shadow lies.</param>
/// <param name="Sheet">The ID of the page it is on, or null for all of them, see <see cref="Design.Sheets" />.</param>
/// <param name="Fills">Whether a box or a picture lies behind everything in the whole window.</param>
/// <param name="Fits">
///     Whether it goes where it belongs on every controller, see <see cref="Fitting" />: the text of a button beside
///     that button, and a controller with its highest button at the top of its place.
/// </param>
/// <param name="Edge">Where it stays in a window that is wider or higher than the page.</param>
/// <param name="Appears">How it comes in when its page opens.</param>
/// <param name="AppearsAfter">How long that waits, in milliseconds, so that pieces can come one after another.</param>
/// <param name="Moves">How it moves all the time.</param>
/// <param name="MovesTime">How long one round of that takes, in milliseconds.</param>
/// <param name="ReactsTo">What it reacts to, see <see cref="LiveValue.IsEvent" />.</param>
/// <param name="Reacts">What it does then.</param>
/// <param name="Sound">What can be heard then, see <see cref="DesignSounds" />.</param>
/// <param name="Grows">Whether it gets wider or higher with the window, see <see cref="Adapting" />.</param>
/// <param name="Pace">How long it takes to change its look, in milliseconds.</param>
internal sealed record Element(
    string Id,
    ElementKind Kind,
    double X,
    double Y,
    double Width,
    double Height,
    int Turn = 0,
    int Opacity = 100,
    string Color = Paint.Ink,
    string LineColor = Paint.None,
    int Line = 0,
    int Round = 0,
    string? Text = null,
    int Size = 24,
    bool IsBold = false,
    Side Align = Side.Left,
    string? Font = null,
    string? File = null,
    string? Icon = null,
    string? Value = null,
    string? Follows = null,
    int Reach = 0,
    string? Button = null,
    string? Action = null,
    string? Opens = null,
    string? Setting = null,
    bool IsUsed = false,
    string? While = null,
    Change? On = null,
    Change? Selected = null,
    Change? Pressed = null,
    int Pace = 120,
    string? Shown = null,
    string? Group = null,
    string? Blend = null,
    int BlendTurn = 90,
    string? Shadow = null,
    int ShadowSize = 24,
    int ShadowDown = 0,
    string? Sheet = null,
    bool Fills = false,
    bool Fits = false,
    Edge Edge = Edge.None,
    Arrival Appears = Arrival.None,
    int AppearsAfter = 0,
    Drift Moves = Drift.None,
    int MovesTime = 4000,
    string? ReactsTo = null,
    Reaction Reacts = Reaction.None,
    string? Sound = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] Growth Grows = Growth.None
) {
    public const int LongestText = 500;

    /// <summary>Whether something happens when it is pressed.</summary>
    public bool CanBePressed => !Fills && (Action is not null || Opens is not null || Kind == ElementKind.Slider);

    private const int LongestName = 100;
    private const double Farthest = 4000;

    /// <summary>What names a piece or a page of a design.</summary>
    public static bool IsId(string? id) {
        return id is { Length: > 0 and <= 40 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    }

    /// <summary>Whether it can be used as it was read from a file.</summary>
    public bool IsValid() {
        return IsId(Id) && (Sheet is null || IsId(Sheet)) &&
               Enum.IsDefined(Kind) && Enum.IsDefined(Align) && Enum.IsDefined(Edge) && Enum.IsDefined(Grows) &&
               IsNear(X) && IsNear(Y) && Width is >= 1 and <= Farthest && Height is >= 1 and <= Farthest &&
               Turn is >= -360 and <= 360 && Opacity is >= 0 and <= 100 && Paint.IsValid(Color) &&
               Paint.IsValid(LineColor) && Line is >= 0 and <= 100 && Round is >= 0 and <= 2000 &&
               Text is null or { Length: <= LongestText } && Size is >= 4 and <= 400 && IsName(Font) && IsName(Icon) &&
               (File is null || Design.IsFileName(File)) && (Value is null || LiveValue.IsKnown(Value)) &&
               Follows is null or "LeftStick" or "RightStick" && Reach is >= -500 and <= 500 &&
               (Button is null or LiveValue.Chosen || LiveValue.ButtonOf(Button) is not null) && IsName(Action) &&
               (Opens is null || WindowPages.IsKnown(Opens)) &&
               (Setting is null || Core.Settings.ParameterCatalog.Find(Setting) is not null) &&
               (While is null || LiveValue.IsState(While)) && (Shown is null || LiveValue.IsState(Shown)) &&
                   IsName(Group) &&
               (Blend is null || Paint.IsValid(Blend)) && BlendTurn is >= -360 and <= 360 &&
               (Shadow is null || Paint.IsValid(Shadow)) && ShadowSize is >= 0 and <= 100 &&
               ShadowDown is >= -200 and <= 200 && On?.IsValid() != false &&
               Selected?.IsValid() != false && Pressed?.IsValid() != false && Pace is >= 0 and <= 5000 &&
               Enum.IsDefined(Appears) && Enum.IsDefined(Moves) && Enum.IsDefined(Reacts) &&
               AppearsAfter is >= 0 and <= 5000 && MovesTime is >= 500 and <= 60_000 &&
               (ReactsTo is null || LiveValue.IsEvent(ReactsTo)) &&
               (Sound is null || DesignSounds.IsOwn(Sound) || (SoundFile.IsOne(Sound) && Design.IsFileName(Sound)));

        static bool IsNear(double value) => Math.Abs(value) <= Farthest;
        static bool IsName(string? name) => name is null || (
            name.Length is > 0 and <= LongestName && !name.Any(char.IsControl)
        );
    }
}
