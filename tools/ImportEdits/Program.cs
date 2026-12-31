// Merges edits made in the game into this repository's Architect folder:
//   dotnet run --project tools/ImportEdits -- "dlc-edits 2026-12-31 20-00-00.zip"
// Also takes the unzipped folder, or the whole SilksongExtraDLC folder from the player's computer.
using System.IO.Compression;
using SilksongExtraDLC.Editor;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project tools/ImportEdits -- <zip or folder>");
    return 2;
}

var repository = Directory.GetCurrentDirectory();
var content = Path.Combine(repository, "Architect");
if (!File.Exists(Path.Combine(repository, "SilksongExtraDLC.csproj")))
{
    Console.Error.WriteLine("Run this from the repository's folder.");
    return 2;
}

var edits = args[0];
string? unzipped = null;
try
{
    if (File.Exists(edits))
    {
        unzipped = Directory.CreateTempSubdirectory("dlc-edits").FullName;
        ZipFile.ExtractToDirectory(edits, unzipped);
        edits = unzipped;
    }

    var current = Path.Combine(edits, "Current");
    if (!Directory.Exists(current))
    {
        Console.Error.WriteLine($"No edits found: {current} is missing.");
        return 1;
    }

    var conflicts = new List<string>();
    var before = EditableCopy.ReadContent(content);
    var merged = EditableCopy.MergeFolders(Path.Combine(edits, "Base"), current, content, conflicts);
    EditableCopy.Apply(content, merged);

    foreach (var file in before.Keys.Union(merged.Keys).Order())
    {
        if (!merged.TryGetValue(file, out var now)) Console.WriteLine($"removed  {file}");
        else if (!before.TryGetValue(file, out var old)) Console.WriteLine($"added    {file}");
        else if (!old.AsSpan().SequenceEqual(now)) Console.WriteLine($"changed  {file}");
    }

    foreach (var conflict in conflicts) Console.WriteLine($"changed on both sides, kept the edit from the game: {conflict}");
    return 0;
}
finally
{
    if (unzipped != null) Directory.Delete(unzipped, true);
}
