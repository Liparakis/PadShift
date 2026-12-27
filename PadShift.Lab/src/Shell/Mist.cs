using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace PadShift.Lab.Shell;

/// <summary>
///     The background mist: layered noise folded around two banks. Never animated. It lies behind everything that is drawn
///     again, so it is a ready picture: as a mask over a color it cost more than all the rest together.
/// </summary>
/// <remarks>UI thread only.</remarks>
internal sealed class Mist : Image {
    // Soft enough to be stretched to the window.
    private const int Columns = 600, Rows = 360;
    private const int Cells = 65536;
    private static Task<byte[]>? _strengths;
    private readonly List<string> _problems;
    private Color? _ink;

    public Mist(List<string> problems) {
        (_problems, Stretch, IsHitTestVisible, Opacity) = (problems, Stretch.Fill, false, 0.55);
    }

    /// <summary>Works it out in the background and then shows it.</summary>
    public async void Use(Color ink) {
        if (ink == _ink) return;
        _ink = ink;
        try {
            var strengths = await (_strengths ??= Task.Run(Create));
            if (ink == _ink) Source = Tinted(strengths, ink);
        } catch (Exception e) {
            // Only decoration. Nothing awaits this, so an error would otherwise end the program.
            IsVisible = false;
            _problems.Add(Texts.Of("mist.the_background_could_not_be", e.Message));
        }
    }

    /// <summary>Takes a noticeable moment, so call it on a background thread.</summary>
    private static byte[] Create() {
        var grid = new float[Cells];
        var seed = 217u;
        for (var i = 0; i < Cells; i++) {
            seed = unchecked(seed * 1664525 + 1013904223);
            grid[i] = seed / 4294967296f;
        }

        var strengths = new byte[Columns * Rows];
        Parallel.For(
            0, Rows, row => {
                for (var column = 0; column < Columns; column++) {
                    strengths[row * Columns + column] = (byte) (Strength(
                        grid, column / (double) Columns - 0.5, row / (double) Rows - 0.5
                    ) * 121);
                }
            }
        );
        return strengths;
    }

    private static WriteableBitmap Tinted(byte[] strengths, Color ink) {
        var bitmap = new WriteableBitmap(
            new PixelSize(Columns, Rows), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul
        );
        using var target = bitmap.Lock();
        var line = new byte[Columns * 4];
        for (var row = 0; row < Rows; row++) {
            for (var column = 0; column < Columns; column++) {
                var alpha = strengths[row * Columns + column];
                (line[column * 4], line[column * 4 + 1], line[column * 4 + 2], line[column * 4 + 3]) = (
                    (byte) (ink.B * alpha / 255), (byte) (ink.G * alpha / 255), (byte) (ink.R * alpha / 255), alpha);
            }

            Marshal.Copy(line, 0, target.Address + row * target.RowBytes, line.Length);
        }

        return bitmap;
    }

    private static double Strength(float[] grid, double x, double y) {
        var (u, v) = (x * 3.25, y * 2.35);
        var a = Layers(grid, u + 3, v + 7);
        var b = Layers(grid, u + a * 0.85, v + a * 0.7 + 11);
        var n = Layers(grid, u + b * 1.6 + a, v + a * 0.85 + b * 1.3);
        var edge = Math.Sqrt(x * x * 1.3924 + y * y * 0.6084) + a * 0.22 + b * 0.24 + x * y * 0.42 + n * 0.15;
        var light = Bank(edge, 0.49, 90) * (0.19 + Math.Abs(n) * 1.5 + b * 0.46) + 0.51 * Bank(edge, 0.475, 2150) +
                    0.28 * Bank(edge, 0.545, 780);
        return Math.Clamp(
            light * Math.Clamp((Math.Abs(x) - 0.13) * 4.3, 0, 1) * Math.Clamp((0.47 - Math.Abs(y)) * 4.7, 0, 1) *
            (0.79 + n * 0.62), 0, 1
        );
    }

    private static double Bank(double edge, double center, double sharpness) {
        return Math.Exp(-(edge - center) * (edge - center) * sharpness);
    }

    private static double Layers(float[] grid, double x, double y) {
        var (sum, weight) = (0.0, 0.53);
        for (var i = 0; i < 6; i++, weight *= 0.49) {
            sum += weight * Noise(grid, x, y);
            (x, y) = (x * 1.72 - y * 1.16 + 4, x * 1.16 + y * 1.72 + 8);
        }

        return sum - 0.5;
    }

    private static double Noise(float[] grid, double x, double y) {
        var (column, row) = ((int) Math.Floor(x), (int) Math.Floor(y));
        x -= column;
        y -= row;
        x *= x * (3 - 2 * x);
        y *= y * (3 - 2 * y);
        return double.Lerp(double.Lerp(At(0, 0), At(1, 0), x), double.Lerp(At(0, 1), At(1, 1), x), y);

        double At(int right, int down) {
            return grid[(column + right + 256 * (row + down)) & (Cells - 1)];
        }
    }
}
