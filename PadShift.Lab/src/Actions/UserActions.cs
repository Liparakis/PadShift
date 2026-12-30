using System.ComponentModel;
using System.Diagnostics;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Actions;

/// <summary>The custom actions on this computer, and the files of those that are scripts.</summary>
/// <remarks>
///     Changed on the UI thread only. <see cref="Find" /> is safe from any thread, since the list is replaced and
///     never changed.
/// </remarks>
internal sealed class UserActions {
    public const int LongestName = 18;
    private const int MostActions = 500;
    private readonly bool _canSave;

    private readonly LabFolder _folder;
    private readonly List<string> _problems;
    private volatile IReadOnlyList<CustomAction> _all;

    /// <summary>Where the user's files are.</summary>
    public string Folder => _folder.Root;

    public UserActions(LabFolder folder, List<string> problems) {
        (_folder, _problems) = (folder, problems);
        var loaded = folder.LoadActions(problems);
        (_all, _canSave) = (loaded ?? [], loaded is not null);
    }

    public IReadOnlyList<CustomAction> All => _all;

    public CustomAction? Find(string? id) {
        return _all.FirstOrDefault(a => a.Id == id);
    }

    /// <summary>The name of the action that a control runs, or null when it plays its role.</summary>
    public string? NameFor(PadControl control, ControlMap map) {
        return map.ActionOf(control) is { } id ? NameOf(id) : null;
    }

    /// <summary>The name of any action, made by the user or part of PadShift.</summary>
    public string NameOf(string id) {
        return BuiltInActions.Find(id)?.Name ?? Find(id)?.Name ?? Texts.Of("user_actions.missing_action");
    }

    /// <summary>True for an action that does not exist here, such as one from someone else's profile.</summary>
    public bool IsMissing(string id) {
        return BuiltInActions.Find(id) is null && Find(id) is null;
    }

    public static string? NameProblem(string name) {
        return name.Length == 0 ? Texts.Of("user_actions.enter_a_name") :
            name.Length > LongestName ? Texts.Of("user_actions.use_up_to_characters", LongestName) : null;
    }

    /// <summary>Makes something a usable name to start from.</summary>
    public static string Shorten(string name) {
        var clean = string.Concat(name.Where(c => !char.IsControl(c))).Trim();
        return clean.Length == 0 ? "Action" : clean[..Math.Min(clean.Length, LongestName)].Trim();
    }

    /// <summary>Adds an action, or returns null and reports why it could not be saved.</summary>
    /// <param name="target">Not used for a script, which gets a file of its own.</param>
    public CustomAction? Add(string name, ActionKind kind, string target) {
        var id = CustomAction.NewId();
        var action = new CustomAction(id, name, kind, target);
        if (_all.Count >= MostActions) return Fail(Texts.Of("user_actions.there_is_room_for_actions", MostActions));
        try {
            if (action.IsScript) {
                action = action with { Target = id[(id.LastIndexOf('/') + 1)..] + LabFolder.ExtensionOf(kind) };
                _folder.CreateScript(action.Target, Template(kind, name));
            }

            return Save([.. _all, action]) ? action : null;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            return Fail(Texts.Of("user_actions.the_script_was_not_made", e.Message));
        }
    }

    /// <summary>Adds actions that someone else made, once the user agreed. All of them or none.</summary>
    /// <returns>False when they could not be saved, which is reported.</returns>
    public bool AddAll(IReadOnlyList<CustomAction> actions) {
        if (_all.Count + actions.Count <= MostActions) return actions.Count == 0 || Save([.. _all, .. actions]);
        Fail(Texts.Of("user_actions.there_is_room_for_actions", MostActions));
        return false;
    }

    /// <summary>Gives an action that is no script something else to do.</summary>
    public void Change(string id, string target) {
        Save([.. _all.Select(a => a.Id == id ? a with { Target = target } : a)]);
    }

    public void Rename(string id, string name) {
        Save([.. _all.Select(a => a.Id == id ? a with { Name = name } : a)]);
    }

    /// <summary>Forgets an action. Its script file stays, since it may be the only copy.</summary>
    public void Remove(string id) {
        Save([.. _all.Where(a => a.Id != id)]);
    }

    /// <summary>Opens a script for editing. Always in Notepad, since opening a script file itself could run it.</summary>
    public void Edit(CustomAction action) {
        try {
            using var editor = Process.Start(
                new ProcessStartInfo("notepad.exe") { ArgumentList = { Path.Combine(_folder.Scripts, action.Target) } }
            );
        } catch (Win32Exception) {
            _problems.Add(Texts.Of("user_actions.notepad_did_not_open_the", _folder.Scripts));
        }
    }

    private bool Save(IReadOnlyList<CustomAction> actions) {
        try {
            if (!_canSave) throw new IOException(Texts.Of("user_actions.the_file_there_could_not"));
            _folder.SaveActions(actions);
            _all = actions;
            return true;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            Fail(Texts.Of("user_actions.your_actions_are_not_saved", _folder.Root, e.Message));
            return false;
        }
    }

    private CustomAction? Fail(string problem) {
        _problems.Add(problem);
        return null;
    }

    private static string Template(ActionKind kind, string name) {
        return kind switch {
            ActionKind.Cmd => $"@echo off\r\nrem {name}\r\nrem Write your commands below, then save.\r\n\r\n",
            ActionKind.Bash => $"#!/usr/bin/env bash\n# {name}\n# Write your commands below, then save.\n\n",
            // Without the property, single files are built for AOT, where JSON and much else fails when it runs.
            _ =>
                $"// {name}\r\n// Write your C# below, then save. No class or Main is needed. Lines with \"using\" go first.\r\n#:property PublishAot=false\r\n\r\nConsole.WriteLine(\"It works\");\r\n"
        };
    }
}
