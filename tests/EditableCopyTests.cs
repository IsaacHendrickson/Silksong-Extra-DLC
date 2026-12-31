using System.IO.Compression;
using Newtonsoft.Json.Linq;
using SilksongExtraDLC.Editor;
using Xunit;

public sealed class EditableCopyTests : IDisposable
{
    private const string Room = "Scenes/Room.architect.json";

    private readonly string _folder = Directory.CreateTempSubdirectory("dlc-tests").FullName;
    private readonly EditableCopy _copy;

    public EditableCopyTests() => _copy = new EditableCopy(Path.Combine(_folder, "copy"));

    public void Dispose() => Directory.Delete(_folder, true);

    private string Shipped => Path.Combine(_folder, "shipped");

    private static string Wall(string id, object x) =>
        $$$"""{"placement":{"id":"wall","pid":"{{{id}}}","pos":{"x":{{{x}}},"y":2.0,"z":0.0}},"events":[],"listeners":[],"config":{"size":"1.0"}}""";

    private static string RoomOf(params string[] objects) => $$"""{"placements":[{{string.Join(",", objects)}}],"tilemap":[],"script":[]}""";

    private void Ship(string file, string? text) => Put(Shipped, file, text);
    private void Edit(string file, string? text) => Put(_copy.Current, file, text);

