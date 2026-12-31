using System.Collections.Generic;
using BepInEx.Configuration;
using Silksong.ModMenu.Elements;
using Silksong.ModMenu.Screens;

namespace SilksongExtraDLC.Editor;

/// <summary>The page under Options, Mods.</summary>
internal static class EditorMenu
{
    private const string On = "On", Off = "Off";

    internal static AbstractMenuScreen Build(string title, ConfigEntry<bool> editMode, EditSession session)
    {
        var screen = new SimpleMenuScreen(title);
        var status = new TextLabel(session.Status);
        screen.Add(status);

        // Starts on the current setting, because the list begins with its first value.
        var choices = editMode.Value ? new List<string> { On, Off } : new List<string> { Off, On };
        var toggle = new ChoiceElement<string>("Edit mode", choices, "Restart the game after changing this");
        toggle.OnValueChanged += value => editMode.Value = value == On;
        screen.Add(toggle);

        var pack = new TextButton("Pack my edits");
        pack.OnSubmit += () => status.Text.text = session.Pack();
        screen.Add(pack);

        var open = new TextButton("Open my edits folder");
        open.OnSubmit += session.OpenFolder;
        screen.Add(open);
        return screen;
    }
}
