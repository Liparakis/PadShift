using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Types a name with the controller, or with a keyboard.</summary>
/// <param name="problem">Explains why a name cannot be used, or returns null.</param>
/// <param name="back">Goes back to the step before, if there is one.</param>
/// <param name="detail">What the name is for.</param>
/// <param name="longest">How many letters it can have.</param>
/// <param name="more">Letters to choose from besides the usual ones.</param>
/// <param name="save">
///     Uses the name and returns the ID of the control to focus next, or null when it opened another dialog
///     itself.
/// </param>
internal sealed class NameDialog(
    AppWindow app,
    string title,
    string start,
    Func<string, string?> problem,
    Func<string, string?> save,
    Action? back = null,
    string? detail = null,
    int longest = ProfileLibrary.LongestName,
    string more = ""
) : Screen(app) {
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890-_. ";
    private const int Columns = 10;
    private readonly TextBlock _note = Text("", 16, Theme.Quiet);
    private readonly TextBlock _shown = Text("", 24);
    private string _name = start;
    private bool _usesKeyboard;

    public override string Title => title;

    // The suggested name is usable, so saving comes first.
    public override string FirstFocus => "save";

    private string? Problem => problem(_name.Trim());

    public override void Back() {
        if (back is null) base.Back();
        else back();
    }

    public override Control Build() {
        var keys = new UniformGrid { Columns = Columns, ColumnSpacing = 7, RowSpacing = 7 };
        foreach (var letter in Letters + more) {
            var key = Button(
                "key:" + letter, ButtonLook.Part, letter == ' ' ? "␣" : letter.ToString(), () => Add(letter),
                letter == ' ' ? Texts.Of("name.space") : letter.ToString()
            );
            key.Height = 40;
            key.CornerRadius = Theme.Round(6);
            keys.Children.Add(
                new Border { Background = Theme.Raised, CornerRadius = Theme.Round(6), Child = key }
            );
        }

        (_shown.Parent as Border)?.Child = null;
        (_note.Parent as Panel)?.Children.Remove(_note);
        AutomationProperties.SetLiveSetting(_note, AutomationLiveSetting.Polite);
        ShowName();
        return Column(
            16,
            detail is null ? Heading(Title, 34) : Column(3, Heading(Title, 26), Text(detail, 16, Theme.Quiet)),
            new Border {
                BorderBrush = Theme.Edge, BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 6), Child = _shown
            },
            keys,
            Row(
                12,
                Button(
                    "save", ButtonLook.Action, Row(8, Glyph(PadControl.Y), Text(Texts.Of("common.save"), 17)), Save,
                    Texts.Of("common.save")
                ),
                Button(
                    "erase", ButtonLook.Action, Row(8, Glyph(PadControl.X), Text(Texts.Of("name.erase"), 17)), Erase,
                    Texts.Of("name.erase")
                ),
                _note
            )
        );
    }

    public override bool Handle(AppCommand command, string focus) {
        switch (command) {
            case AppCommand.Reset:
                Erase();
                return true;
            case AppCommand.New:
            case AppCommand.Accept when _usesKeyboard:
                Save();
                return true;
            case <= AppCommand.Right:
                _usesKeyboard = false;
                return false;
            default:
                return false;
        }
    }

    public override bool Typed(string text) {
        _usesKeyboard = true;
        foreach (var letter in text.Where(c => !char.IsControl(c))) Append(letter);
        return true;
    }

    // These would otherwise press the focused button.
    public override bool KeyPressed(Key key, KeyModifiers modifiers) {
        if (key == Key.Space) Typed(" ");
        else if (key == Key.Back) Erase();
        else return false;
        return true;
    }

    // Capitals only at the start of a word, which is what most names need.
    private void Add(char letter) {
        Append(_name.Length > 0 && _name[^1] != ' ' ? char.ToLowerInvariant(letter) : letter);
    }

    private void Append(char letter) {
        if (_name.Length >= longest) return;
        _name += letter;
        ShowName();
    }

    private void Erase() {
        if (_name.Length > 0) _name = _name[..^1];
        ShowName();
    }

    private void ShowName() {
        _shown.Text = _name + "│";
        _note.Text = Problem ?? $"{_name.Length} of {longest}";
    }

    private void Save() {
        if (Problem is null && save(_name.Trim()) is { } next) App.CloseDialog(next);
    }
}
