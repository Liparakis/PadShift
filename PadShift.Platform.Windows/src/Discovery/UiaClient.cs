using Interop.UIAutomationClient;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>Creates UI Automation clients. Each thread that talks to apps has its own.</summary>
internal static class UiaClient
{
    // These limits end PadShift's wait. The app may still be working on the request.
    private const uint TimeoutMs = 300;

    // Creating the first two clients at the same moment fails with E_FAIL, so creation is one at a time.
    private static readonly Lock Gate = new();

    public static (IUIAutomation Automation, IUIAutomationCacheRequest Request) Create()
    {
        lock (Gate)
        {
            var automation = new CUIAutomation8Class();
            ((IUIAutomation2)automation).ConnectionTimeout = TimeoutMs;
            ((IUIAutomation2)automation).TransactionTimeout = TimeoutMs;
            return (automation, UiaElements.CreateRequest(automation));
        }
    }
}
