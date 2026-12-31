using System;
using System.IO;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using UnityEngine;

namespace SilksongExtraDLC.Editor;

/// <summary>Starts edit mode, and does what the menu's buttons ask for.</summary>
internal sealed class EditSession(ManualLogSource log, string pluginFolder, string root)
{
    private readonly EditableCopy _copy = new(root);
    private ArchitectLink? _architect;

    /// <summary>One line for the menu.</summary>
    internal string Status { get; private set; } = "Edit mode is off";

    internal void Start()
    {
        try
        {
            var architect = new ArchitectLink(Chainloader.PluginInfos[ArchitectLink.PluginId].Instance.GetType().Assembly);
            var installed = Path.Combine(pluginFolder, "Architect");
            var conflicts = _copy.Update(installed);
            foreach (var conflict in conflicts)
                log.LogWarning($"Changed both by you and by this version of the mod, so your version was kept: {conflict}");

            architect.Open(_copy.Current, installed, Backup);
            _architect = architect;
            Status = conflicts.Count == 0
                ? "Edit mode is on"
                : $"Edit mode is on. Kept your version of {conflicts.Count} thing(s) the update also changed";
            log.LogInfo($"{Status}. Your edits are in {_copy.Root}");
        }
        catch (Exception problem)
        {
            // The game then runs the installed content, and the edited files stay as they are.
            Status = "Edit mode couldn't start. Please send LogOutput.log";
            log.LogError($"Edit mode couldn't start: {problem}");
        }
    }

    /// <summary>Returns what to tell the player.</summary>
    internal string Pack()
    {
        if (_architect == null) return "Edit mode isn't running";
        // Architect only writes a room to disk when the editor closes.
        if (_architect.IsEditing) return "Close the editor first (E), then try again";

        try
        {
            var path = _copy.Pack();
            log.LogInfo($"Packed your edits into {path}");
            OpenFolder();
            return "Saved in the Packed folder";
        }
        catch (Exception problem)
        {
            log.LogError($"Couldn't pack your edits: {problem}");
            return "That didn't work. Please send LogOutput.log";
        }
    }

    internal void OpenFolder()
    {
        Directory.CreateDirectory(_copy.Root);
        Application.OpenURL(new Uri(_copy.Root + Path.DirectorySeparatorChar).AbsoluteUri);
    }

    private void Backup()
    {
        try
        {
            _copy.Backup();
        }
        catch (Exception problem)
        {
            log.LogError($"Couldn't back up your edits: {problem}");
            // Stops Architect from deleting content that has no backup.
            throw;
        }
    }
}
