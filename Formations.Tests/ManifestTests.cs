using System.Text.Json;
using Meitou.Content;
using Meitou.Modding;

namespace Formations.Tests;

/// <summary>
/// The manifest and the code agree: the loader refuses a mod whose entry is missing or whose id differs from what its code registers under.
/// </summary>
public sealed class ManifestTests
{
    [Fact]
    public void The_manifest_names_the_entry_and_its_id()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "meitou.json")));
        var root = manifest.RootElement;

        var entry = typeof(FormationsMod).Assembly.GetType(root.GetProperty("entry").GetString()!);

        Assert.NotNull(entry);
        Assert.True(typeof(IMod).IsAssignableFrom(entry));
        Assert.Equal(FormationsMod.Id, root.GetProperty("id").GetString());
    }

    /// <summary>
    /// The data mod the game loads the code mod through holds no records, and its header's description, which the Mods page shows, says how to
    /// use the mod.
    /// </summary>
    [Fact]
    public void The_data_mod_header_describes_how_to_drag_a_formation()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Formations.mod");

        var header = ModHeader.TryRead(path);

        Assert.NotNull(header);
        Assert.Equal(17, header.FileType);
        Assert.Contains("right mouse button", header.Description);
        Assert.Equal(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "description.txt")).ReplaceLineEndings("\n").TrimEnd('\n'),
            header.Description);
        Assert.Equal([0, 0], ReadLastInts(path));   // next id and record count: no records
    }

    /// <summary>
    /// The file's last two int32s.
    /// </summary>
    static int[] ReadLastInts(string path)
    {
        var bytes = File.ReadAllBytes(path);
        return [BitConverter.ToInt32(bytes, bytes.Length - 8), BitConverter.ToInt32(bytes, bytes.Length - 4)];
    }
}
