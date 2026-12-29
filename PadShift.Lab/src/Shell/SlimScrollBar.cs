using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace PadShift.Lab.Shell;

/// <summary>A slim, rounded bar without arrows, in place of the one that comes with Avalonia.</summary>
/// <remarks>The grey is halfway between black and white, so it can be seen on every look.</remarks>
internal static class SlimScrollBar {
    // Wide enough to grab. What is seen of it is slimmer.
    private const double Reach = 14;
    private const double Shortest = 32;

    /// <summary>Uses it for every list in the application.</summary>
    public static void Use(Application application) {
        application.Resources[typeof(ScrollBar)] = new ControlTheme(typeof(ScrollBar)) {
            Setters = { new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<ScrollBar>(Build)) }
        };
        // It gets a place of its own beside the content, instead of lying over it.
        application.Styles.Add(
            new Avalonia.Styling.Style(x => x.OfType<ScrollViewer>()) {
                Setters = { new Setter(ScrollViewer.AllowAutoHideProperty, false) }
            }
        );
    }

    private static Track Build(ScrollBar bar, INameScope names) {
        var isUpright = bar.Orientation == Orientation.Vertical;
        var thumb = new Thumb { Theme = BuildThumb(isUpright) };
        var track = new Track {
            Orientation = bar.Orientation, IsDirectionReversed = isUpright, Thumb = thumb,
            // A click beside the bar moves by one page.
            DecreaseButton = Page("PART_PageUpButton"), IncreaseButton = Page("PART_PageDownButton"),
            [!Track.MinimumProperty] = bar[!RangeBase.MinimumProperty],
            [!Track.MaximumProperty] = bar[!RangeBase.MaximumProperty],
            [!!Track.ValueProperty] = bar[!!RangeBase.ValueProperty],
            [!Track.ViewportSizeProperty] = bar[!ScrollBar.ViewportSizeProperty]
        };
        if (isUpright) (track.Width, thumb.MinHeight) = (Reach, Shortest);
        else (track.Height, thumb.MinWidth) = (Reach, Shortest);
        return track;

        RepeatButton Page(string name) {
            return new RepeatButton {
                Name = name, Focusable = false, HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Template = new FuncControlTemplate<RepeatButton>(
                    (_, _) => new Border { Background = Brushes.Transparent }
                )
            }.RegisterInNameScope(names);
        }
    }

    private static ControlTheme BuildThumb(bool isUpright) {
        var thickness = isUpright ? Layoutable.WidthProperty : Layoutable.HeightProperty;
        var theme = new ControlTheme(typeof(Thumb)) {
            Setters = {
                new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<Thumb>((_, _) => new Panel {
                        // Also what is not seen of it can be grabbed.
                        Background = Brushes.Transparent,
                        Children = {
                            new Border {
                                Background = new ImmutableSolidColorBrush(Colors.Gray), CornerRadius = new CornerRadius(3),
                                HorizontalAlignment = isUpright
                                    ? HorizontalAlignment.Center
                                    : HorizontalAlignment.Stretch,
                                VerticalAlignment = isUpright ? VerticalAlignment.Stretch : VerticalAlignment.Center
                            }
                        }
                    }
                ))
            }
        };
        theme.Add(new Avalonia.Styling.Style(x => x.Nesting().Template().OfType<Border>()) {
                Setters = { new Setter(thickness, 4d), new Setter(Visual.OpacityProperty, 0.6) }
            }
        );
        foreach (var state in new[] { ":pointerover", ":pressed" })
            theme.Add(new Avalonia.Styling.Style(x => x.Nesting().Class(state).Template().OfType<Border>()) {
                    Setters = { new Setter(thickness, 6d), new Setter(Visual.OpacityProperty, 1d) }
                }
            );
        return theme;
    }
}
