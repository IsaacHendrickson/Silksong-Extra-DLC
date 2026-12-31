using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace SilksongExtraDLC.Editor;

/// <summary>
/// Points Architect's editor at this mod's content. Architect only edits what is in its own data folder: content
/// that comes with a mod is played but can't be selected. So its data folder is swapped for the editable copy,
/// and the installed content is taken out so that nothing appears twice.
/// Architect isn't published as a package to compile against, so everything is found by name.
/// </summary>
internal sealed class ArchitectLink
{
    internal const string PluginId = "com.cometcake575.architect";

    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static Action? _beforeWipe;

    private readonly FieldInfo _dataPath, _workshopData, _isEditing;
    private readonly MethodInfo _loadWorkshop, _wipe;
    private readonly PropertyInfo _registerEarly;
    private readonly MethodInfo _unregister;
    private readonly FieldInfo _items, _source;
    private readonly List<string> _directories, _assetPaths;
    private readonly Dictionary<string, List<string>> _rooms;
    private readonly Dictionary<string, string> _prefabs;
    private readonly IList _modWorkshops;

    /// <summary>Looks everything up first, so that an unsupported version fails before anything is changed.</summary>
    internal ArchitectLink(Assembly architect)
    {
        var storage = Type("Storage.StorageManager");
        var workshop = Type("Workshop.WorkshopManager");
        var loader = Type("Api.MapLoader");
        var data = Type("Workshop.WorkshopData");
        var item = Type("Workshop.Items.WorkshopItem");

        _dataPath = Field(storage, "DataPath");
        _loadWorkshop = Method(storage, "LoadWorkshopData");
        _wipe = Method(storage, "WipeLevelData");
        _workshopData = Field(workshop, "WorkshopData");
        _isEditing = Field(Type("Editor.EditManager"), "IsEditing");
        _items = Field(data, "Items");
        _source = Field(data, "ExternalSource");
        _registerEarly = item.GetProperty("RegisterEarly", Any) ?? throw Missing("RegisterEarly");
        _unregister = Method(item, "Unregister");

        _directories = Value<List<string>>(storage, "Directories");
        _assetPaths = Value<List<string>>(Type("Storage.CustomAssetManager"), "AssetPaths");
        _rooms = Value<Dictionary<string, List<string>>>(loader, "StandaloneMaps");
        _prefabs = Value<Dictionary<string, string>>(loader, "StandalonePrefabs");
        _modWorkshops = Value<IList>(workshop, "ExtWorkshops");
        return;

        Type Type(string name) => architect.GetType("Architect." + name) ?? throw Missing(name);
        static FieldInfo Field(Type type, string name) => type.GetField(name, Any) ?? throw Missing(name);
        static MethodInfo Method(Type type, string name) => type.GetMethod(name, Any, null, [], null) ?? throw Missing(name);
        static T Value<T>(Type type, string name) where T : class => Field(type, name).GetValue(null) as T ?? throw Missing(name);
        static Exception Missing(string name) => new MissingMemberException($"This version of Architect has no {name}.");
    }

    internal bool IsEditing => (bool)_isEditing.GetValue(null);

    /// <summary>Has to run while plugins are still loading, before Architect sets its content up.</summary>
    internal void Open(string editable, string installed, Action beforeWipe)
    {
        var (oldPath, oldWorkshop) = (_dataPath.GetValue(null), _workshopData.GetValue(null));
        try
        {
            // Cleared first, or loading would also remove the player's own items, which aren't set up yet.
            _dataPath.SetValue(null, editable);
            _workshopData.SetValue(null, null);
            _loadWorkshop.Invoke(null, null);

            // Downloading a shared level or loading a project in Architect deletes everything in its data folder.
            _beforeWipe = beforeWipe;
            new Harmony(SilksongExtraDLCPlugin.Id).Patch(_wipe, new HarmonyMethod(typeof(ArchitectLink), nameof(BeforeWipe)));
        }
        catch
        {
            _dataPath.SetValue(null, oldPath);
            _workshopData.SetValue(null, oldWorkshop);
            throw;
        }

        if (oldWorkshop != null) RemoveEarlyItems(oldWorkshop);
        RemoveInstalled(Path.GetFullPath(installed));
    }

    private void RemoveInstalled(string installed)
    {
        foreach (var files in _rooms.Values) files.RemoveAll(IsInstalled);
        foreach (var name in _prefabs.Where(p => IsInstalled(p.Value)).Select(p => p.Key).ToList()) _prefabs.Remove(name);
        _directories.RemoveAll(IsInstalled);
        _assetPaths.RemoveAll(IsInstalled);

        // Architect names these after the folder that the mod is in.
        var source = Path.GetFileName(Path.GetDirectoryName(installed));
        foreach (var workshop in _modWorkshops.Cast<object>().Where(w => (string?)_source.GetValue(w) == source).ToList())
        {
            _modWorkshops.Remove(workshop);
            RemoveEarlyItems(workshop);
        }

        return;

        bool IsInstalled(string path)
        {
            var full = Path.GetFullPath(path);
            return full == installed || full.StartsWith(installed + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }
    }

    /// <summary>Only these are set up by now. The others were never added to the game.</summary>
    private void RemoveEarlyItems(object workshop)
    {
        foreach (var item in (IEnumerable)_items.GetValue(workshop))
        {
            if ((bool)_registerEarly.GetValue(item)) _unregister.Invoke(item, null);
        }
    }

    private static void BeforeWipe() => _beforeWipe?.Invoke();
}
