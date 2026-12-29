namespace PadShift.Lab.Dialogs;

/// <param name="Address">Where the work is published.</param>
internal sealed record Credit(string Work, string Author, string Licence, string Address);

/// <summary>Work by others that is in PadShift. The full texts of the licences are in <see cref="FileName" />.</summary>
internal static class Credits {
    /// <summary>Lies beside the program.</summary>
    public const string FileName = "CREDITS.txt";

    /// <summary>The 3D models that the pictures of the controllers were made from.</summary>
    public static IReadOnlyList<Credit> Pictures { get; } = [
        new("PS5 Controller", "Taohid Animation", "CC BY 4.0",
            "https://sketchfab.com/3d-models/ps5-controller-b7bb9c5102a04cb0b1966c6d02bad7d6"),
        new("DualShock 4 Wireless Controller", "albertolicea00, larf", "CC BY 4.0",
            "https://sketchfab.com/3d-models/dualshock-4-wireless-controller-96d285ca2f974c2c8dab003852e2f4c7"),
        new("Xbox Wireless Controller 3D Scan Data", "Laser Design", "CC BY 4.0",
            "https://sketchfab.com/3d-models/xbox-wireless-controller-3d-scan-data-a3279a520f2d4143863c118f50b23a2d"),
        new("xbox_360_joystick_3d_scan", "ap-school", "CC BY 4.0",
            "https://sketchfab.com/3d-models/xbox-360-joystick-3d-scan-d017ff95fc8940e8bc702e9a86685354"),
        new("Nintendo Switch Pro Controller", "wdwadwadawfef4tr454feewdf", "CC BY 4.0",
            "https://sketchfab.com/3d-models/nintendo-switch-pro-controller-7b739b6bde5445e3ba4b861ed84fdfdf"),
        new("Nintendo Switch console", "eltayerkebulan", "CC BY 4.0",
            "https://sketchfab.com/3d-models/nintendo-switch-console-433f1c9eb2a14c9da8c5835e4f35714e")
    ];

    /// <summary>What listens, for those who downloaded it.</summary>
    public static IReadOnlyList<Credit> Voice { get; } = [
        new("Parakeet TDT 0.6B v3", "NVIDIA", "CC BY 4.0",
            "https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3"),
        new("ONNX Runtime", "Microsoft", "MIT",
            "https://github.com/microsoft/onnxruntime")
    ];

    /// <summary>Code by others.</summary>
    public static IReadOnlyList<Credit> Libraries { get; } = [
        new("Avalonia", "AvaloniaUI", "MIT",
            "https://github.com/AvaloniaUI/Avalonia"),
        new("SkiaSharp and HarfBuzzSharp", "Microsoft", "MIT",
            "https://github.com/mono/SkiaSharp"),
        new("SDL", "Sam Lantinga", "zlib",
            "https://www.libsdl.org"),
        new("SDL3-CS", "ppy", "MIT",
            "https://github.com/ppy/SDL3-CS"),
        new("MicroCom", "Nikita Tsukanov", "MIT",
            "https://github.com/kekekeks/MicroCom"),
        new("Interop.UIAutomationClient", "Roemer", "MIT",
            "https://www.nuget.org/packages/Interop.UIAutomationClient"),
        new("Velopack", "Velopack Ltd", "MIT",
            "https://github.com/velopack/velopack")
    ];
}
