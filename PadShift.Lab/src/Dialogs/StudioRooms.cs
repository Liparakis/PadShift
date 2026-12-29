using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;
using Design = PadShift.Lab.Studio.Design;

namespace PadShift.Lab.Dialogs;

/// <summary>Shows a page in the editor as it looks in other windows and at other sizes. Nothing is changed by
/// it.</summary>
internal sealed class StudioRooms(AppWindow app) {
    // Windows without their title bar, in the units of Windows.
    private static readonly (string Name, Size Window, ViewSize View)[] All = [
        ("16:9", new Size(1280, 720), ViewSize.Default), ("16:10", new Size(1280, 800), ViewSize.Default),
        ("21:9", new Size(1720, 720), ViewSize.Default), ("3:4", new Size(810, 1080), ViewSize.Default),
        ("150 %", new Size(1280, 720), ViewSize.Default with { Interface = 150 }),
        ("200 %", new Size(1280, 720), ViewSize.Default with { Interface = 200 }),
        ("Aa 150 %", new Size(1280, 720), ViewSize.Default with { Text = 150 })
    ];

    private int _at = -1;

    /// <summary>Whether another window is shown instead of what is drawn.</summary>
    public bool IsOpen => _at >= 0;

    /// <summary>What is shown, for the button that goes on to the next one.</summary>
    public string Name => IsOpen ? Texts.Of("design.seen_in", All[_at].Name) : Texts.Of("design.see_in_other_windows");

    public void Next() {
        _at = _at + 1 < All.Length ? _at + 1 : -1;
        app.Draw("rooms");
    }

    /// <summary>Goes back to what is drawn. Returns whether something else was shown.</summary>
    public bool Close() {
        if (!IsOpen) return false;
        _at = -1;
        app.Draw("rooms");
        return true;
    }

    /// <summary>The page in the chosen window, as large as there is room for it.</summary>
    public Control Build(Design design, Size room) {
        var (_, window, view) = All[_at];
        // One that does not adapt is enlarged as a whole, so it looks the same everywhere.
        var inside = design.Adapts ? window / view.ScaleIn(window) : design.Size;
        var picture = new DesignView(app, design, null, room: inside, view: view) { IsHitTestVisible = false };
        var part = Math.Min(room.Width / window.Width, room.Height / window.Height);
        return new Border {
            Width = window.Width * part, Height = window.Height * part, BorderBrush = app.Skin.Line,
            BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Viewbox { Child = picture, Stretch = Stretch.Uniform }
        };
    }
}
