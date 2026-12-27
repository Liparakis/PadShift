using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace PadShift.Lab.Shell;

/// <summary>
/// The background mist: layered noise folded around two banks. Drawn once and never animated, so it
/// costs nothing while the window is open.
/// </summary>
internal static class Mist
{
    private const int Width = 1200;
    private const int Height = 720;
    private const int Cells = 65536;

    /// <summary>Draws it in the background and then shows it.</summary>
    public static async void ShowOn(Border place, List<string> problems)
    {
        try
        {
            var image = await Task.Run(Create);
            place.OpacityMask = new ImageBrush(image) { Stretch = Stretch.Fill };
        }
        catch (Exception e)
        {
            // Only decoration. Nothing awaits this, so an error would otherwise end the program.
            place.IsVisible = false;
            problems.Add(Texts.Of("mist.the_background_could_not_be", e.Message));
        }
    }

    /// <summary>Takes a noticeable moment, so call it on a background thread. Only its opacity matters.</summary>
    private static WriteableBitmap Create()
    {
        var grid = new float[Cells];
        var seed = 217u;
        for (var i = 0; i < Cells; i++)
        {
            seed = unchecked(seed * 1664525 + 1013904223);
            grid[i] = seed / 4294967296f;
        }

        var pixels = new byte[Width * Height * 4];
        Parallel.For(0, Height, row =>
        {
            for (var column = 0; column < Width; column++)
            {
                var strength = (byte)(Strength(grid, column / (double)Width - 0.5, row / (double)Height - 0.5) * 121);
                pixels.AsSpan((row * Width + column) * 4, 4).Fill(strength);
            }
        });

        var bitmap = new WriteableBitmap(new PixelSize(Width, Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var target = bitmap.Lock();
        for (var row = 0; row < Height; row++) Marshal.Copy(pixels, row * Width * 4, target.Address + row * target.RowBytes, Width * 4);
        return bitmap;
    }

    private static double Strength(float[] grid, double x, double y)
    {
        var (u, v) = (x * 3.25, y * 2.35);
        var a = Layers(grid, u + 3, v + 7);
        var b = Layers(grid, u + a * 0.85, v + a * 0.7 + 11);
        var n = Layers(grid, u + b * 1.6 + a, v + a * 0.85 + b * 1.3);
        var edge = Math.Sqrt(x * x * 1.3924 + y * y * 0.6084) + a * 0.22 + b * 0.24 + x * y * 0.42 + n * 0.15;
        var light = Bank(edge, 0.49, 90) * (0.19 + Math.Abs(n) * 1.5 + b * 0.46) + 0.51 * Bank(edge, 0.475, 2150) + 0.28 * Bank(edge, 0.545, 780);
        return Math.Clamp(light * Math.Clamp((Math.Abs(x) - 0.13) * 4.3, 0, 1) * Math.Clamp((0.47 - Math.Abs(y)) * 4.7, 0, 1) * (0.79 + n * 0.62), 0, 1);
    }

    private static double Bank(double edge, double center, double sharpness) => Math.Exp(-(edge - center) * (edge - center) * sharpness);

    private static double Layers(float[] grid, double x, double y)
    {
        var (sum, weight) = (0.0, 0.53);
        for (var i = 0; i < 6; i++, weight *= 0.49)
        {
            sum += weight * Noise(grid, x, y);
            (x, y) = (x * 1.72 - y * 1.16 + 4, x * 1.16 + y * 1.72 + 8);
        }

        return sum - 0.5;
    }

    private static double Noise(float[] grid, double x, double y)
    {
        var (column, row) = ((int)Math.Floor(x), (int)Math.Floor(y));
        x -= column;
        y -= row;
        x *= x * (3 - 2 * x);
        y *= y * (3 - 2 * y);
        return double.Lerp(double.Lerp(At(0, 0), At(1, 0), x), double.Lerp(At(0, 1), At(1, 1), x), y);

        double At(int right, int down) => grid[(column + right + 256 * (row + down)) & (Cells - 1)];
    }
}
