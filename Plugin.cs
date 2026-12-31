using System.IO;
using BepInEx;
using BepInEx.Configuration;
using Silksong.ModMenu.Plugin;
using Silksong.ModMenu.Screens;
using SilksongExtraDLC.Editor;
using UnityEngine;

namespace SilksongExtraDLC;

/// <summary>
/// The rooms, items and quests are data in the Architect folder next to this plugin, which the Architect
/// mod loads by itself. This plugin adds the edit mode that opens that data in Architect's in-game editor.
/// </summary>
[BepInAutoPlugin(id: "io.github.isaachendrickson.silksongextradlc", name: "Silksong Extra DLC")]
[BepInDependency(ArchitectLink.PluginId)]
[BepInDependency("org.silksong-modding.modmenu")]
public partial class SilksongExtraDLCPlugin : BaseUnityPlugin, IModMenuCustomMenu
{
    private ConfigEntry<bool> _editMode = null!;
    private EditSession _session = null!;

    private void Awake()
    {
        // TODO: turn this off by default before releasing the mod to other players.
        _editMode = Config.Bind("Editor", "EditMode", true,
            "Opens this mod's own content in Architect's editor and keeps your changes when the mod updates. " +
            "Needs a restart.");

        _session = new EditSession(
            Logger,
            Path.GetDirectoryName(Info.Location)!,
            Path.Combine(Application.persistentDataPath, "SilksongExtraDLC"));
        if (_editMode.Value) _session.Start();
    }

    // Newer versions of ModMenu use the plugin's name and ignore this.
    public string ModMenuName() => Name;

    public AbstractMenuScreen BuildCustomMenu() => EditorMenu.Build(Name, _editMode, _session);
}
