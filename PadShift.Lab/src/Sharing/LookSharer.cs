using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Sharing;

/// <summary>Puts a front page together for someone else, and adds one that came from them.</summary>
/// <remarks>UI thread only. Adding changes nothing that the user already has.</remarks>
internal sealed class LookSharer(LayoutShelf pages, SkinShelf skins, UserActions actions) {
    /// <summary>The page in use, with what is on it.</summary>
    /// <param name="staying">What its buttons do that is not taken along, since it runs or opens something on this computer.</param>
    /// <exception cref="IOException">The picture could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The picture could not be read.</exception>
    public SharedLook Collect(SkinDefinition skin, out IReadOnlyList<string> staying) {
        var page = pages.Current;
        var places = pages.ChangesOf(page);
        var shown = pages.Buttons.Where(b => places.TryGetValue(b.Id, out var place) && !place.IsHidden).ToList();
        var own = shown.Select(b => actions.Find(b.Action)).OfType<CustomAction>().Distinct().ToList();
        var going = own.Where(a => SharedLookFormat.CanTravel(a, actions.Find)).ToList();
        staying = [.. own.Except(going).Select(a => a.Name)];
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
                !p.Key.StartsWith(OwnButton.Prefix, StringComparison.Ordinal) || shown.Any(b => b.Id == p.Key)
            ).ToDictionary(), skin with { Name = skin.IsOwn ? skin.Name : name }, [.. buttons],
            [.. going.Concat(steps).Distinct().Select(a => a with { Name = UserActions.Shorten(a.Name) })],
            skin is { Backdrop: Backdrop.Picture, Picture: { } path } ? File.ReadAllBytes(path) : null
        );
    }

    /// <summary>Adds a page with its skin and buttons. All of it or nothing.</summary>
    /// <param name="withActions">Whether the user agreed to what its buttons do outside PadShift.</param>
    /// <exception cref="IOException">There is no room, or it could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public (Layout Page, SkinDefinition Skin) Add(SharedLook look, bool withActions) {
        if (!pages.HasRoom) throw new IOException(Texts.Of("page_menu.there_is_no_room"));
        if (!skins.HasRoom) throw new IOException(Texts.Of("skin.there_is_no_room"));
        if (pages.Buttons.Count + look.Buttons.Count > OwnButton.Most)
            throw new IOException(Texts.Of("look.too_many_buttons", OwnButton.Most));

        var (now, added) = withActions ? Match(look.Actions) : ([], []);
        if (!actions.AddAll(added)) throw new IOException(Texts.Of("look.its_actions_were_not_saved"));
        SkinDefinition skin;
        try {
            skin = skins.Add(look.Skin with { Name = Free(look.Skin.Name, skins.All.Select(s => s.Name)) }, look.Picture);
        } catch {
            foreach (var action in added) actions.Remove(action.Id);
            throw;
        }

        foreach (var button in look.Buttons)
            pages.Keep(now.TryGetValue(button.Action, out var action) ? button with { Action = action.Id } : button);
        return (pages.Add(Free(look.Name, pages.Layouts.Select(l => l.Name())), look.Origin, look.Places), skin);
    }

    // What the user already has is used again, so adding a page twice does not fill the list of actions.
    private (Dictionary<string, CustomAction> Now, List<CustomAction> Added) Match(IReadOnlyList<CustomAction> incoming) {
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
