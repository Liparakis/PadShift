using Microsoft.Win32;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Platform.Windows.Tests.Desktop;

// In a key of its own, so nothing on this computer opens differently.
public sealed class FileTypeTests : IDisposable {
    private const string Program = @"C:\Users\Some One\PadShift.Lab.exe";
    private readonly RegistryKey _classes;
    private readonly string _name = @"Software\PadShift.Test." + Guid.NewGuid().ToString("N");

    public FileTypeTests() {
        _classes = Registry.CurrentUser.CreateSubKey(_name);
    }

    public void Dispose() {
        _classes.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_name);
    }

    private string? Read(string key) {
        using var opened = _classes.OpenSubKey(key);
        return opened?.GetValue(null) as string;
    }

    [Fact]
    public void AFileOpensWithThisProgram() {
        FileType.Register(_classes, Program);
        FileType.Register(_classes, Program);
        Assert.Equal($"\"{Program}\" --open \"%1\"", Read(Read(".padshift") + @"\shell\open\command"));

        FileType.Remove(_classes);
        FileType.Remove(_classes);
        Assert.Null(Read(".padshift"));
        Assert.DoesNotContain("PadShift.FrontPage", _classes.GetSubKeyNames());
    }

    [Fact]
    public void WhatAnotherProgramTookIsLeftAlone() {
        FileType.Register(_classes, Program);
        using (var extension = _classes.CreateSubKey(".padshift")) extension.SetValue(null, "Other.File");
        FileType.Remove(_classes);
        Assert.Equal("Other.File", Read(".padshift"));
    }
}
