using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <param name="Id">
///     Of this kind of card. It stays the same when Windows is restarted or a screen is plugged in, unlike
///     the place in the list.
/// </param>
/// <param name="Place">In the list of Windows right now.</param>
internal sealed unsafe record GraphicsCard(string Id, string Name, int Place) {
    // https://learn.microsoft.com/windows/win32/api/dxgi/, by their places in the tables of functions.
    private const int Release = 2, EnumAdapters1 = 12, GetDesc1 = 10;

    // Windows lists this too, which is the processor pretending to be a graphics card:
    // https://learn.microsoft.com/windows/win32/direct3ddxgi/d3d10-graphics-programming-guide-dxgi
    private const uint Microsoft = 0x1414, BasicRenderDriver = 0x8c;

    /// <summary>Every graphics card, built in or not. Two of the same kind count as one.</summary>
    public static List<GraphicsCard> All() {
        var cards = new List<GraphicsCard>();
        void*** factory;
        if (CreateDXGIFactory1(new Guid("770aae78-f26f-4dba-a829-253c83d1b387"), &factory) < 0) return cards;
        void*** adapter;
        for (var place = 0;
             ((delegate* unmanaged<void***, uint, void****, int>) (*factory)[EnumAdapters1])(
                 factory, (uint) place, &adapter
             ) >= 0;
             place++) {
            Description about;
            var hasDescription =
                ((delegate* unmanaged<void***, Description*, int>) (*adapter)[GetDesc1])(adapter, &about) >= 0;
            ((delegate* unmanaged<void***, uint>) (*adapter)[Release])(adapter);
            if (!hasDescription || about is { Vendor: Microsoft, Device: BasicRenderDriver }) continue;
            var id = $"{about.Vendor:x4}-{about.Device:x4}-{about.Board:x8}";
            if (cards.All(c => c.Id != id)) cards.Add(new GraphicsCard(id, new string(about.Name).Trim(), place));
        }

        ((delegate* unmanaged<void***, uint>) (*factory)[Release])(factory);
        return cards;
    }

    [DllImport("dxgi")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CreateDXGIFactory1(in Guid kind, void**** factory);

    [StructLayout(LayoutKind.Sequential)]
    private struct Description {
        public fixed char Name[128];
        public uint Vendor, Device, Board, Revision;
        public nuint OwnMemory, ReservedMemory, SharedMemory;
        public long Session;
        public uint Flags;
    }
}
