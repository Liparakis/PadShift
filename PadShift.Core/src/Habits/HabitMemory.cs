using System.Security.Cryptography;
using System.Text;
using PadShift.Core.Calibration;
using PadShift.Core.Scene;

namespace PadShift.Core.Habits;

/// <summary>How often an item was clicked, and how often the pointer only passed it.</summary>
public sealed record Habit(int Clicked, int Passed);

/// <summary>
///     Learns gradually what the user clicks and in which order, so those items hold the pointer more and others
///     less.
/// </summary>
/// <remarks>
///     An item is remembered as a keyed hash of its app, kind, and name, never as text. That keeps names out of the file,
///     but
///     someone with the file could still test a guess. Items without a name are not remembered. What often follows
///     another click is kept the same way, under both hashes. Bounded by
///     <see cref="Most" /> items. The least used go first. Safe from any thread.
/// </remarks>
public sealed class HabitMemory {
    public const int Most = 2000;
    public const int KeyLength = 32;
    public const double Weakest = 0.5;

    public const double Strongest = 1.6;

    // A click says more than passing by, since the way to any item leads past others.
    private const int ClickWeight = 6;

    // The larger, the more it takes to move away from the usual strength.
    private const int Doubt = 12;

    // Once can be chance. Only a repeated order counts as a routine.
    private const int ClicksForRoutine = 2;

    // What most people click, until this user's own habits say more.
    private const double UsualForControls = 1.05;

    private const double UsualForSurfaces = 0.85;

    // Old habits fade, so a new one can take over.
    private const int Fades = 60;
    private const int LongestName = 200;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Habit> _habits = [];
    private volatile bool _isOn = true;
    private byte[] _key = RandomNumberGenerator.GetBytes(KeyLength);

    /// <summary>While off nothing is learned and nothing changes.</summary>
    public bool IsOn {
        get => _isOn;
        set => _isOn = value;
    }

    /// <summary>Fits the speed and hold of the pointer to the user's hand.</summary>
    public PointerCoach Coach { get; } = new();

    /// <summary>Changes with everything learned or forgotten.</summary>
    public int Version { get; private set; }

    public int Count {
        get {
            lock (_gate) {
                return _habits.Count;
            }
        }
    }

    /// <summary>The key of an item, or null when it has no name.</summary>
    public string? KeyOf(string app, Target target) {
        if (string.IsNullOrWhiteSpace(target.Name)) return null;
        var name = target.Name.Length > LongestName ? target.Name[..LongestName] : target.Name;
        return Convert.ToHexString(
            HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{app}\n{target.Kind}\n{name}")), 0, 10
        );
    }

    /// <summary>How much an item should hold the pointer. 1 is usual.</summary>
    /// <param name="after">The key of the item that was clicked before, if any.</param>
    public double StrengthOf(string key, string kind, string? after = null) {
        lock (_gate) {
            var usual = kind is "Group" or "Image" ? UsualForSurfaces :
                kind is "Button" or "Link" or "Tab" or "MenuItem" or "Edit" ? UsualForControls : 1;
            var strength = usual * Lean(_habits.GetValueOrDefault(key));
            if (after is not null && _habits.GetValueOrDefault(Routine(after, key)) is
                    { Clicked: >= ClicksForRoutine } routine) strength = Math.Max(strength, Lean(routine));
            return Math.Clamp(strength, Weakest, Strongest);
        }
    }

    /// <param name="after">The key of the item that was clicked before, if any.</param>
    public void Clicked(string key, string? after = null) {
        Add(key, 1, 0);
        if (after is not null && after != key) Add(Routine(after, key), 1, 0);
    }

    public void Passed(string key) {
        Add(key, 0, 1);
    }

    public void Learn(AimTry one) {
        if (Coach.Add(one)) Version++;
    }

    public void Forget() {
        lock (_gate) {
            _habits.Clear();
            _key = RandomNumberGenerator.GetBytes(KeyLength);
            Coach.Set(Tuning.None);
            Version++;
        }
    }

    public (byte[] Key, Dictionary<string, Habit> Habits) Export() {
        lock (_gate) {
            return ([.. _key], new Dictionary<string, Habit>(_habits));
        }
    }

    /// <exception cref="ArgumentException">The key has the wrong length.</exception>
    public void Import(byte[] key, IEnumerable<KeyValuePair<string, Habit>> habits) {
        if (key.Length != KeyLength) throw new ArgumentException("The key has the wrong length.");
        lock (_gate) {
            _key = key;
            _habits.Clear();
            foreach (var (id, habit) in habits.Take(Most))
                _habits[id] = new Habit(Math.Clamp(habit.Clicked, 0, Fades), Math.Clamp(habit.Passed, 0, Fades));
        }
    }

    private static string Routine(string after, string key) {
        return $"{after}>{key}";
    }

    // From -1 for something always passed to 1 for something always clicked, and near 0 while little is known.
    private static double Lean(Habit? habit) {
        if (habit is null) return 1;
        var clicked = ClickWeight * habit.Clicked;
        var lean = (clicked - habit.Passed) / (double) (clicked + habit.Passed + Doubt);
        return 1 + lean * (lean > 0 ? Strongest - 1 : 1 - Weakest);
    }

    private void Add(string key, int clicked, int passed) {
        lock (_gate) {
            var old = _habits.GetValueOrDefault(key) ?? new Habit(0, 0);
            var habit = new Habit(old.Clicked + clicked, old.Passed + passed);
            if (habit.Clicked + habit.Passed > Fades) habit = new Habit(habit.Clicked / 2, habit.Passed / 2);
            _habits[key] = habit;
            if (_habits.Count > Most) MakeRoom(key);
            Version++;
        }
    }

    // A tenth at once, so this rarely runs.
    private void MakeRoom(string keep) {
        var least = _habits.Where(h => h.Key != keep).OrderBy(h => h.Value.Clicked).ThenBy(h => h.Value.Passed)
                           .ThenBy(h => h.Key, StringComparer.Ordinal).Take(Most / 10).Select(h => h.Key).ToList();
        foreach (var key in least) _habits.Remove(key);
    }
}
