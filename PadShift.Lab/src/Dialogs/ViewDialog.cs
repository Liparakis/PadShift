using Avalonia.Controls;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>How large everything is. Each change is seen at once, since this window has that size too.</summary>
internal sealed class ViewDialog(AppWindow app) : RowScreen(app) {
    private const int Step = 5;

    private static readonly Func<string>[] Names = [
        () => Texts.Of("size.compact"), () => Texts.Of("size.comfortable"), () => Texts.Of("size.couch")
    ];

    private ViewSize View => App.Room.View;

    public override string Title => Texts.Of("size.title");
    public override string FirstFocus => "size:preset";

    /// <summary>The preset with these values, or how large the interface is.</summary>
    public static string NameOf(ViewSize view) {
        return UsedBy(view) is >= 0 and var at ? Names[at]() : $"{view.Interface} %";
    }

    private static int UsedBy(ViewSize view) {
        return ViewSize.Presets.ToList().IndexOf(view);
    }

    public override void Back() {
        Pages.OpenSettings(App, SettingsList.SizeId);
    }

    public override Control Build() {
        var screen = Column(16, Heading(Title, 32), BuildRows());
        if (View != ViewSize.Default)
            screen.Children.Add(
                Row(0, Button("size:reset", ButtonLook.Action, Texts.Of("size.reset"), () => Use(ViewSize.Default)))
            );
        return screen;
    }

    protected override List<Line> Rows() {
        return [
            Pick(
                "size:preset", Texts.Of("size.start_from"), [.. Names.Select(n => n())], UsedBy(View),
                i => Use(ViewSize.Presets[i])
            ),
            Slide(
                Range("size:interface", ViewSize.Smallest, ViewSize.Largest, Step, 100, "%"),
                Texts.Of("size.everything"),
                View.Interface, v => Use(View with { Interface = v })
            ),
            Slide(
                Range("size:text", ViewSize.SmallestText, ViewSize.LargestText, Step, 100, "%"), Texts.Of("size.text"),
                View.Text, v => Use(View with { Text = v })
            ),
            Pick(
                "size:density", Texts.Of("size.spacing"),
                [Texts.Of("size.tight"), Texts.Of("settings.normal"), Texts.Of("size.wide")], (int) View.Density,
                i => Use(View with { Density = (Density) i })
            )
        ];
    }

    private void Use(ViewSize view) {
        App.Room.Use(view);
    }
}
