using System.Text.Json;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Lab.Storage;

/// <summary>One line about a moment worth discussing. No window titles, target names, or anything typed.</summary>
internal static class MarkedMoment {
    public static string Write(
        ControllerType controller,
        string configuration,
        LabSession session,
        DateTimeOffset time
    ) {
        var settings = session.Settings;
        return JsonSerializer.Serialize(
            new {
                time,
                controller = controller.Id,
                configuration,
                abilities = session.Abilities.ToString(),
                changed = ParameterCatalog.All.Where(p => p.Get(settings) != p.Default)
                                          .ToDictionary(p => p.Id, p => p.Get(settings)),
                processing = session.Timings.Processing.Summarize(),
                decision = session.Timings.Decision.Summarize(),
                check = session.Timings.Verification.Summarize(),
                highlight = session.Timings.Highlight.Summarize(),
                usage = session.Usage,
            }, JsonSerializerOptions.Web
        );
    }
}
