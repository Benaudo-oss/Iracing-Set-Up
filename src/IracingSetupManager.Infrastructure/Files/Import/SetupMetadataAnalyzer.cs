using System.Text.RegularExpressions;
using IracingSetupManager.Core.Catalog;
using IracingSetupManager.Core.Setups;
using IracingSetupManager.Infrastructure.Database.Entities;

namespace IracingSetupManager.Infrastructure.Files.Import;

public sealed partial class SetupMetadataAnalyzer(
    TrackCatalogService? trackCatalog = null,
    RecognitionAliasService? recognitionAliases = null)
{
    private const string Unknown = "À identifier";
    private const string HuracanGt3 = "Lamborghini Huracán GT3 EVO";
    private const string TemerarioGt3 = "Lamborghini Temerario GT3";

    private static readonly string[] SetupTypes =
        ["Endurance", "Aggressive", "Qualifying", "Quali", "Sprint", "Race", "Wet", "Safe"];
    private static readonly IReadOnlyDictionary<string, (string Car, string Category)> Gt3Brands =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Acura"] = ("Acura NSX GT3 EVO 22", "GT3"),
            ["Aston"] = ("Aston Martin Vantage GT3 EVO", "GT3"),
            ["AstonMartin"] = ("Aston Martin Vantage GT3 EVO", "GT3"),
            ["Porsche"] = ("Porsche 911 GT3 R (992)", "GT3"),
            ["Ford"] = ("Ford Mustang GT3", "GT3"),
            ["Audi"] = ("Audi R8 LMS EVO II GT3", "GT3"),
            ["BMW"] = ("BMW M4 GT3", "GT3"),
            ["Chevrolet"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["Corvette"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["Ferrari"] = ("Ferrari 296 GT3", "GT3"),
            ["Lamborghini"] = (TemerarioGt3, "GT3"),
            ["Lambo"] = (TemerarioGt3, "GT3"),
            ["McLaren"] = ("McLaren 720S GT3 EVO", "GT3"),
            ["Mercedes"] = ("Mercedes-AMG GT3 2020", "GT3"),
            ["MercedesAMG"] = ("Mercedes-AMG GT3 2020", "GT3")
        };
    private static readonly IReadOnlyDictionary<string, (string Car, string Category)> Cars =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["acuransxevo22gt3"] = ("Acura NSX GT3 EVO 22", "GT3"),
            ["NSXGT3"] = ("Acura NSX GT3 EVO 22", "GT3"),
            ["NSX"] = ("Acura NSX GT3 EVO 22", "GT3"),
            ["amvantageevogt3"] = ("Aston Martin Vantage GT3 EVO", "GT3"),
            ["AMGT3"] = ("Aston Martin Vantage GT3 EVO", "GT3"),
            ["AMRGT3"] = ("Aston Martin Vantage GT3 EVO", "GT3"),
            ["VantageGT3"] = ("Aston Martin Vantage GT3 EVO", "GT3"),
            ["audir8gt3"] = ("Audi R8 LMS GT3", "GT3"),
            ["audir8lmsevo2gt3"] = ("Audi R8 LMS EVO II GT3", "GT3"),
            ["R8GT3"] = ("Audi R8 LMS EVO II GT3", "GT3"),
            ["R8EVOII"] = ("Audi R8 LMS EVO II GT3", "GT3"),
            ["bmwm4gt3"] = ("BMW M4 GT3", "GT3"),
            ["bmwz4gt3"] = ("BMW Z4 GT3", "GT3"),
            ["chevyvettez06rgt3"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["corvettez06gt3"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["CorvetteGT3"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["corvettez06rgt3"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["z06gt3"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["z06rgt3"] = ("Chevrolet Corvette Z06 GT3.R", "GT3"),
            ["ferrari296gt3"] = ("Ferrari 296 GT3", "GT3"),
            ["296GT3"] = ("Ferrari 296 GT3", "GT3"),
            ["ferrari488gt3"] = ("Ferrari 488 GT3", "GT3"),
            ["ferrarievogt3"] = ("Ferrari 488 GT3 Evo", "GT3"),
            ["fordgtgt3"] = ("Ford GT GT3", "GT3"),
            ["fordmustanggt3"] = ("Ford Mustang GT3", "GT3"),
            ["MustangGt3"] = ("Ford Mustang GT3", "GT3"),
            ["lamborghinievogt3"] = (HuracanGt3, "GT3"),
            ["lamborghinitemerariogt3"] = (TemerarioGt3, "GT3"),
            ["TemerarioGT3"] = (TemerarioGt3, "GT3"),
            ["Temerario"] = (TemerarioGt3, "GT3"),
            ["HuracanGt3"] = (HuracanGt3, "GT3"),
            ["HuracánGt3"] = (HuracanGt3, "GT3"),
            ["mclaren720sgt3"] = ("McLaren 720S GT3 EVO", "GT3"),
            ["mclarenmp4"] = ("McLaren MP4-12C GT3", "GT3"),
            ["mercedesamgevogt3"] = ("Mercedes-AMG GT3 2020", "GT3"),
            ["mercedesamggt3"] = ("Mercedes-AMG GT3", "GT3"),
            ["AMGGT3"] = ("Mercedes-AMG GT3 2020", "GT3"),
            ["MercGT3"] = ("Mercedes-AMG GT3 2020", "GT3"),
            ["MercedesGT3"] = ("Mercedes-AMG GT3 2020", "GT3"),
            ["porsche911rgt3"] = ("Porsche 911 GT3 R", "GT3"),
            ["porsche992rgt3"] = ("Porsche 911 GT3 R (992)", "GT3"),
            ["992GT3"] = ("Porsche 911 GT3 R (992)", "GT3"),
            ["992R"] = ("Porsche 911 GT3 R (992)", "GT3"),
            ["720SGT3"] = ("McLaren 720S GT3 EVO", "GT3"),
            ["720GT3"] = ("McLaren 720S GT3 EVO", "GT3"),
            ["M4GT3"] = ("BMW M4 GT3", "GT3"),

            ["amvantagegt4"] = ("Aston Martin Vantage GT4", "GT4"),
            ["AMRGT4"] = ("Aston Martin Vantage GT4", "GT4"),
            ["VantageGT4"] = ("Aston Martin Vantage GT4", "GT4"),
            ["bmwm4evogt4"] = ("BMW M4 G82 GT4", "GT4"),
            ["bmwm4gt4"] = ("BMW M4 G82 GT4", "GT4"),
            ["M4GT4"] = ("BMW M4 G82 GT4", "GT4"),
            ["fordmustanggt4"] = ("Ford Mustang GT4", "GT4"),
            ["MustangGT4"] = ("Ford Mustang GT4", "GT4"),
            ["mclaren570sgt4"] = ("McLaren 570S GT4", "GT4"),
            ["570SGT4"] = ("McLaren 570S GT4", "GT4"),
            ["570GT4"] = ("McLaren 570S GT4", "GT4"),
            ["mercedesamggt4"] = ("Mercedes-AMG GT4", "GT4"),
            ["AMGGT4"] = ("Mercedes-AMG GT4", "GT4"),
            ["MGT4"] = ("Mercedes-AMG GT4", "GT4"),
            ["MercGT4"] = ("Mercedes-AMG GT4", "GT4"),
            ["porsche718gt4"] = ("Porsche 718 Cayman GT4 Clubsport MR", "GT4"),
            ["718GT4"] = ("Porsche 718 Cayman GT4 Clubsport MR", "GT4"),

            ["bmwm8gte"] = ("BMW M8 GTE", "GTE"),
            ["M8GTE"] = ("BMW M8 GTE", "GTE"),
            ["M8"] = ("BMW M8 GTE", "GTE"),
            ["c8rvettegte"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["GTE_C8"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["C8GTE"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["corvettec8r"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["corvettec8rgte"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["CorvetteGTE"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["c8rgte"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["c8r"] = ("Chevrolet Corvette C8.R GTE", "GTE"),
            ["c6r"] = ("Chevrolet Corvette C6.R", "GT1"),
            ["corvettec6r"] = ("Chevrolet Corvette C6.R", "GT1"),
            ["c7vettedp"] = ("Chevrolet Corvette C7 Daytona Prototype", "DP"),
            ["corvettec7dp"] = ("Chevrolet Corvette C7 Daytona Prototype", "DP"),
            ["ferrari488gte"] = ("Ferrari 488 GTE", "GTE"),
            ["488GTE"] = ("Ferrari 488 GTE", "GTE"),
            ["FERRARIGTE"] = ("Ferrari 488 GTE", "GTE"),
            ["fordgt2017"] = ("Ford GTE", "GTE"),
            ["porsche991rsr"] = ("Porsche 911 RSR", "GTE"),
            ["911RSR"] = ("Porsche 911 RSR", "GTE"),
            ["RSRGTE"] = ("Porsche 911 RSR", "GTE"),

            ["dallarap217"] = ("Dallara P217", "LMP2"),
            ["hpdarx01c"] = ("HPD ARX-01c", "LMP2"),
            ["ligierjsp320"] = ("Ligier JS P320", "LMP3"),
            ["ligierp320"] = ("Ligier JS P320", "LMP3"),
            ["jsp320"] = ("Ligier JS P320", "LMP3"),

            ["acuraarx06gtp"] = ("Acura ARX-06 GTP", "GTP"),
            ["amvalkyriegtp"] = ("Aston Martin Valkyrie AMR-LMH", "GTP"),
            ["Valkyrie"] = ("Aston Martin Valkyrie AMR-LMH", "GTP"),
            ["ValkyrieGTP"] = ("Aston Martin Valkyrie AMR-LMH", "GTP"),
            ["AMRLMH"] = ("Aston Martin Valkyrie AMR-LMH", "GTP"),
            ["AstonValkyrie"] = ("Aston Martin Valkyrie AMR-LMH", "GTP"),
            ["Valk"] = ("Aston Martin Valkyrie AMR-LMH", "GTP"),
            ["bmwlmdh"] = ("BMW M Hybrid V8", "GTP"),
            ["cadillacvseriesrgtp"] = ("Cadillac V-Series.R GTP", "GTP"),
            ["cadillacvseriesgtp"] = ("Cadillac V-Series.R GTP", "GTP"),
            ["Caddy"] = ("Cadillac V-Series.R GTP", "GTP"),
            ["ferrari499p"] = ("Ferrari 499P", "GTP"),
            ["499GTP"] = ("Ferrari 499P", "GTP"),
            ["499P"] = ("Ferrari 499P", "GTP"),
            ["nissangtpzxt"] = ("Nissan GTP ZX-T", "GTP"),
            ["porsche963gtp"] = ("Porsche 963 GTP", "GTP"),
            ["963GTP"] = ("Porsche 963 GTP", "GTP"),
            ["ARX"] = ("Acura ARX-06 GTP", "GTP"),
            ["ARX06"] = ("Acura ARX-06 GTP", "GTP"),
            ["ARXGTP"] = ("Acura ARX-06 GTP", "GTP"),
            ["BMWGTP"] = ("BMW M Hybrid V8", "GTP"),

            ["porsche911cup"] = ("Porsche 911 GT3 Cup", "PCUP"),
            ["porsche992cup"] = ("Porsche 911 GT3 Cup (992)", "PCUP"),
            ["992Cup"] = ("Porsche 911 GT3 Cup (992)", "PCUP"),
            ["992GT3Cup"] = ("Porsche 911 GT3 Cup (992)", "PCUP"),
            ["992RCup"] = ("Porsche 911 GT3 Cup (992)", "PCUP"),
            ["porsche9922cup"] = ("Porsche 911 Cup (992.2)", "PCUP"),
            ["992.2Cup"] = ("Porsche 911 Cup (992.2)", "PCUP"),
            ["9922Cup"] = ("Porsche 911 Cup (992.2)", "PCUP"),
            ["PC992.2"] = ("Porsche 911 Cup (992.2)", "PCUP"),
            ["PCUP"] = ("Porsche 911 Cup (992.2)", "PCUP"),
            ["hyundaielantracn7"] = ("Hyundai Elantra N TCR", "TCR"),
            ["Elantra"] = ("Hyundai Elantra N TCR", "TCR"),
            ["caterham caterham420r"] = ("Caterham 420R", "CATERHAM"),
            ["Caterham420R"] = ("Caterham 420R", "CATERHAM"),
            ["mx5 mx52016"] = ("Global Mazda MX-5 Cup", "TCR"),
            ["Mx5"] = ("Global Mazda MX-5 Cup", "TCR"),
            ["toyotagr86"] = ("Toyota GR86", "TCR"),
            ["GR86"] = ("Toyota GR86", "TCR"),
            ["bmwm2g87"] = ("BMW M2 Racing (G87)", "TCR"),
            ["M2G87"] = ("BMW M2 Racing (G87)", "TCR"),
            ["M2Racing"] = ("BMW M2 Racing (G87)", "TCR"),
            ["dallaraf3"] = ("Dallara F3", "MONOPLACE"),
            ["F3"] = ("Dallara F3", "MONOPLACE"),
            ["superformulalights324"] = ("Super Formula Lights", "MONOPLACE"),
            ["SuperFormulaLights"] = ("Super Formula Lights", "MONOPLACE"),
            ["SFL"] = ("Super Formula Lights", "MONOPLACE"),
            ["superformulasf23 honda"] = ("Super Formula SF23 - Honda", "MONOPLACE"),
            ["SF23Honda"] = ("Super Formula SF23 - Honda", "MONOPLACE"),
            ["HondaSF23"] = ("Super Formula SF23 - Honda", "MONOPLACE"),
            ["superformulasf23 toyota"] = ("Super Formula SF23 - Toyota", "MONOPLACE"),
            ["SF23Toyota"] = ("Super Formula SF23 - Toyota", "MONOPLACE"),
            ["ToyotaSF23"] = ("Super Formula SF23 - Toyota", "MONOPLACE")
        };

    private static readonly IReadOnlyDictionary<string, string> LegacyCarNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Acura NSX GT3 Evo 22"] = "Acura NSX GT3 EVO 22",
            ["Aston Martin Vantage GT3 Evo"] = "Aston Martin Vantage GT3 EVO",
            ["Audi R8 LMS Evo II GT3"] = "Audi R8 LMS EVO II GT3",
            ["Lamborghini Huracán GT3 Evo"] = "Lamborghini Huracán GT3 EVO",
            ["McLaren 720S GT3"] = "McLaren 720S GT3 EVO",
            ["Mercedes-AMG GT3 Evo"] = "Mercedes-AMG GT3 2020",
            ["BMW M4 GT4 Evo"] = "BMW M4 G82 GT4",
            ["Porsche 718 Cayman GT4 Clubsport"] = "Porsche 718 Cayman GT4 Clubsport MR",
            ["Ford GT GTE"] = "Ford GTE",
            ["Acura ARX-06"] = "Acura ARX-06 GTP",
            ["Cadillac V-Series.R"] = "Cadillac V-Series.R GTP",
            ["Porsche 963"] = "Porsche 963 GTP",
            ["Porsche 911 GT3 Cup (992) Gen 2"] = "Porsche 911 Cup (992.2)"
        };

    public static string? ResolveIracingFolderName(string car, IEnumerable<string> availableFolderNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(car);
        ArgumentNullException.ThrowIfNull(availableFolderNames);

        var folders = availableFolderNames.ToList();
        var canonicalCar = LegacyCarNames.GetValueOrDefault(car, car);
        var catalogCar = SetupCatalog.Cars.FirstOrDefault(item =>
            item.DisplayName.Equals(canonicalCar, StringComparison.OrdinalIgnoreCase));
        var aliases = Cars
            .Where(item => item.Value.Car.Equals(canonicalCar, StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Key)
            .ToList();
        if (catalogCar is not null && !aliases.Contains(catalogCar.IracingFolder, StringComparer.OrdinalIgnoreCase))
            aliases.Insert(0, catalogCar.IracingFolder);
        foreach (var alias in aliases)
        {
            var existing = folders.FirstOrDefault(folder => folder.Equals(alias, StringComparison.OrdinalIgnoreCase));
            if (existing is not null) return existing;
        }

        return catalogCar?.IracingFolder
            ?? aliases.FirstOrDefault(alias => alias.All(character => char.IsLetterOrDigit(character)));
    }

    public static string? ResolveKnownTrackName(string alias)
    {
        var resolved = Tracks.GetValueOrDefault(alias) ??
            Tracks.FirstOrDefault(item =>
                NormalizeAlias(item.Key).Equals(NormalizeAlias(alias), StringComparison.OrdinalIgnoreCase)).Value;
        return string.IsNullOrWhiteSpace(resolved) ? null : SetupCatalog.CanonicalizeTrack(resolved);
    }

    private static readonly IReadOnlyDictionary<string, string> Tracks =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LeMans"] = "Le Mans",
            ["CircuitDes24HeuresDuMans"] = "Le Mans",
            ["Fuji"] = "Fuji",
            ["Monza"] = "Monza",
            ["RoAmerica"] = "Road America",
            ["RoadAm"] = "Road America",
            ["RdAmerica"] = "Road America",
            ["RAmerica"] = "Road America",
            ["RoadAmerica"] = "Road America",
            ["RoAtlanta"] = "Road Atlanta",
            ["RdAtlanta"] = "Road Atlanta",
            ["RAtlanta"] = "Road Atlanta",
            ["RoadAtlanta"] = "Road Atlanta",
            ["RBRing"] = "Red Bull Ring",
            ["RBR"] = "Red Bull Ring",
            ["RedBullRing"] = "Red Bull Ring",
            ["Spielberg"] = "Red Bull Ring",
            ["A1Ring"] = "Red Bull Ring",
            ["Detroit"] = "Detroit Belle Isle",
            ["BelleIsle"] = "Detroit Belle Isle",
            ["Donington"] = "Donington Park",
            ["Donnington"] = "Donington Park",
            ["DoningtonNTL"] = "Donington Park",
            ["DonningtonNTL"] = "Donington Park",
            ["Thruxton"] = "Thruxton Circuit",
            ["Zandvoort"] = "Zandvoort",
            ["Suzuka"] = "Suzuka",
            ["Nurburgring"] = "Nürburgring",
            ["Nuerburgring"] = "Nürburgring",
            ["Nurb"] = "Nürburgring",
            ["Nuerb"] = "Nürburgring",
            ["NurbCombined"] = "Nürburgring Combined",
            ["NuerbCombined"] = "Nürburgring Combined",
            ["NurbConbined"] = "Nürburgring Combined",
            ["NuerbConbined"] = "Nürburgring Combined",
            ["Nordschleife"] = "Nürburgring Nordschleife",
            ["Nords"] = "Nürburgring Nordschleife",
            ["COTA"] = "Circuit of the Americas",
            ["CircuitOfTheAmericas"] = "Circuit of the Americas",
            ["Interlagos"] = "Interlagos",
            ["Montreal"] = "Circuit Gilles-Villeneuve",
            ["GillesVilleneuve"] = "Circuit Gilles-Villeneuve",
            ["LongBeach"] = "Long Beach",
            ["BrandsHatch"] = "Brands Hatch",
            ["PhillipIsland"] = "Phillip Island",
            ["MidOhio"] = "Mid-Ohio",
            ["Sonoma"] = "Sonoma Raceway",
            ["Indianapolis"] = "Indianapolis",
            ["Indy"] = "Indianapolis",
            ["Hungaroring"] = "Hungaroring",
            ["Jerez"] = "Jerez",
            ["Aragon"] = "MotorLand Aragón",
            ["Mugello"] = "Mugello",
            ["Portimao"] = "Algarve International Circuit",
            ["Algarve"] = "Algarve International Circuit",
            ["Zolder"] = "Zolder",
            ["Knockhill"] = "Knockhill",
            ["Navarra"] = "Navarra",
            ["Sachsenring"] = "Sachsenring",
            ["WillowSprings"] = "Willow Springs",
            ["Winton"] = "Winton",
            ["Sandown"] = "Sandown",
            ["Barber"] = "Barber Motorsports Park",
            ["Barcelona"] = "Circuit de Barcelona-Catalunya",
            ["Catalunya"] = "Circuit de Barcelona-Catalunya",
            ["Catalonia"] = "Circuit de Barcelona-Catalunya",
            ["Bathurst"] = "Mount Panorama Circuit",
            ["Bathrust"] = "Mount Panorama Circuit",
            ["MountPanorama"] = "Mount Panorama Circuit",
            ["MtPanorama"] = "Mount Panorama Circuit",
            ["Cadwell"] = "Cadwell Park",
            ["CadwellPark"] = "Cadwell Park",
            ["Chicago"] = "Chicago Street Course",
            ["ChicagoStreet"] = "Chicago Street Course",
            ["Daytona"] = "Daytona International Speedway",
            ["Hockenheim"] = "Hockenheimring",
            ["Hockenheimring"] = "Hockenheimring",
            ["Imola"] = "Autodromo Internazionale Enzo e Dino Ferrari",
            ["LagunaSeca"] = "WeatherTech Raceway Laguna Seca",
            ["Laguna"] = "WeatherTech Raceway Laguna Seca",
            ["Ledenon"] = "Circuit de Lédenon",
            ["Ledénon"] = "Circuit de Lédenon",
            ["LimeRock"] = "Lime Rock Park",
            ["MagnyCours"] = "Circuit de Nevers Magny-Cours",
            ["Magny"] = "Circuit de Nevers Magny-Cours",
            ["Miami"] = "Miami International Autodrome",
            ["Misano"] = "Misano World Circuit Marco Simoncelli",
            ["Motegi"] = "Mobility Resort Motegi",
            ["TwinRing"] = "Mobility Resort Motegi",
            ["Okayama"] = "Okayama International Circuit",
            ["Oran"] = "Oran Park Raceway",
            ["OranPark"] = "Oran Park Raceway",
            ["Oschersleben"] = "Motorsport Arena Oschersleben",
            ["Oulton"] = "Oulton Park Circuit",
            ["OultonPark"] = "Oulton Park Circuit",
            ["OultenPark"] = "Oulton Park Circuit",
            ["Rudskogen"] = "Rudskogen Motorsenter",
            ["Sebring"] = "Sebring International Raceway",
            ["Silverstone"] = "Silverstone Circuit",
            ["Snetterton"] = "Snetterton Circuit",
            ["Spa"] = "Spa-Francorchamps",
            ["SpaFrancorchamps"] = "Spa-Francorchamps",
            ["SummitPoint"] = "Summit Point Motorsports Park",
            ["Summit"] = "Summit Point Motorsports Park",
            ["Tsukuba"] = "Tsukuba Circuit",
            ["VIR"] = "Virginia International Raceway",
            ["Virginia"] = "Virginia International Raceway",
            ["Willow"] = "Willow Springs",
            ["Zhejiang"] = "Zhejiang International Circuit",
            ["Glen"] = "Watkins Glen",
            ["Watkins"] = "Watkins Glen",
            ["WatkinsGlen"] = "Watkins Glen",
            ["Mexico"] = "Mexique",
            ["StPete"] = "Saint-Pétersbourg",
            ["Petersburg"] = "Saint-Pétersbourg",
            ["Adelaide"] = "Adelaide",
            ["TheBend"] = "The Bend",
            ["Mosport"] = "Canadian Tire Motorsport Park",
            ["PortlandInternationalRaceway"] = "Portland International Raceway",
            ["PaulRicard"] = "Circuit Paul Ricard",
            ["PaulRichard"] = "Circuit Paul Ricard",
            ["LeCastellet"] = "Circuit Paul Ricard",
            ["WinchesterSpeedway"] = "Winchester Speedway"
        };

    // These aliases are deliberately excluded from embedded and fuzzy matching.
    private static readonly IReadOnlyDictionary<string, string> ExactTrackAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["RATL"] = "Road Atlanta",
            ["RAMER"] = "Road America",
            ["BendGT"] = "The Bend",
            ["Canadian"] = "Canadian Tire Motorsport Park",
            ["Portland"] = "Portland International Raceway",
            ["Winchester"] = "Winchester Speedway",
            ["Bugatti"] = "Le Mans",
            ["BugattiCircuit"] = "Le Mans",
            ["CircuitBugatti"] = "Le Mans",
            ["LeMansBugatti"] = "Le Mans"
        };

    public static IReadOnlyList<string> KnownTrackNames { get; } = Tracks.Values
        .Select(SetupCatalog.CanonicalizeTrack)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.CurrentCultureIgnoreCase)
        .ToArray();

    public SetupMetadata Analyze(string filePath, SetupMetadata? defaults = null, SetupMetadata? archiveContext = null) =>
        Analyze(filePath, defaults, archiveContext, null);

    internal sealed record ProviderDirectory(string Provider, string? Car, string? Category, string? Track, string? Configuration);

    internal static ProviderDirectory? ReadProviderDirectory(string filePath, string? root, string? provider)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(provider)) return null;
        var relative = Path.GetRelativePath(root, filePath);
        if (Path.IsPathRooted(relative) || relative == ".." ||
            relative.StartsWith("../", StringComparison.Ordinal) || relative.StartsWith(@"..\", StringComparison.Ordinal))
            return null;

        string? car = null, category = null, track = null, configuration = null;
        var directory = Path.GetDirectoryName(relative) ?? "";
        foreach (var folder in directory.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries).Reverse())
        {
            if (car is null && SetupCatalog.Cars.FirstOrDefault(item =>
                item.DisplayName.Equals(folder, StringComparison.OrdinalIgnoreCase) ||
                item.IracingFolder.Equals(folder, StringComparison.OrdinalIgnoreCase)) is { } definition)
            {
                car = definition.DisplayName;
                category = definition.Category;
                continue;
            }
            if (track is not null) continue;

            var trackCandidate = ExactTrackAliases.GetValueOrDefault(folder)
                ?? Tracks.GetValueOrDefault(folder) ?? folder;
            var canonical = SetupCatalog.CanonicalizeTrack(trackCandidate);
            if (!KnownTrackNames.Contains(canonical, StringComparer.OrdinalIgnoreCase)) continue;
            track = canonical;
            configuration = track.Equals("Nürburgring Combined", StringComparison.OrdinalIgnoreCase) ? "Combined"
                : IsLeMans(track) && HasBugattiMarker(folder) ? "Bugatti Circuit" : null;
        }

        return new ProviderDirectory(SetupCatalog.CanonicalizeProvider(provider), car, category, track, configuration);
    }

    internal SetupMetadata Analyze(string filePath, SetupMetadata? defaults, SetupMetadata? archiveContext,
        ProviderDirectory? directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var fileName = Path.GetFileNameWithoutExtension(filePath);
        var fileTokens = Tokenize(fileName);
        var namePath = directory is null ? filePath : Path.GetFileName(filePath);
        var tokens = Tokenize(namePath);
        var trackTitanFolders = GetTrackTitanFolders(filePath, out var trackTitanCar);

        var provider = directory?.Provider ?? SetupCatalog.CanonicalizeProvider(
            FindProvider(fileTokens) ?? EmptyAsNull(defaults?.Provider)
            ?? FindGridAndGoFolder(filePath) ?? FindProvider(tokens) ?? Unknown);
        var learnedCar = recognitionAliases?.Find(RecognitionAliasKind.Car, fileName);
        var learnedCarDefinition = SetupCatalog.Cars.FirstOrDefault(item =>
            item.DisplayName.Equals(learnedCar, StringComparison.OrdinalIgnoreCase));
        var explicitCar = FindExplicitCar(fileName, tokens);
        var carMatch = learnedCarDefinition is not null
            ? (Car: learnedCarDefinition.DisplayName, Category: learnedCarDefinition.Category)
            : directory?.Car is { } directoryCar
                ? (Car: directoryCar, Category: directory.Category)
                : trackTitanCar is not null
                    ? (Car: trackTitanCar.DisplayName, Category: trackTitanCar.Category)
                    : explicitCar.Car is not null ? explicitCar : FindCarByBrand(fileName, tokens, provider);
        var detectedCategory = carMatch.Category ?? FindCategory(namePath, tokens);
        var usesGt3BrandAliases = provider is SetupCatalog.PdsProviderName or "Apex";
        if (detectedCategory is null && usesGt3BrandAliases &&
            fileTokens.Contains("GTS", StringComparer.OrdinalIgnoreCase))
            detectedCategory = "GT3";
        var category = detectedCategory ?? EmptyAsNull(archiveContext?.Category) ?? defaults?.Category ?? Unknown;
        var archiveCar = category.Equals(archiveContext?.Category, StringComparison.OrdinalIgnoreCase)
            ? EmptyAsNull(archiveContext?.Car) : null;
        var setupType = FindSetupType(tokens) ?? defaults?.SetupType ?? Unknown;
        var car = carMatch.Car
            ?? archiveCar
            ?? EmptyAsNull(defaults?.Car)
            ?? (usesGt3BrandAliases && category.Equals("GT3", StringComparison.OrdinalIgnoreCase)
                ? FindUniqueGt3Brand(fileTokens) : null)
            ?? FindGoSetupsGt3Brand(filePath, provider, category)
            ?? InferOnlyCarForCategory(category)
            ?? Unknown;
        // A new generic alias must not reinterpret a Huracán already recorded in the library.
        if (car == TemerarioGt3 && explicitCar.Car is null && learnedCarDefinition is null &&
            directory?.Car is null && trackTitanCar is null &&
            string.Equals(defaults?.Car, HuracanGt3, StringComparison.OrdinalIgnoreCase))
            car = HuracanGt3;
        var trackTitanTrack = FindTrackTitanTrack(trackTitanFolders);
        var catalogTrack = trackCatalog?.Find(namePath);
        var learnedTrack = recognitionAliases?.Find(RecognitionAliasKind.Track, fileName);
        var track = trackTitanTrack ?? learnedTrack ?? directory?.Track
            ?? FindTrack(namePath, tokens)
            ?? catalogTrack?.TrackName ?? EmptyAsNull(defaults?.Track) ?? Unknown;
        track = SetupCatalog.CanonicalizeTrack(track);
        var seasonMatch = tokens.Select(token => SeasonRegex().Match(token))
            .FirstOrDefault(match => match.Success);
        var season = FindTrackTitanSeason(trackTitanFolders)
            ?? (seasonMatch is not null
                ? $"{NormalizeYear(seasonMatch.Groups["year"].Value)} S{seasonMatch.Groups["season"].Value}"
                : defaults?.Season);
        var detectedWeek = FindTrackTitanWeek(trackTitanFolders) ?? FindWeek(filePath);
        var weekFallback = archiveContext is { EffectiveWeekKind: not SetupWeekKind.Unknown } ? archiveContext : defaults;
        var week = detectedWeek is { } knownWeek ? knownWeek.Number : weekFallback?.Week;
        var weekKind = detectedWeek?.Kind ?? weekFallback?.EffectiveWeekKind ?? SetupWeekKind.Unknown;

        var trackConfiguration = FindTrackTitanConfiguration(trackTitanFolders, track);
        trackConfiguration ??= directory?.Track is not null && learnedTrack is null
            ? directory.Configuration ?? FindTrackConfiguration(namePath, tokens, track)
            : FindTrackConfiguration(namePath, tokens, track) ?? catalogTrack?.Configuration ?? defaults?.TrackConfiguration;

        var directoryFields = directory is null ? ProviderDirectoryFields.None : ProviderDirectoryFields.Provider;
        if (directory?.Car is not null || trackTitanCar is not null) directoryFields |= ProviderDirectoryFields.Car;
        if (directory?.Track is not null) directoryFields |= ProviderDirectoryFields.Track;
        var conflict = learnedCarDefinition is null && directory?.Car is not null && explicitCar.Car is not null &&
            !directory.Car.Equals(explicitCar.Car, StringComparison.OrdinalIgnoreCase)
            ? $"Voiture différente : dossier « {directory.Car} », nom du fichier « {explicitCar.Car} »."
            : null;

        return new SetupMetadata(
            provider,
            category,
            car,
            track,
            trackConfiguration,
            season,
            setupType.Equals("Quali", StringComparison.OrdinalIgnoreCase) ? "Qualifying" : setupType,
            week,
            weekKind,
            directoryFields,
            conflict);
    }

    private static DetectedWeek? FindWeek(string filePath)
    {
        if (WeekNecRegex().IsMatch(filePath)) return new DetectedWeek(null, SetupWeekKind.Nec);
        var match = WeekRegex().Match(filePath);
        return match.Success && int.TryParse(match.Groups["week"].Value, out var week)
            ? new DetectedWeek(week, SetupWeekKind.Numeric)
            : null;
    }

    private static IReadOnlyList<string> GetTrackTitanFolders(string filePath, out CarDefinition? car)
    {
        car = null;
        var directory = Path.GetDirectoryName(filePath);
        if (string.IsNullOrWhiteSpace(directory)) return [];

        var folders = directory.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var trackTitanIndex = Array.FindIndex(folders, folder =>
            folder.Equals("Track Titan", StringComparison.OrdinalIgnoreCase));
        if (trackTitanIndex >= 3 &&
            folders[trackTitanIndex - 3].Equals("iRacing", StringComparison.OrdinalIgnoreCase) &&
            folders[trackTitanIndex - 2].Equals("setups", StringComparison.OrdinalIgnoreCase))
        {
            car = SetupCatalog.Cars.FirstOrDefault(item =>
                item.IracingFolder.Equals(folders[trackTitanIndex - 1], StringComparison.OrdinalIgnoreCase));
        }
        return trackTitanIndex < 0 ? [] : folders.Skip(trackTitanIndex + 1).ToArray();
    }

    private static string? FindTrackTitanSeason(IReadOnlyList<string> folders)
    {
        if (folders.Count == 0) return null;

        string? year = null;
        string? seasonNumber = null;
        foreach (var folder in folders)
        {
            var combined = SeasonRegex().Match(folder);
            if (combined.Success)
                return $"{NormalizeYear(combined.Groups["year"].Value)} S{combined.Groups["season"].Value}";

            if (year is null && YearFolderRegex().IsMatch(folder))
                year = folder;

            var season = SeasonFolderRegex().Match(folder);
            if (season.Success)
                seasonNumber = season.Groups["season"].Value;

            if (year is not null && seasonNumber is not null)
                return $"{year} S{seasonNumber}";
        }

        return null;
    }

    private static DetectedWeek? FindTrackTitanWeek(IReadOnlyList<string> folders)
    {
        foreach (var folder in folders)
        {
            if (WeekNecFolderRegex().IsMatch(folder)) return new DetectedWeek(null, SetupWeekKind.Nec);
            var match = WeekFolderRegex().Match(folder);
            if (match.Success && int.TryParse(match.Groups["week"].Value, out var week))
                return new DetectedWeek(week, SetupWeekKind.Numeric);
        }

        return null;
    }

    private string? FindTrackTitanTrack(IReadOnlyList<string> folders)
    {
        foreach (var folder in folders)
        {
            if (YearFolderRegex().IsMatch(folder) ||
                SeasonFolderRegex().IsMatch(folder) ||
                SeasonRegex().IsMatch(folder) ||
                WeekFolderRegex().IsMatch(folder) ||
                WeekNecFolderRegex().IsMatch(folder))
                continue;

            var track = recognitionAliases?.Find(RecognitionAliasKind.Track, folder)
                ?? FindTrack(folder, Tokenize(folder))
                ?? trackCatalog?.Find(folder)?.TrackName;
            if (!string.IsNullOrWhiteSpace(track)) return track;
        }

        return null;
    }

    private string? FindTrackTitanConfiguration(IReadOnlyList<string> folders, string track)
    {
        if (IsLeMans(track) && folders.Any(HasBugattiMarker)) return "Bugatti Circuit";

        foreach (var folder in folders)
        {
            var parts = folder.Split(" - ", 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[1])) continue;

            var folderTrack = recognitionAliases?.Find(RecognitionAliasKind.Track, parts[0])
                ?? FindTrack(parts[0], Tokenize(parts[0]))
                ?? trackCatalog?.Find(parts[0])?.TrackName;
            if (folderTrack is not null && SetupCatalog.CanonicalizeTrack(folderTrack)
                    .Equals(track, StringComparison.OrdinalIgnoreCase))
                return parts[1];
        }

        return null;
    }

    private static IReadOnlyList<string> Tokenize(string path) =>
        path.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, '_', '-', '.', ' '],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static (string? Car, string? Category) FindExplicitCar(
        string fileName, IReadOnlyList<string> tokens)
    {
        var normalizedName = NormalizeAlias(fileName);
        var aliasMatch = Cars
            .Select(item => new { Alias = NormalizeAlias(item.Key), item.Value })
            .Where(item => item.Alias.Length >= 4 && normalizedName.Contains(item.Alias, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.Alias.Length)
            .FirstOrDefault();
        if (aliasMatch is not null)
        {
            // The short 992 aliases must not hide an explicit Cup marker in the filename.
            if ((aliasMatch.Alias.Equals("992GT3", StringComparison.OrdinalIgnoreCase) ||
                 aliasMatch.Alias.Equals("992R", StringComparison.OrdinalIgnoreCase)) &&
                (normalizedName.Contains("992Cup", StringComparison.OrdinalIgnoreCase) ||
                 Tokenize(fileName).Any(token => token.Equals("Cup", StringComparison.OrdinalIgnoreCase) ||
                                                 token.Equals("PCUP", StringComparison.OrdinalIgnoreCase))))
                return Cars["992Cup"];
            return aliasMatch.Value;
        }

        return tokens.Select(token => Cars.GetValueOrDefault(token)).FirstOrDefault(match => match.Car is not null);
    }

    private static (string? Car, string? Category) FindCarByBrand(string fileName, IReadOnlyList<string> tokens, string provider)
    {
        if (provider.Equals("Grid & Go", StringComparison.OrdinalIgnoreCase) && tokens.Contains("963", StringComparer.Ordinal))
            return ("Porsche 963 GTP", "GTP");

        var normalizedName = NormalizeAlias(fileName);
        if (tokens.Contains("LGT3", StringComparer.OrdinalIgnoreCase) ||
            normalizedName.Contains("lambogt3", StringComparison.Ordinal) ||
            normalizedName.Contains("lamborghinigt3", StringComparison.Ordinal))
            return (TemerarioGt3, "GT3");

        var category = SetupCatalog.Categories
            .OrderByDescending(value => value.Length)
            .FirstOrDefault(value => normalizedName.Contains(NormalizeAlias(value), StringComparison.OrdinalIgnoreCase));
        if ((category == "TCR" || tokens.Contains("PCC", StringComparer.OrdinalIgnoreCase)) &&
            Tokenize(fileName).Contains("M2", StringComparer.OrdinalIgnoreCase) &&
            !NormalizeAlias(fileName).Contains("m2cs", StringComparison.Ordinal))
            return Cars["bmwm2g87"];

        if (tokens.Contains("SF23", StringComparer.OrdinalIgnoreCase))
            return (SetupCatalog.SharedSf23Name, "MONOPLACE");

        if (tokens.Contains("PCC", StringComparer.OrdinalIgnoreCase) ||
            category is "TCR" or "CATERHAM" or "MONOPLACE")
            return (null, null);
        if (category is null) return FindGngGt3Brand(tokens, provider);

        var catalogMatches = SetupCatalog.Cars
            .Where(car => car.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
            .Where(car =>
            {
                var manufacturer = car.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
                return NormalizeAlias(manufacturer).Length >= 3 &&
                       normalizedName.Contains(NormalizeAlias(manufacturer), StringComparison.OrdinalIgnoreCase);
            })
            .ToList();

        var catalogMatch = catalogMatches.Count == 1
            ? (catalogMatches[0].DisplayName, catalogMatches[0].Category)
            : (null, null);
        return catalogMatch.Item1 is not null ? catalogMatch : FindGngGt3Brand(tokens, provider);
    }

    private static (string? Car, string? Category) FindGngGt3Brand(
        IReadOnlyList<string> tokens,
        string provider)
    {
        if (!provider.Equals("Grid & Go", StringComparison.OrdinalIgnoreCase)) return (null, null);

        return tokens
            .Select(token => Gt3Brands.GetValueOrDefault(token))
            .FirstOrDefault(match => match.Car is not null);
    }

    private static string? FindGoSetupsGt3Brand(string filePath, string provider, string category)
    {
        if (!provider.Equals("GO Setups", StringComparison.OrdinalIgnoreCase) ||
            !category.Equals("GT3", StringComparison.OrdinalIgnoreCase))
            return null;

        return FindUniqueGt3Brand(Tokenize(Path.GetFileNameWithoutExtension(filePath))
            .Select(token => token.ToUpperInvariant() switch
            {
                "PORK" => "Porsche",
                "MACA" => "McLaren",
                _ => token
            }));
    }

    private static string? FindUniqueGt3Brand(IEnumerable<string> tokens)
    {
        var matches = tokens
            .Select(token => Gt3Brands.GetValueOrDefault(token).Car)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(2)
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static string? FindCategory(string filePath, IReadOnlyList<string> tokens)
    {
        var exact = FindKnown(tokens, SetupCatalog.Categories);
        if (exact is not null) return exact;
        if (tokens.Contains("SF23", StringComparer.OrdinalIgnoreCase)) return "MONOPLACE";
        if (tokens.Contains("PCC", StringComparer.OrdinalIgnoreCase)) return "TCR";

        var normalizedName = NormalizeAlias(Path.GetFileNameWithoutExtension(filePath));
        return SetupCatalog.Categories
            .OrderByDescending(category => category.Length)
            .FirstOrDefault(category =>
                normalizedName.Contains(NormalizeAlias(category), StringComparison.OrdinalIgnoreCase));
    }

    private static string? InferOnlyCarForCategory(string category)
    {
        if (category.Equals(Unknown, StringComparison.OrdinalIgnoreCase) ||
            category.Equals("TCR", StringComparison.OrdinalIgnoreCase) ||
            category.Equals("CATERHAM", StringComparison.OrdinalIgnoreCase)) return null;

        var matches = SetupCatalog.Cars
            .Where(car => car.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();
        return matches.Length == 1 ? matches[0].DisplayName : null;
    }

    private static string? FindTrack(string filePath, IReadOnlyList<string> tokens)
    {
        var exact = tokens.Select(token => ExactTrackAliases.GetValueOrDefault(token) ?? Tracks.GetValueOrDefault(token))
            .FirstOrDefault(value => value is not null);
        if (exact is not null) return exact;

        var normalizedName = NormalizeAlias(Path.GetFileNameWithoutExtension(filePath));
        var embedded = Tracks
            .Select(item => new { Alias = NormalizeAlias(item.Key), item.Value })
            .Where(item => item.Alias.Length >= 4 && normalizedName.Contains(item.Alias, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.Alias.Length)
            .Select(item => item.Value)
            .FirstOrDefault();
        if (embedded is not null) return embedded;

        return tokens
            .Select(token => new { Token = NormalizeAlias(token), Match = FindClosestTrackAlias(token) })
            .Where(item => item.Match is not null)
            .OrderByDescending(item => item.Token.Length)
            .Select(item => item.Match)
            .FirstOrDefault();
    }

    private static string? FindClosestTrackAlias(string token)
    {
        var normalizedToken = NormalizeAlias(token);
        if (normalizedToken.Length < 6) return null;

        return Tracks
            .Select(item => new
            {
                Alias = NormalizeAlias(item.Key),
                item.Value,
                Distance = EditDistance(normalizedToken, NormalizeAlias(item.Key))
            })
            .Where(item => item.Alias.Length >= 6 &&
                           item.Distance <= (Math.Max(item.Alias.Length, normalizedToken.Length) >= 10 ? 2 : 1))
            .OrderBy(item => item.Distance)
            .ThenByDescending(item => item.Alias.Length)
            .Select(item => item.Value)
            .FirstOrDefault();
    }

    private static int EditDistance(string left, string right)
    {
        var previous = Enumerable.Range(0, right.Length + 1).ToArray();
        for (var i = 1; i <= left.Length; i++)
        {
            var current = new int[right.Length + 1];
            current[0] = i;
            for (var j = 1; j <= right.Length; j++)
            {
                var substitution = previous[j - 1] + (left[i - 1] == right[j - 1] ? 0 : 1);
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), substitution);
            }
            previous = current;
        }
        return previous[right.Length];
    }

    private static string? FindTrackConfiguration(
        string filePath,
        IReadOnlyList<string> tokens,
        string track)
    {
        if (IsLeMans(track) && HasBugattiMarker(Path.GetFileNameWithoutExtension(filePath)))
            return "Bugatti Circuit";

        if (tokens.Contains("BendGT", StringComparer.OrdinalIgnoreCase) &&
            track.Equals(SetupCatalog.CanonicalizeTrack("The Bend"), StringComparison.OrdinalIgnoreCase))
            return "GT Circuit";

        if (!track.Equals("Donington Park Racing Circuit", StringComparison.OrdinalIgnoreCase)) return null;

        var normalizedName = NormalizeAlias(Path.GetFileNameWithoutExtension(filePath));
        if (tokens.Any(token => token.Equals("NTL", StringComparison.OrdinalIgnoreCase) ||
                                token.Equals("National", StringComparison.OrdinalIgnoreCase)) ||
            normalizedName.Contains("doningtonntl", StringComparison.OrdinalIgnoreCase) ||
            normalizedName.Contains("donningtonntl", StringComparison.OrdinalIgnoreCase))
        {
            return "National";
        }

        if (tokens.Any(token => token.Equals("GP", StringComparison.OrdinalIgnoreCase))) return "GP";
        return null;
    }

    private static bool IsLeMans(string track) =>
        track.Equals("Circuit des 24 Heures du Mans", StringComparison.OrdinalIgnoreCase);

    private static bool HasBugattiMarker(string value) =>
        Tokenize(value).Any(token =>
            token.Equals("Bugatti", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("BugattiCircuit", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("CircuitBugatti", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("LeMansBugatti", StringComparison.OrdinalIgnoreCase));

    private static string NormalizeAlias(string value) =>
        Regex.Replace(value, "[^a-z0-9]", string.Empty, RegexOptions.IgnoreCase).ToLowerInvariant();

    private static string? FindGridAndGoFolder(string filePath)
    {
        var folders = Path.GetDirectoryName(filePath)?.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return folders?.Any(folder =>
            folder.Equals("Grid and Go", StringComparison.OrdinalIgnoreCase) ||
            folder.Equals("Grid & Go", StringComparison.OrdinalIgnoreCase)) == true ? "Grid & Go" : null;
    }

    private static string? FindProvider(IEnumerable<string> tokens)
    {
        foreach (var token in tokens)
        {
            if (token.Equals("PDS", StringComparison.OrdinalIgnoreCase)) return SetupCatalog.PdsProviderName;
            if (token.Equals("Apex", StringComparison.OrdinalIgnoreCase)) return "Apex";

            if (token.Contains("HYMO", StringComparison.OrdinalIgnoreCase))
            {
                return "HYMO";
            }

            if (token.Equals("GO", StringComparison.OrdinalIgnoreCase) ||
                token.Contains("GOSETUPS", StringComparison.OrdinalIgnoreCase))
            {
                return "GO Setups";
            }

            if (token.Equals("GNG", StringComparison.OrdinalIgnoreCase) ||
                token.Contains("GRIDANDGO", StringComparison.OrdinalIgnoreCase))
            {
                return "Grid & Go";
            }

            if (token.Equals("VRS", StringComparison.OrdinalIgnoreCase) ||
                token.Contains("VIRTUALRACINGSCHOOL", StringComparison.OrdinalIgnoreCase))
            {
                return "VRS";
            }

            if (token.Equals("SRS", StringComparison.OrdinalIgnoreCase))
            {
                return "SRS";
            }

            if (token.Contains("P1DOKS", StringComparison.OrdinalIgnoreCase))
            {
                return "P1Doks";
            }

            if (token.Equals("CDA", StringComparison.OrdinalIgnoreCase) ||
                token.Contains("COACHDAVEACADEMY", StringComparison.OrdinalIgnoreCase))
            {
                return "Coach Dave Academy (CDA)";
            }
        }

        return null;
    }

    private static string? FindKnown(IEnumerable<string> tokens, IEnumerable<string> knownValues) =>
        knownValues.FirstOrDefault(known =>
            tokens.Any(token => token.Equals(known, StringComparison.OrdinalIgnoreCase)));

    private static string? FindSetupType(IReadOnlyList<string> tokens)
    {
        if (tokens.Any(token => token.Equals("WR", StringComparison.OrdinalIgnoreCase)))
            return "Wet Race";

        var isRace = tokens.Any(token => RaceRegex().IsMatch(token));
        if (isRace && tokens.Any(token => token.Equals("Safe", StringComparison.OrdinalIgnoreCase)))
            return "Race Safe";

        var version = tokens.Select(token => VersionRegex().Match(token)).FirstOrDefault(match => match.Success);
        if (isRace && version is not null)
            return $"Race V{version.Groups["version"].Value}";

        if (isRace)
            return "Race";

        var known = FindKnown(tokens, SetupTypes);
        return known?.Equals("Quali", StringComparison.OrdinalIgnoreCase) == true ? "Qualifying" : known;
    }

    private static string? EmptyAsNull(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals(Unknown, StringComparison.OrdinalIgnoreCase) ? null : value;

    private static string NormalizeYear(string year) => year.Length == 2 ? $"20{year}" : year;

    [GeneratedRegex(@"(?<year>(?:20)?\d{2})[ _-]*S(?<season>[1-9]\d*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonRegex();

    [GeneratedRegex(@"^20\d{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex YearFolderRegex();

    [GeneratedRegex(@"^Season[ _-]*(?<season>[1-9]\d*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonFolderRegex();

    [GeneratedRegex(@"^R\d*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RaceRegex();

    [GeneratedRegex(@"^V(?<version>\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VersionRegex();

    [GeneratedRegex(@"(?:^|[\\/_\- ])(?:Week[ _\-]*|(?:(?:20)?\d{2}S[1-9]\d*)?W)0?(?<week>[1-9]|1[0-3])(?:[\\/_\- .]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WeekRegex();

    [GeneratedRegex(@"^(?:Week[ _\-]*|W)0?(?<week>[1-9]|1[0-3])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WeekFolderRegex();

    [GeneratedRegex(@"(?:^|[\\/_\- ])Week[ _\-]*NEC(?:[\\/_\- .]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WeekNecRegex();

    [GeneratedRegex(@"^Week[ _\-]*NEC$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WeekNecFolderRegex();

    private sealed record DetectedWeek(int? Number, SetupWeekKind Kind);
}
