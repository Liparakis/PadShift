using Avalonia.Platform.Storage;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>Puts pictures and sounds from this computer into the design that is open in the editor.</summary>
internal sealed class StudioPictures(StudioDialog studio) {
    private bool _isPicking;

    public void Pick() {
        Pick(
            Texts.Of("skin.choose_a_picture"), Texts.Of("skin.pictures"),
            ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.gif", "*.bmp"], DesignShelf.AddPicture, Use
        );
    }

    public void PickSound() {
        Pick(
            Texts.Of("design.choose_a_sound"), Texts.Of("design.sounds"), ["*" + SoundFile.Ending], DesignSounds.Add,
            (id, file) => {
                if (studio.Design.Elements.FirstOrDefault(e => e.Id == id) is not { } piece) return;
                studio.Window.Studio.Tried = id;
                studio.Put([piece with { Sound = file }]);
            }
        );
    }

    /// <param name="add">Puts a copy beside the design, on any thread, and returns its name there.</param>
    /// <param name="use">Called with the ID of the piece and that name.</param>
    private async void Pick(
        string title, string kind, string[] patterns, Func<Design, Stream, string> add, Action<string, string> use
    ) {
        if (_isPicking || studio.Piece is not { } piece) return;
        _isPicking = true;
        var design = studio.Design;
        try {
            if (await studio.Window.StorageProvider.OpenFilePickerAsync(
                    new FilePickerOpenOptions {
                        Title = title,
                        FileTypeFilter = [
                            new FilePickerFileType(kind) { Patterns = patterns }
                        ]
                    }
                ) is not [var file, ..]) return;
            using (file) {
                await using var stream = await file.OpenReadAsync();
                use(piece.Id, await Task.Run(() => add(design, stream)));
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
