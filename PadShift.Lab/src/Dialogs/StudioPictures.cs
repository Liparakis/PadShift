using Avalonia.Platform.Storage;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>Puts pictures from this computer into the design that is open in the editor.</summary>
internal sealed class StudioPictures(StudioDialog studio) {
    private bool _isPicking;

    public async void Pick() {
        if (_isPicking || studio.Piece is not { } piece) return;
        _isPicking = true;
        var design = studio.Design;
        try {
            if (await studio.Window.StorageProvider.OpenFilePickerAsync(
                    new FilePickerOpenOptions {
                        Title = Texts.Of("skin.choose_a_picture"),
                        FileTypeFilter = [
                            new FilePickerFileType(Texts.Of("skin.pictures"))
                                { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.gif", "*.bmp"] }
                        ]
                    }
                ) is not [var file, ..]) return;
            using (file) {
                await using var stream = await file.OpenReadAsync();
                Use(piece.Id, await Task.Run(() => DesignShelf.AddPicture(design, stream)));
            }
        } catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException) {
            studio.Window.Toast(e.Message);
        } finally {
            _isPicking = false;
        }
    }

    /// <summary>Shows a picture that lies beside the design, as high as its own shape wants.</summary>
    public void Use(string id, string file) {
        if (studio.Design.Elements.FirstOrDefault(e => e.Id == id) is not { } piece) return;
        var shape = studio.Design.PathOf(file) is { } path && studio.Window.Studio.Pictures.Of(path, 64) is { } small
            ? small.PixelSize.Height / (double) small.PixelSize.Width
            : piece.Height / piece.Width;
        studio.Put([piece with { File = file, Height = Math.Clamp(Math.Round(piece.Width * shape), 1, 4000) }]);
    }
}
