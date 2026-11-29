using IracingSetupManager.Infrastructure.Files.Import;
using IracingSetupManager.Infrastructure.Settings;
using Xunit;

namespace IracingSetupManager.Core.Tests;

public sealed class SynchronizationImportPolicyTests
{
    private static readonly SynchronizationSelection Gt3Only =
        new(["HYMO", "VRS"], ["GT3"]);

    [Theory]
    [InlineData("HYMO", "GT3", true)]
    [InlineData("VRS", "GT3", true)]
    [InlineData("HYMO", "GTP", false)]
    [InlineData("HYMO", "GTE", false)]
    [InlineData("SRS", "GT3", false)]
    [InlineData("À identifier", "GT3", true)]
    [InlineData("HYMO", "À identifier", false)]
    [InlineData("HYMO", "", false)]
    public void AppliesSelectedProvidersAndCategories(string provider, string category, bool expected)
    {
        var metadata = new SetupMetadata(provider, category, "Voiture", "Circuit", null, "2026 S3", "Race");

        Assert.Equal(expected, SynchronizationImportPolicy.Allows(Gt3Only, metadata));
    }

    [Fact]
    public void RecognizesBare963OnlyAsAnExactGridAndGoAlias()
    {
        var analyzer = new SetupMetadataAnalyzer();
        var metadata = analyzer.Analyze("26S4-W12-GnG-Monza-963-R-WET.sto");
        Assert.Equal("Porsche 963 GTP", metadata.Car);
        Assert.Equal("GTP", metadata.Category);
        Assert.Equal(12, metadata.Week);
        Assert.True(SynchronizationImportPolicy.Allows(new(["Grid & Go"], ["GTP"]), metadata));
        Assert.False(SynchronizationImportPolicy.Allows(new(["Grid & Go"], ["GT3"]), metadata));
        Assert.NotEqual(metadata.Car, analyzer.Analyze("26S4-W12-VRS-Monza-963-R-WET.sto").Car);
        Assert.NotEqual(metadata.Car, analyzer.Analyze("26S4-W12-GnG-Monza-1963-R-WET.sto").Car);
    }

    [Fact]
    public void RejectsEveryKnownCategoryWhenNoneIsSelected()
    {
        var selection = new SynchronizationSelection(["HYMO"], []);
        var metadata = new SetupMetadata("HYMO", "GT3", "Voiture", "Circuit", null, "2026 S3", "Race");

        Assert.False(SynchronizationImportPolicy.Allows(selection, metadata));
    }
}