    private static void Put(string folder, string file, string? text)
    {
        var path = Path.Combine(folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (text == null) File.Delete(path);
        else File.WriteAllText(path, text);
    }

    private JObject Current(string file) => JObject.Parse(File.ReadAllText(Path.Combine(_copy.Current, file)));

    private Dictionary<string, double> Walls() => Current(Room)["placements"]!
        .ToDictionary(p => (string)p["placement"]!["pid"]!, p => (double)p["placement"]!["pos"]!["x"]!);

    [Fact]
    public void First_start_copies_the_content()
    {
        Ship(Room, RoomOf(Wall("a", 1)));
        Ship("Assets/picture.png", "png");
        Assert.Empty(_copy.Update(Shipped));
        Assert.Equal(1, Walls()["a"]);
        Assert.True(File.Exists(Path.Combine(_copy.Current, "Assets", "picture.png")));
        Assert.True(Directory.Exists(Path.Combine(_copy.Current, "Hotbars")));
    }

    [Fact]
    public void Edits_survive_an_update_to_the_same_room()
    {
        Ship(Room, RoomOf(Wall("a", 1), Wall("b", 1), Wall("c", 1)));
        _copy.Update(Shipped);
        Edit(Room, RoomOf(Wall("a", 5), Wall("b", 1), Wall("mine", 7)));
        Ship(Room, RoomOf(Wall("a", 1), Wall("b", 9), Wall("c", 1), Wall("new", 3)));

        Assert.Empty(_copy.Update(Shipped));
        Assert.Equal(new() { ["a"] = 5, ["b"] = 9, ["mine"] = 7, ["new"] = 3 }, Walls());
    }

    [Fact]
    public void Your_version_wins_when_both_changed_one_object()
    {
        Ship(Room, RoomOf(Wall("a", 1), Wall("b", 1), Wall("c", 1)));
        _copy.Update(Shipped);
        Edit(Room, RoomOf(Wall("a", 5), Wall("c", 5)));
        Ship(Room, RoomOf(Wall("a", 9), Wall("b", 9)));

        Assert.Equal(3, _copy.Update(Shipped).Count);
        Assert.Equal(new() { ["a"] = 5, ["c"] = 5 }, Walls());
        // Reported once, not on every start.
        Assert.Empty(_copy.Update(Shipped));
    }

    [Fact]
    public void Architect_rewriting_a_room_is_not_an_edit()
    {
        Ship(Room, RoomOf(Wall("a", 1), Wall("b", "22.35")));
        _copy.Update(Shipped);
        Edit(Room, """
            {"placements":[
              {"placement":{"id":"wall","pid":"a","pos":{"x":1.0,"y":2,"z":0}},"config":{"size":"1"}},
              {"placement":{"id":"wall","pid":"b","pos":{"x":22.3500004,"y":2.0,"z":-0.0}},"config":{"size":"1"}}]}
            """);
        Ship(Room, RoomOf(Wall("a", 2), Wall("b", 3)));

        Assert.Empty(_copy.Update(Shipped));
        Assert.Equal(new() { ["a"] = 2, ["b"] = 3 }, Walls());
    }

    [Fact]
    public void Workshop_items_and_tiles_merge_one_by_one()
    {
        Ship("workshop.json", """{"items":[{"type":"Quest","name":"q","config":{"t":"old"}}]}""");
        Ship(Room, """{"placements":[],"tilemap":[{"Item1":1,"Item2":1}],"script":[]}""");
        _copy.Update(Shipped);
        Edit("workshop.json", """{"items":[{"type":"Quest","name":"q","config":{"t":"mine"}}]}""");
        Edit(Room, """{"placements":[],"tilemap":[{"Item1":2,"Item2":2}],"script":[]}""");
        Ship("workshop.json", """{"items":[{"type":"Quest","name":"q","config":{"t":"old"}},{"type":"Tool","name":"q","config":{}}]}""");
        Ship(Room, """{"placements":[],"tilemap":[{"Item1":1,"Item2":1},{"Item1":3,"Item2":3}],"script":[]}""");

        Assert.Empty(_copy.Update(Shipped));
        Assert.Equal(["mine", null], Current("workshop.json")["items"]!.Select(i => (string?)i["config"]!["t"]));
        Assert.Equal([2, 3], Current(Room)["tilemap"]!.Select(t => (int)t["Item1"]!));
    }

    [Fact]
    public void Rooms_you_emptied_stay_empty_and_removed_rooms_go()
    {
        Ship(Room, RoomOf(Wall("a", 1)));
        Ship("Scenes/Old.architect.json", RoomOf(Wall("a", 1)));
        _copy.Update(Shipped);
        Edit(Room, null);
        Ship("Scenes/Old.architect.json", null);
        _copy.Update(Shipped);
        Assert.Equal([], Directory.GetFiles(Path.Combine(_copy.Current, "Scenes")));
    }

    [Fact]
    public void A_damaged_file_stops_the_update_without_changing_anything()
    {
        Ship(Room, RoomOf(Wall("a", 1)));
        _copy.Update(Shipped);
        Edit(Room, "{\"placements\":[");
        Ship(Room, RoomOf(Wall("a", 2)));
        Assert.Contains(Room, Assert.Throws<InvalidOperationException>(() => _copy.Update(Shipped)).Message);
        Assert.Equal("{\"placements\":[", File.ReadAllText(Path.Combine(_copy.Current, Room)));
    }

    [Fact]
    public void Backups_are_made_on_change_and_limited()
    {
        Ship(Room, RoomOf(Wall("a", 0)));
        _copy.Update(Shipped);
        for (var i = 1; i <= 25; i++)
        {
            Edit(Room, RoomOf(Wall("a", i)));
            _copy.Backup();
            _copy.Backup();
            Thread.Sleep(2);
        }

        var backups = Directory.GetDirectories(Path.Combine(_copy.Root, "Backups")).Order().ToList();
        Assert.Equal(20, backups.Count);
        Assert.Contains("\"x\":25", File.ReadAllText(Path.Combine(backups[^1], Room)));
    }

    [Fact]
    public void Packed_edits_hold_content_only()
    {
        Ship(Room, RoomOf(Wall("a", 1)));
        _copy.Update(Shipped);
        Edit("key.txt", "secret");
        using var zip = ZipFile.OpenRead(_copy.Pack());
        Assert.Equal(["Base/" + Room, "Current/" + Room], zip.Entries.Select(e => e.FullName).Order());
    }
}
