using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Sharing;

/// <summary>Puts a front page together for someone else, and adds one that came from them.</summary>
/// <remarks>UI thread only. Adding changes nothing that the user already has.</remarks>
/// <param name="drawn">What the user drew.</param>
internal sealed class LookSharer(LayoutShelf pages, SkinShelf skins, UserActions actions, DesignShelf drawn) {
    // The file has to stay below its limit with the skin.
    private const long MostPictures = 10 * 1024 * 1024;

    /// <summary>The page in use, with what is on it.</summary>
    /// <param name="staying">What its buttons do that is not taken along, since it runs or opens something on this
    /// computer.</param>
    /// <exception cref="IOException">The picture could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The picture could not be read.</exception>
    public SharedLook Collect(SkinDefinition skin, out IReadOnlyList<string> staying) {
        var page = pages.Current;
        var places = pages.ChangesOf(page);
        var shown = pages.Buttons.Where(b => places.TryGetValue(b.Id, out var place) && !place.IsHidden).ToList();
        var designs = drawn.All.Where(d => d.IsPage
            ? page.IsBlank && d.Id == DesignShelf.PageId(page)
            : places.TryGetValue(d.Id, out var place) && !place.IsHidden
        ).ToList();
        if (designs.Count > SharedDesign.Most) throw new IOException(
            Texts.Of("look.too_many_blocks", SharedDesign.Most)
        );
        var sent = designs.Select(SharedDesign.Collect).ToList();
        if (sent.Sum(d => d.Files.Values.Sum(f => (long) f.Length)) > MostPictures)
            throw new IOException(Texts.Of("look.its_pictures_are_too_large"));
        var own = shown.Select(b => b.Action).Concat(sent.SelectMany(d => d.Actions)).Select(actions.Find)
                       .OfType<CustomAction>().Distinct().ToList();
        var going = own.Where(a => SharedLookFormat.CanTravel(a, actions.Find)).ToList();
        staying = [
            .. own.Except(going).Concat(
                    designs.SelectMany(d =>
                        new SharedDesign(d, new Dictionary<string, byte[]>()).Scripts).Select(actions.Find)
                           .OfType<CustomAction>()
                ).Select(a => a.Name)
                .Concat(designs.SelectMany(DesignShelf.UsedFiles).Where(DesignFonts.IsFile)).Distinct()
        ];
        var steps = going.Where(a => a.Kind == ActionKind.Sequence)
                         .SelectMany(a => ActionSequence.Parse(a.Target)!.Steps)
                         .Select(s => actions.Find(s.Action)).OfType<CustomAction>();

        // The action may not be there on the other side, so its button brings the name.
        var buttons = shown.Select(b => b.Name is null && actions.Find(b.Action) is { } action
            ? b with { Name = UserActions.Shorten(action.Name) }
            : b
        );
        var name = UserActions.Shorten(page.Name());
        return new SharedLook(
            name, pages.OriginOf(page),
            places.Where(p =>
                (!p.Key.StartsWith(OwnButton.Prefix, StringComparison.Ordinal) || shown.Any(b => b.Id == p.Key)) &&
                (!p.Key.StartsWith(Design.Prefix, StringComparison.Ordinal) || designs.Any(d => d.Id == p.Key))
            ).ToDictionary(), skin with { Name = skin.IsOwn ? skin.Name : name }, [.. buttons],
            [.. going.Concat(steps).Distinct().Select(a => a with { Name = UserActions.Shorten(a.Name) })],
            skin is { Backdrop: Backdrop.Picture, Picture: { } path } ? File.ReadAllBytes(path) : null
        ) { Designs = sent, Author = pages.Author, Edition = pages.NextEditionOf(page) };
    }

    /// <summary>Adds a page with its skin, buttons, and designs. All of it or nothing.</summary>
    /// <param name="withActions">Whether the user agreed to what its buttons do outside PadShift.</param>
    /// <exception cref="IOException">There is no room, or it could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public (Layout Page, SkinDefinition Skin) Add(SharedLook look, bool withActions) {
        if (!pages.HasRoom) throw new IOException(Texts.Of("page_menu.there_is_no_room"));
        if (!skins.HasRoom) throw new IOException(Texts.Of("skin.there_is_no_room"));
        if (pages.Buttons.Count + look.Buttons.Count > OwnButton.Most)
            throw new IOException(Texts.Of("look.too_many_buttons", OwnButton.Most));

        if (drawn.All.Count + look.Designs.Count > Design.Most)
            throw new IOException(Texts.Of("design.there_is_no_room", Design.Most));

        var (now, added) = withActions ? Match(look.Actions) : ([], []);
        if (!actions.AddAll(added)) throw new IOException(Texts.Of("look.its_actions_were_not_saved"));
        SkinDefinition skin;
        try {
            skin = skins.Add(
                look.Skin with { Name = Free(look.Skin.Name, skins.All.Select(s => s.Name)) }, look.Picture
            );
        } catch {
            foreach (var action in added) actions.Remove(action.Id);
            throw;
        }

        // The page comes last, since only its ID says which design belongs to it.
        var kept = new List<Design>();
        Layout? page = null;
        try {
            foreach (var shared in look.Designs.Where(d => !d.Design.IsPage)) Keep(shared, shared.Design.Id);
            page = pages.Add(Free(look.Name, pages.Layouts.Select(l => l.Name())), look.Origin, look.Places, skin.Id);
            foreach (var shared in look.Designs.Where(d => d.Design.IsPage)) Keep(shared, DesignShelf.PageId(page));
        } catch {
            if (page is not null) pages.Remove(page);
            foreach (var design in kept) drawn.Remove(design);
            skins.Remove(skin);
            foreach (var action in added) actions.Remove(action.Id);
            throw;
        }

        foreach (var button in look.Buttons) pages.Keep(button with { Action = NewIdOf(button.Action) });
        return (page, skin);

        string NewIdOf(string id) {
            return now.TryGetValue(id, out var action) ? action.Id : id;
        }

        void Keep(SharedDesign shared, string id) {
            var design = shared.Design with { Id = id, Folder = drawn.FolderOf(id) };
            kept.Add(design);
            shared.Unpack(design.Folder);
            drawn.Keep(
                design with {
                    Elements = [.. design.Elements.Select(e => e.Action is { } a ? e with { Action = NewIdOf(a) } : e)]
                }
            );
        }
    }

    // What the user already has is used again, so adding a page twice does not fill the list of actions.
    private (Dictionary<string, CustomAction> Now, List<CustomAction> Added) Match(
        IReadOnlyList<CustomAction> incoming
    ) {
        var (now, added) = (new Dictionary<string, CustomAction>(), new List<CustomAction>());
        foreach (var action in incoming.OrderBy(a => a.Kind == ActionKind.Sequence)) {
            var ready = action.Kind == ActionKind.Sequence
                ? action with { Target = SharedLookFormat.Renamed(action.Target, now) }
                : action;
            if (actions.All.FirstOrDefault(a => a with { Id = "" } == ready with { Id = "" }) is { } same)
                now[action.Id] = same;
            else {
                now[action.Id] = ready;
                added.Add(ready);
            }
        }

        return (now, added);
    }

    private static string Free(string name, IEnumerable<string> taken) {
        var all = taken.ToHashSet();
        var free = name;
        for (var i = 2; all.Contains(free); i++) {
            var end = $" {i}";
            free = name[..Math.Min(name.Length, UserActions.LongestName - end.Length)].TrimEnd() + end;
        }

        return free;
    }
}
