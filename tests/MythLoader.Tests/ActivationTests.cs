using MythLoader.Core;

namespace MythLoader.Tests;

public sealed class ActivationTests : IDisposable
{
    private readonly SyntheticMod mod = new();
    private InstalledMod Inspect() => InstalledMod.Inspect(mod.Mods, "local/Example Mod");

    [Theory]
    [InlineData("""{"mods":[{"path":"LOCAL/example mod/","enabled":false}]}""", Activation.Inactive)]
    [InlineData("""[{"Name":"Example Mod","isEnabled":true}]""", Activation.Active)]
    [InlineData("""[{"modName":"example mod","enabled":false}]""", Activation.Inactive)]
    [InlineData("""[{"path":"subscribed/Example Mod","title":"Example Mod","enabled":true}]""", Activation.Unknown)]
    [InlineData("""[{"path":"local/Other","title":"Example Mod","enabled":true}]""", Activation.Unknown)]
    [InlineData("""[{"path":"local/../Example Mod","enabled":true}]""", Activation.Unknown)]
    [InlineData("""[{"path":"local/Example Mod","enabled":"true"}]""", Activation.Unknown)]
    [InlineData("""[{"title":"Example Mod","enabled":true,"Enabled":false}]""", Activation.Unknown)]
    [InlineData("""[{"title":"Example Mod","enabled":true,"isEnabled":true}]""", Activation.Unknown)]
    [InlineData("""[{"title":"Example Mod","enabled":true},{"path":"local/Example Mod","enabled":true}]""", Activation.Unknown)]
    [InlineData("""{"mods":[],"MODS":[{"Title":"Example Mod","enabled":true}]}""", Activation.Unknown)]
    [InlineData("""{"mods":{}}""", Activation.Unknown)]
    [InlineData("""[]""", Activation.Unknown)]
    [InlineData("not JSON", Activation.Unknown)]
    public void ResolvesOnlyUnambiguousRecords(string json, Activation expected)
    {
        File.WriteAllText(mod.Status, json, System.Text.Encoding.UTF8);
        Assert.Equal(expected, Inspect().State);
        Assert.Equal(json, File.ReadAllText(mod.Status));
        using var status = SyntheticMod.Exclusive(mod.Status);
    }

    [Fact]
    public void UsesPathOverTitleAndKeepsQualifiedCopiesSeparate()
    {
        Directory.CreateDirectory(Path.Combine(mod.Mods, "subscribed", "123_Example Mod"));
        var result = InstalledMod.Inspect(mod.Mods, "LOCAL/EXAMPLE MOD");
        Assert.Equal(Activation.Active, result.State);
        Assert.Equal(mod.Root, result.Folder);
        File.WriteAllText(mod.Status, """[{"Title":"Example Mod","Enabled":true}]""");
        Assert.Equal(Activation.Unknown, Inspect().State);
        Assert.Contains("Ambiguous", Inspect().Message);
    }

    [Fact]
    public void MissingStatusOrLocalFolderDoesNotImplyActivation()
    {
        Directory.CreateDirectory(Path.Combine(mod.Mods, "subscribed", "Other"));
        Assert.Equal(Activation.Unknown, InstalledMod.Inspect(mod.Mods, "local/Other").State);
        Assert.Equal(Activation.Unknown, InstalledMod.Inspect(mod.Mods, @"..\subscribed\Other").State);
        File.Delete(mod.Status);
        Assert.Equal(Activation.Unknown, Inspect().State);
        Assert.False(File.Exists(mod.Status));
    }

    [Fact]
    public void RefusesLinkedLocalRoot()
    {
        var local = Path.Combine(mod.Mods, "local");
        var outside = Path.Combine(mod.Mods, "outside");
        Directory.Move(local, outside);
        SyntheticMod.CreateJunction(local, outside);
        try
        {
            Assert.Equal(Activation.Unknown, Inspect().State);
            Assert.Contains("junction", Inspect().Message);
        }
        finally
        {
            Directory.Delete(local);
        }
    }

    [Theory]
    [InlineData("Example Mod")]
    [InlineData("subscribed/../local/Example Mod")]
    [InlineData("local/..")]
    [InlineData("local/Example Mod/")]
    [InlineData("downloaded/Example Mod")]
    public void RequiresOneExplicitInstallation(string id)
    {
        Assert.Equal(Activation.Unknown, InstalledMod.Inspect(mod.Mods, id).State);
    }

    [Fact]
    public void SubscriptionWithoutLocalDirectoryRequiresExactFolder()
    {
        Directory.Move(Path.Combine(mod.Mods, "local"), Path.Combine(mod.Mods, "subscribed"));
        File.WriteAllText(mod.Status, """[{"Path":"subscribed/Example Mod","Enabled":true}]""");
        Assert.Equal(["subscribed/Example Mod"], InstalledMod.ListFolders(mod.Mods));
        Assert.Equal(Activation.Active, InstalledMod.Inspect(mod.Mods, @"subscribed\Example Mod").State);
        Assert.Equal(Activation.Unknown, Inspect().State);
    }

    public void Dispose() => mod.Dispose();
}
