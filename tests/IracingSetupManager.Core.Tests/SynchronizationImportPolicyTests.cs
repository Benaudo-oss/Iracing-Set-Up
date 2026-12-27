using IracingSetupManager.Infrastructure.Files.Import;
using IracingSetupManager.Infrastructure.Settings;
using IracingSetupManager.Core.Catalog;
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
    public void RecognizesPdsAsAnIndependentProvider()
    {
        var analyzer = new SetupMetadataAnalyzer();
        var metadata = analyzer.Analyze("PDS_BMWGT3_GTS_RoadAmerica_27S1_W2_Q.sto");

        Assert.Equal(SetupCatalog.PdsProviderName, metadata.Provider);
        Assert.Equal("GT3", metadata.Category);
        Assert.Equal(SetupCatalog.PdsProviderName, analyzer.Analyze("pds-27S1W2-GT Sprint-Road America.zip").Provider);
        Assert.NotEqual(SetupCatalog.PdsProviderName, analyzer.Analyze("NotPDS_BMWGT3_GTS_RoadAmerica_27S1_W2_Q.sto").Provider);
        Assert.True(SynchronizationImportPolicy.Allows(new(["PDS"], ["GT3"]), metadata));
        Assert.Equal("PDS", SetupCatalog.GetProviderFolderName(metadata.Provider));
        Assert.Equal("PDS", SetupCatalog.GetTeamFolderCode(metadata.Provider));
        Assert.True(SynchronizationImportPolicy.Allows(SynchronizationSelectionSettingsService.Default, metadata));
        Assert.False(SynchronizationImportPolicy.Allows(Gt3Only, metadata));
    }

    [Fact]
    public void RecognizesApexAndAppliesItsOwnProviderFilter()
    {
        var analyzer = new SetupMetadataAnalyzer();
        var metadata = analyzer.Analyze("APEX_BMWGT3_GTS_RoadAmerica_27S1_W2_Q.sto");

        Assert.Equal("Apex", metadata.Provider);
        Assert.Equal("BMW M4 GT3", metadata.Car);
        Assert.Equal("Road America", metadata.Track);
        Assert.Equal("2027 S1", metadata.Season);
        Assert.Equal(2, metadata.Week);
        Assert.Equal("Apex", analyzer.Analyze("apex-27S1W2-GTS-Road America.zip").Provider);
        Assert.NotEqual("Apex", analyzer.Analyze("NotApex_BMWGT3_GTS_RoadAmerica_27S1_W2_Q.sto").Provider);
        Assert.True(SynchronizationImportPolicy.Allows(SynchronizationSelectionSettingsService.Default, metadata));
        Assert.False(SynchronizationImportPolicy.Allows(new(["PDS"], ["GT3"]), metadata));
    }

    [Theory]
    [InlineData("PDS", SetupCatalog.PdsProviderName)]
    [InlineData("APEX", "Apex")]
    public void UsesGtsAsAGt3FallbackOnlyForPdsAndApex(string prefix, string provider)
    {
        var analyzer = new SetupMetadataAnalyzer();
        var metadata = analyzer.Analyze($"{prefix}_Audi_GTS_RoadAmerica_27S1_W2_Q.sto");

        Assert.Equal("GT3", metadata.Category);
        Assert.Equal("Audi R8 LMS EVO II GT3", metadata.Car);
        Assert.True(SynchronizationImportPolicy.Allows(new([provider], ["GT3"]), metadata));
        Assert.False(SynchronizationImportPolicy.Allows(Gt3Only, metadata));
        Assert.Equal("À identifier", analyzer.Analyze("VRS_Audi_GTS_RoadAmerica_27S1_W2_Q.sto").Category);
        Assert.Equal("À identifier", analyzer.Analyze($"{prefix}_Audi_GTSP_RoadAmerica_27S1_W2_Q.sto").Category);
        Assert.Equal("GTE", analyzer.Analyze($"{prefix}_911RSR_GTS_RoadAmerica_27S1_W2_Q.sto").Category);
        Assert.Equal("À identifier", analyzer.Analyze($"{prefix}_Audi_Ferrari_GTS_RoadAmerica_27S1_W2_Q.sto").Car);
        Assert.Equal("À identifier", analyzer.Analyze($"{prefix}_Ford_IMSA_PaulRicard_27S1_W2_Q.sto").Car);
    }

    [Fact]
    public void RejectsEveryKnownCategoryWhenNoneIsSelected()
    {
        var selection = new SynchronizationSelection(["HYMO"], []);
        var metadata = new SetupMetadata("HYMO", "GT3", "Voiture", "Circuit", null, "2026 S3", "Race");

        Assert.False(SynchronizationImportPolicy.Allows(selection, metadata));
    }
}
