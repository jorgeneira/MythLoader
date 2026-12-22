using System.Xml;
using MythLoader.Core;

namespace MythLoader.Tests;

public sealed class DiscoveryTests : IDisposable
{
    private readonly SyntheticMod mod = new();

    [Fact]
    public void DryRunUsesDeclarationOrderAndOnlyMetadata()
    {
        using var locked = SyntheticMod.Exclusive(mod.Animation);
        var plan = Preloader.DryRun(mod.Root);
        Assert.Collection(plan,
            f => Assert.Equal(new CacheFile("units/walk.TMA", mod.Animation, 300_000), f),
            f => Assert.Equal(new CacheFile("Units/Body.tmm", mod.Model, 3), f));
    }

    [Theory]
    [InlineData("modelManifest_mods.xml")]
    [InlineData("Units/Body.tmm.data")]
    [InlineData("Units/../Units/Body.tmm")]
    [InlineData(@"..\..\game\art\Units\Body.tmm")]
    [InlineData(@"C:\outside.tmm")]
    [InlineData(@"C:relative.tmm")]
    [InlineData(@"\\host\share\x.tma")]
    [InlineData("/rooted.tmm")]
    [InlineData("Units/Body.tmm:other.tmm")]
    [InlineData("Units. /Body.tmm")]
    [InlineData("Units//Body.tmm")]
    [InlineData("Units/./Body.tmm")]
    [InlineData("CON.tma")]
    [InlineData("com1.tmm")]
    [InlineData(" Body.tmm")]
    public void RejectsUnsafeOrUnsupportedNames(string name)
    {
        mod.Declare(name);
        Assert.Throws<InvalidDataException>(() => Preloader.DryRun(mod.Root));
    }

    [Theory]
    [InlineData("<modelCache/>")]
    [InlineData("<modelcache><file>Units/Body.tmm</file></modelcache>")]
    [InlineData("<modelCache><file mergeMode='replace'>Units/Body.tmm</file></modelCache>")]
    [InlineData("<modelCache><file>Units/Body.tmm</file></modelCache>")]
    public void RejectsNonAdditiveOrEmptyManifests(string xml)
    {
        File.WriteAllText(mod.Manifest, xml);
        Assert.Throws<InvalidDataException>(() => Preloader.DryRun(mod.Root));
    }

    [Theory]
    [InlineData("<modelCache><file mergeMode='add'>Units/Body.tmm</file>")]
    [InlineData("<modelCache><file mergeMode='add'><path/></file></modelCache>")]
    [InlineData("<modelCache><file mergeMode='add'>Units/Body.tmm</file></modelCache><extra/>")]
    [InlineData("<!DOCTYPE modelCache [<!ENTITY x SYSTEM 'file:///missing'>]><modelCache><file mergeMode='add'>&x;</file></modelCache>")]
    public void RejectsMalformedXmlAndEntities(string xml)
    {
        File.WriteAllText(mod.Manifest, xml);
        Assert.Throws<XmlException>(() => Preloader.DryRun(mod.Root));
        mod.AssertReleased();
    }

    [Fact]
    public void RejectsEquivalentDeclarations()
    {
        mod.Declare(@"units\body.TMM", "Units/Body.tmm");
        Assert.Contains("Duplicate", Assert.Throws<InvalidDataException>(() => Preloader.DryRun(mod.Root)).Message);
    }

    [Fact]
    public void ReportsMissingFileEvenIfMirrorExists()
    {
        File.Delete(mod.Model);
        Assert.Contains("Body.tmm", Assert.Throws<FileNotFoundException>(() => Preloader.DryRun(mod.Root)).Message);
    }

    [Fact]
    public void RejectsJunctionAndRechecksPathAtOpen()
    {
        var file = Preloader.DryRun(mod.Root)[1];
        var units = Path.GetDirectoryName(mod.Model)!;
        var outside = Path.Combine(mod.Root, "outside");
        Directory.Move(units, outside);
        SyntheticMod.CreateJunction(units, outside);
        try
        {
            Assert.Throws<InvalidDataException>(() => Preloader.DryRun(mod.Root));
            Assert.Throws<InvalidDataException>(() => LocalFiles.OpenVerified(file.FullPath, FileShare.Read));
            mod.AssertReleased();
        }
        finally
        {
            Directory.Delete(units);
        }
    }

    [Fact]
    public void BoundsManifestSizeAndFileCountBeforeResolvingFiles()
    {
        using (var stream = File.OpenWrite(mod.Manifest))
            stream.SetLength(AdditiveManifest.MaxBytes + 1);
        Assert.Contains("MiB", Assert.Throws<InvalidDataException>(() => Preloader.DryRun(mod.Root)).Message);

        mod.Declare(Enumerable.Range(0, AdditiveManifest.MaxFiles + 1).Select(i => $"{i}.tma").ToArray());
        Assert.Contains("entries", Assert.Throws<InvalidDataException>(() => Preloader.DryRun(mod.Root)).Message);
    }

    public void Dispose() => mod.Dispose();
}
