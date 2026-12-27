using PadShift.Core.Habits;

namespace PadShift.Lab.Storage;

/// <summary>Saves what was learned now and then, and whenever it is asked to. UI thread only.</summary>
internal sealed class HabitKeeper(HabitMemory habits, LabFolder folder, List<string> problems)
{
    // Habits change with nearly every movement, and losing the last few clicks does no harm.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);
    private int _savedVersion = habits.Version;
    private DateTime _savedAt = DateTime.UtcNow;

    public void SaveIfDue()
    {
        if (habits.Version != _savedVersion && DateTime.UtcNow - _savedAt > Interval) Save();
    }

    public void Save()
    {
        (_savedVersion, _savedAt) = (habits.Version, DateTime.UtcNow);
        try
        {
            folder.SaveHabits(habits);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problems.Add(Texts.Of("habit_keeper.what_padshift_learned_was_not", e.Message));
        }
    }
}
