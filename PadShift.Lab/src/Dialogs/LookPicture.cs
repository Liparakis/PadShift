using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Sharing;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>A small picture of a front page in its own skin, without using it.</summary>
internal static class LookPicture {
    private const double Smaller = 620, Larger = 1000;

    public static Control Draw(AppWindow app, SharedLook look, double width) {
        var theme = Theme.Of(look.Skin);
        var layout = Layout.Origin(look.Origin)!;
        theme = theme with { Style = layout.Style };
        var sheet = new Canvas { Width = DeskLayout.Sheet.Width, Height = DeskLayout.Sheet.Height };
        TextElement.SetForeground(sheet, theme.Ink);
        if (look.Picture is { } picture) {
            using var stream = new MemoryStream(picture);
            sheet.Children.Add(
                new Image {
                    // As large as it is shown here, and no larger.
                    Source = Bitmap.DecodeToWidth(stream, (int) width), Stretch = Stretch.UniformToFill,
                    Width = sheet.Width, Height = sheet.Height
                }
            );
            sheet.Children.Add(new Border { Width = sheet.Width, Height = sheet.Height, Background = theme.Veil });
        }

        var places = new DeskLayout(look.Places);
        var blocks = look.Designs.Select(d => d.Design).Where(d => !d.IsPage).ToList();
        var pieces = layout.Build(
            [.. Block.All, .. look.Buttons.Select(OwnButtonWidget.BlockOf), .. blocks.Select(DesignWidget.BlockOf)],
            b => b.Create(app)
        )
                           .Where(p => !places.Of(p).IsHidden).ToList();
        var hasRow = pieces.Any(p => p.Block.HasFrame);
        foreach (var piece in pieces.OrderBy(p => p.Block.Kind == BlockKind.Widget)) {
            var place = places.Of(piece);
            Control view = piece.Block switch {
                { IsPaper: true } => look.Designs.FirstOrDefault(d => d.Design.IsPage) is { } drawn
                    ? new DesignView(app, drawn.Design.At(null), null, theme)
                    : new Panel(),
                { IsFixed: true } => BuildController(app, theme, hasRow ? Smaller : Larger, piece.Size),
                { Kind: BlockKind.Home } => BuildController(app, theme, piece.Size.Width * 0.6, piece.Size),
                { Kind: BlockKind.Menu } => new Panel(),
                { HasFrame: true } => BuildWidget(piece, theme),
                { Id: var id } when blocks.Find(d =>
                    d.Id == id) is { } design => new DesignView(app, design, null, theme),
                _ => OwnButtonWidget.Draw(app, look.Buttons.First(b => b.Id == piece.Id), "", () => { }, theme)
            };
            Pages.Place(
                sheet, new Viewbox {
                    Width = piece.Size.Width * place.Scale, Height = piece.Size.Height * place.Scale, Child = view
                }, place.X, place.Y
            );
        }

        return new Border {
            Width = width, Height = width * sheet.Height / sheet.Width, Background = theme.Paper, ClipToBounds = true,
            CornerRadius = new CornerRadius(14), BorderBrush = app.Skin.Line, BorderThickness = new Thickness(1),
            IsHitTestVisible = false, IsEnabled = false, Child = new Viewbox { Child = sheet }
        };
    }

    private static Panel BuildController(AppWindow app, Theme theme, double width, Size room) {
        return new Panel {
            Width = room.Width, Height = room.Height, Children = {
                new PadView(app.Library.Shown, theme, width) {
                    IsAwake = true, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top
                }
            }
        };
    }

    private static Border BuildWidget(Piece piece, Theme theme) {
        return new Border {
            Width = piece.Size.Width, Height = piece.Size.Height, Background = theme.Panel, BorderBrush = theme.Line,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(theme.Style.Card),
            Child = new TextBlock {
                Text = piece.Screen.Title, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }
}
