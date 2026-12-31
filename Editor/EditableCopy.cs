using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace SilksongExtraDLC.Editor;

/// <summary>
/// The copy of this mod's content that the editor changes. It lives next to the save files, because mod
/// managers wipe a mod's own folder on every update. New versions of the mod are merged into it.
/// </summary>
public sealed class EditableCopy
{
    private const int KeptBackups = 20;
    private const string BackupName = "yyyy-MM-dd HH-mm-ss-fff";

    private static readonly string[] ContentFolders = ["Scenes", "Prefabs", "Assets"];

    // Architect also creates these in its data folder and expects them to exist.
    private static readonly string[] OtherFolders = ["Backups", "ModAssets", "Hotbars"];

    /// <summary>The folder a player would look in, holding everything below.</summary>
    public string Root { get; }

    /// <summary>What the editor opens and saves.</summary>
    public string Current => Path.Combine(Root, "Current");

    /// <summary>The content of the last mod version that was merged in, which shows what has been edited since.</summary>
    private string Base => Path.Combine(Root, "Base");

    private string Backups => Path.Combine(Root, "Backups");

    public EditableCopy(string root) => Root = root;

    /// <summary>Brings in what changed in the installed mod. Returns what was changed on both sides and kept as edited.</summary>
    public List<string> Update(string shipped)
    {
        Backup();
        var conflicts = new List<string>();
        var merged = MergeFolders(Base, Current, shipped, conflicts);

        // The base goes last: if this is interrupted, the next start does the same merge again.
        Apply(Current, merged);
        Apply(Base, ReadContent(shipped));
        foreach (var folder in ContentFolders.Concat(OtherFolders)) Directory.CreateDirectory(Path.Combine(Current, folder));
        return conflicts;
    }

    /// <summary>Merges three content folders without writing anything. Throws if one holds a damaged file.</summary>
    public static Dictionary<string, byte[]> MergeFolders(string start, string mine, string theirs, List<string> conflicts)
    {
        var (from, own, other) = (ReadContent(start), ReadContent(mine), ReadContent(theirs));
        var merged = new Dictionary<string, byte[]>();
        foreach (var file in from.Keys.Union(own.Keys).Union(other.Keys).OrderBy(f => f, StringComparer.Ordinal))
        {
            var (a, b, c) = (Get(from, file), Get(own, file), Get(other, file));
            byte[]? result;
            if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                var text = ContentMerge.Merge(file, Decode(a), Decode(b), Decode(c), conflicts);
                result = text == null ? null : text == Decode(b) ? b : text == Decode(c) ? c : Utf8.GetBytes(text);
            }
            else
            {
                result = Same(b, a) ? c : b;
                if (!Same(b, a) && !Same(c, a) && !Same(b, c)) conflicts.Add(file);
            }

            if (result != null) merged[file] = result;
        }

        return merged;
    }

    /// <summary>Saves a copy of the edited content, unless the newest backup is already the same.</summary>
    public void Backup()
    {
        var content = ReadContent(Current);
        if (content.Count == 0) return;

        Directory.CreateDirectory(Backups);
        // Names sort by date.
        var old = Directory.GetDirectories(Backups).OrderBy(d => d, StringComparer.Ordinal).ToList();
        if (old.Count > 0 && SameContent(ReadContent(old[^1]), content)) return;

        Apply(Path.Combine(Backups, DateTime.Now.ToString(BackupName)), content);
        foreach (var folder in old.Take(old.Count + 1 - KeptBackups)) Directory.Delete(folder, true);
    }

    /// <summary>Zips the edits for sending. Includes the version they started from, so they can be merged.</summary>
    public string Pack()
    {
        var folder = Path.Combine(Root, "Packed");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"dlc-edits {DateTime.Now:yyyy-MM-dd HH-mm-ss}.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, source) in new[] { ("Current", Current), ("Base", Base) })
        {
            // Only content: Architect keeps other things here too, such as the key for its level sharing site.
            foreach (var (file, bytes) in ReadContent(source))
            {
                using var entry = zip.CreateEntry($"{name}/{file}").Open();
                entry.Write(bytes, 0, bytes.Length);
            }
        }

        return path;
    }

    /// <summary>Makes a folder hold exactly this content. Other kinds of files in it are left alone.</summary>
    public static void Apply(string folder, Dictionary<string, byte[]> content)
    {
        var old = ReadContent(folder);
        foreach (var (file, bytes) in content)
        {
            if (Same(Get(old, file), bytes)) continue;
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // Never leaves a half-written file behind.
            var temporary = path + ".new";
            File.WriteAllBytes(temporary, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }

        foreach (var file in old.Keys.Where(f => !content.ContainsKey(f))) File.Delete(Path.Combine(folder, file));
    }

    /// <summary>The content files in a folder by their path in it, such as Scenes/Name.architect.json.</summary>
    public static Dictionary<string, byte[]> ReadContent(string folder)
    {
        var content = new Dictionary<string, byte[]>();
        var workshop = Path.Combine(folder, "workshop.json");
        if (File.Exists(workshop)) content["workshop.json"] = File.ReadAllBytes(workshop);

        foreach (var kind in ContentFolders)
        {
            var path = Path.Combine(folder, kind);
            if (!Directory.Exists(path)) continue;
            foreach (var file in Directory.GetFiles(path))
            {
                var name = Path.GetFileName(file);
                var wanted = kind == "Assets"
                    ? !name.StartsWith(".", StringComparison.Ordinal) && !name.EndsWith(".new", StringComparison.Ordinal)
                    : name.EndsWith(".architect.json", StringComparison.Ordinal);
                if (wanted) content[$"{kind}/{name}"] = File.ReadAllBytes(file);
            }
        }

        return content;
    }

    private static readonly System.Text.UTF8Encoding Utf8 = new(false);

    private static string? Decode(byte[]? bytes) => bytes == null ? null : Utf8.GetString(bytes).TrimStart('\uFEFF');

    private static byte[]? Get(Dictionary<string, byte[]> content, string file) =>
        content.TryGetValue(file, out var bytes) ? bytes : null;

    private static bool Same(byte[]? a, byte[]? b) => a == null || b == null ? a == b : a.AsSpan().SequenceEqual(b);

    private static bool SameContent(Dictionary<string, byte[]> a, Dictionary<string, byte[]> b) =>
        a.Count == b.Count && a.All(f => Same(f.Value, Get(b, f.Key)));
}
