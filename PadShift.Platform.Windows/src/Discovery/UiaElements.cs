using System.Globalization;
using Interop.UIAutomationClient;
using PadShift.Core.Geometry;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>One element of an app's interface, copied out so it can be used without asking the app again.</summary>
internal sealed class UiaNode {
    public required string Id { get; init; }
    public required int Type { get; init; }
    public required string Name { get; init; }
    public required PixelRect Bounds { get; set; }
    public required bool IsOffscreen { get; init; }
    public required bool IsTarget { get; init; }

    /// <summary>True for a dialog that blocks what lies behind it.</summary>
    public required bool IsModal { get; init; }

    public required IUIAutomationElement Element { get; init; }

    /// <summary>True for elements whose contents are never read, such as a button.</summary>
    public required bool IsLeaf { get; init; }

    public List<UiaNode> Children { get; set; } = [];

    /// <summary>True for a long list of which only the visible part was read.</summary>
    public bool HasMoreChildren { get; set; }

    public bool ContainsTarget => Children.Exists(c => c.IsTarget || c.ContainsTarget);

    /// <summary>
    ///     True when a large area has no content and no page fills the window. Browsers build a page's
    ///     contents only after someone first asks, and do not always announce when they are ready.
    /// </summary>
    public bool AwaitsPage(PixelRect visible, long minimumArea) {
        var blank = false;
        return !HasPage(this) && blank;

        // An empty placeholder often stays behind the finished page, so finding a page settles it.
        bool HasPage(UiaNode node) {
            if (node.IsOffscreen || node.IsLeaf || node.Bounds.Intersect(visible).Area < minimumArea) return false;
            if (node.Children.Count == 0) blank |= UiaElements.CanHoldPage(node.Type);
            else if (node.Type == UiaElements.Document) return true;
            return node.Children.Exists(HasPage);
        }
    }

    /// <summary>Follows a window that moved without changing size.</summary>
    public void Shift(int dx, int dy) {
        if (!Bounds.IsEmpty) Bounds = Bounds.Offset(dx, dy);
        foreach (var child in Children) child.Shift(dx, dy);
    }

    public UiaNode? ParentOf(UiaNode node) {
        return Children.Contains(node)
            ? this
            : Children.Select(c => c.ParentOf(node)).FirstOrDefault(p => p is not null);
    }

    public UiaNode? Find(string id) {
        if (Id == id) return this;
        foreach (var child in Children) {
            if (child.Find(id) is { } found) return found;
        }

        return null;
    }
}

/// <summary>Property and type numbers from UIAutomationClient.h, and the rules for what is a target.</summary>
internal static class UiaElements {
    public const int RuntimeId = 30000;
    public const int LayoutInvalidatedEvent = 20008;
    public const int VerticalScrollPercent = 30055;
    public const int Group = 50026;
    public const int Document = 50030;
    public const int ListItem = 50007;
    private const int TreeItem = 50024;
    private const int DataItem = 50029;
    private const int Bounds = 30001;
    private const int ControlType = 30003;
    private const int Name = 30005;
    private const int IsFocusable = 30009;
    private const int IsEnabled = 30010;
    private const int IsOffscreen = 30022;
    private const int IsInvokable = 30031;
    private const int WindowIsModal = 30077;

    private const int Button = 50000,
        CheckBox = 50002,
        Edit = 50004,
        Hyperlink = 50005,
        Image = 50006,
        List = 50008,
        Menu = 50009,
        MenuItem = 50011,
        RadioButton = 50013,
        ScrollBar = 50014,
        Slider = 50015,
        TabItem = 50019,
        Text = 50020,
        ToolBar = 50021,
        Tree = 50023,
        Thumb = 50027,
        DataGrid = 50028,
        Window = 50032,
        Pane = 50033,
        Table = 50036,
        TitleBar = 50037,
        Separator = 50038;

    private static readonly HashSet<int> Leaves =
        [Button, CheckBox, Edit, Hyperlink, Image, RadioButton, ScrollBar, Slider, Text, Thumb, Separator];

    private static readonly HashSet<int> Containers = [
        List, Menu, ScrollBar, ToolBar, Tree, DataGrid, Document, Window, Pane, Table, TitleBar, Text, Thumb, Separator
    ];

    private static readonly HashSet<int> AlwaysTargets = [Button, MenuItem, TabItem];

    private static readonly Dictionary<int, string> TypeNames = new() {
        [Button] = "Button", [CheckBox] = "CheckBox", [Edit] = "Edit", [Hyperlink] = "Link", [Image] = "Image",
        [MenuItem] = "MenuItem", [RadioButton] = "RadioButton", [Slider] = "Slider", [TabItem] = "Tab",
        [Group] = "Group",
        [50003] = "ComboBox", [ListItem] = "ListItem", [TreeItem] = "TreeItem", [DataItem] = "DataItem",
        [50031] = "SplitButton"
    };

    public static IUIAutomationCacheRequest CreateRequest(IUIAutomation automation) {
        var request = automation.CreateCacheRequest();
        foreach (var property in new[] {
                     RuntimeId, Bounds, ControlType, Name, IsFocusable, IsEnabled, IsOffscreen, IsInvokable,
                     WindowIsModal
                 }) {
            request.AddProperty(property);
        }

        return request;
    }

    public static UiaNode Copy(IUIAutomationElement element) {
        var type = element.CachedControlType;
        var box = element.CachedBoundingRectangle;
        var interactive = AlwaysTargets.Contains(type) ||
                          (bool) element.GetCachedPropertyValue(IsInvokable) ||
                          // Browsers make scrollable areas focusable. Those are groups and not something to click.
                          (type != Group && (bool) element.GetCachedPropertyValue(IsFocusable));
        return new UiaNode {
            Id = IdOf(element),
            Type = type,
            Name = element.CachedName ?? "",
            Bounds = new PixelRect(box.left, box.top, box.right, box.bottom),
            IsOffscreen = element.CachedIsOffscreen != 0,
            IsTarget = interactive && !Containers.Contains(type) && element.CachedIsEnabled != 0,
            IsModal = element.GetCachedPropertyValue(WindowIsModal) is true,
            Element = element,
            IsLeaf = Leaves.Contains(type)
        };
    }

    public static string IdOf(IUIAutomationElement element) {
        return element.GetCachedPropertyValue(RuntimeId) is int[] id ? string.Join('.', id) : "";
    }

    /// <summary>True for native surfaces, which Windows reports when it knows nothing more exact at a point.</summary>
    public static bool IsPlainSurface(int type) {
        return type is Pane or Window or TitleBar;
    }

    /// <summary>True for the rows of lists, trees and tables.</summary>
    public static bool IsRow(int type) {
        return type is ListItem or TreeItem or DataItem;
    }

    public static bool CanHoldPage(int type) {
        return type is Pane or Document;
    }

    public static string TypeName(int type) {
        return TypeNames.GetValueOrDefault(type) ?? type.ToString(CultureInfo.InvariantCulture);
    }
}
