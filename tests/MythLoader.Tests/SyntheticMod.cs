using System.Diagnostics;
using System.Xml.Linq;

namespace MythLoader.Tests;

internal sealed class SyntheticMod : IDisposable
{
    public string Mods { get; } = Directory.CreateTempSubdirectory("Myth Loader ").FullName;
    public string Root => Path.Combine(Mods, "local", "Example Mod");
    public string Status => Path.Combine(Mods, "myth-mod-status.json");
    public string Cache => Path.Combine(Root, "intermediate", "modelcache");
    public string Manifest => Path.Combine(Cache, "modelManifest_mods.xml");
    public string Model => Path.Combine(Cache, "Units", "Body.tmm");
    public string Animation => Path.Combine(Cache, "Units", "Walk.tma");
    public const int TotalBytes = 300_003;

    public SyntheticMod()
    {
        Directory.CreateDirectory(Path.Combine(Cache, "Units"));
        File.WriteAllText(Status, """{"Mods":[{"Path":"local\\Example Mod\\","Title":"Display name","Enabled":true,"Priority":3}]}""");
        File.WriteAllBytes(Model, [1, 2, 3]);
        File.WriteAllBytes(Animation, new byte[TotalBytes - 3]);
        File.WriteAllBytes(Model + ".data", [4]);
        File.WriteAllBytes(Path.Combine(Cache, "extra.tmm"), [5]);
        var mirror = Directory.CreateDirectory(Path.Combine(Root, "game", "art", "Units"));
        File.WriteAllBytes(Path.Combine(mirror.FullName, "Body.tmm"), [6]);
        Declare(@"units\walk.TMA", "Units/Body.tmm");
    }

    public void Declare(params string[] files) =>
        new XElement("modelCache", files.Select(f => new XElement("file", new XAttribute("mergeMode", "add"), f)))
            .Save(Manifest);

    public static void CreateJunction(string link, string target)
    {
        // Directory junctions work without developer mode or elevated symlink privileges.
        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command",
                "New-Item -ItemType Junction -Path $env:TEST_LINK -Target $env:TEST_TARGET -ErrorAction Stop | Out-Null" },
            Environment = { ["TEST_LINK"] = link, ["TEST_TARGET"] = target }
        };
        using var process = Process.Start(start)!;
        Assert.True(process.WaitForExit(10000));
        Assert.Equal(0, process.ExitCode);
    }

    public void AssertReleased()
    {
        using var manifest = Exclusive(Manifest);
        using var model = Exclusive(Model);
        using var animation = Exclusive(Animation);
    }

    public static FileStream Exclusive(string path) => File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);

    public void Dispose() => Directory.Delete(Mods, recursive: true);
}
