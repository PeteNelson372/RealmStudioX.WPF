using RealmStudioShapeRenderingLib;
using RealmStudioX.Infrastructure;
using RealmStudioX.WPF.ViewModels.Infrastructure;
using RealmStudioX.WorldGeneration.WorldGeneration;
using System.Windows.Input;

namespace RealmStudioX.WPF.ViewModels.Dialogs;

public sealed class WorldGenerationViewModel : ViewModelBase
{
    public enum OceanCoveragePreset
    {
        VeryLow = 25,
        Low = 40,
        Moderate = 55,
        High = 70,
        VeryHigh = 85
    }


    private static readonly WorldGenerationPreset[] AvailablePresets =
    [
        WorldGenerationPreset.Temperate,
        WorldGenerationPreset.Tropical,
        WorldGenerationPreset.Desert,
        WorldGenerationPreset.Arctic,
        WorldGenerationPreset.LandWorld,
        WorldGenerationPreset.WaterWorld,
        WorldGenerationPreset.OceanWorld
    ];

    private static readonly LandformDensity[] AvailableDensities =
    [
        LandformDensity.Sparse,
        LandformDensity.Moderate,
        LandformDensity.Dense
    ];

    public IReadOnlyList<WorldGenerationPresetOption> PresetOptions { get; } =
    [
        new(WorldGenerationPreset.Temperate, "Temperate"),
        new(WorldGenerationPreset.Tropical, "Tropical"),
        new(WorldGenerationPreset.Desert, "Desert"),
        new(WorldGenerationPreset.Arctic, "Arctic"),
        new(WorldGenerationPreset.LandWorld, "Land World"),
        new(WorldGenerationPreset.WaterWorld, "Water World"),
        new(WorldGenerationPreset.OceanWorld, "Ocean World")
    ];

    public IReadOnlyList<LandformDensityOption> DensityOptions { get; } =
    [
        new(LandformDensity.Sparse, "Sparse"),
        new(LandformDensity.Moderate, "Moderate"),
        new(LandformDensity.Dense, "Dense")
    ];

    private readonly WorldGenerationSettings _settings = WorldGenerationPresetDefaults.Create(WorldGenerationPreset.Temperate);

    public WorldGenerationSettings Settings => _settings;

    private WorldGenerationPreset _selectedPreset = WorldGenerationPreset.Temperate;
    public WorldGenerationPreset SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (SetProperty(ref _selectedPreset, value))
            {
                WorldGenerationPresetDefaults.Apply(_settings, value);
                NotifySettingsChanged();
            }
        }
    }


    private OceanCoveragePreset _oceanCoveragePresetValue =
        OceanCoveragePreset.Moderate;

    public OceanCoveragePreset OceanCoveragePresetValue
    {
        get => _oceanCoveragePresetValue;
        set
        {
            if (SetProperty(ref _oceanCoveragePresetValue, value))
            {
                OnPropertyChanged(nameof(IsOceanCoverageVeryLow));
                OnPropertyChanged(nameof(IsOceanCoverageLow));
                OnPropertyChanged(nameof(IsOceanCoverageModerate));
                OnPropertyChanged(nameof(IsOceanCoverageHigh));
                OnPropertyChanged(nameof(IsOceanCoverageVeryHigh));

                OceanCoverage = value switch
                {
                    OceanCoveragePreset.VeryLow => 25.0,
                    OceanCoveragePreset.Low => 40.0,
                    OceanCoveragePreset.Moderate => 55.0,
                    OceanCoveragePreset.High => 70.0,
                    OceanCoveragePreset.VeryHigh => 85.0,
                    _ => OceanCoverage
                };
            }
        }
    }

    private void SetOceanCoveragePresetIfChecked(
        bool isChecked,
        OceanCoveragePreset preset)
    {
        if (isChecked)
            OceanCoveragePresetValue = preset;
    }

    public bool IsOceanCoverageVeryLow
    {
        get => OceanCoveragePresetValue == OceanCoveragePreset.VeryLow;
        set => SetOceanCoveragePresetIfChecked(value, OceanCoveragePreset.VeryLow);
    }

    public bool IsOceanCoverageLow
    {
        get => OceanCoveragePresetValue == OceanCoveragePreset.Low;
        set => SetOceanCoveragePresetIfChecked(value, OceanCoveragePreset.Low);
    }

    public bool IsOceanCoverageModerate
    {
        get => OceanCoveragePresetValue == OceanCoveragePreset.Moderate;
        set => SetOceanCoveragePresetIfChecked(value, OceanCoveragePreset.Moderate);
    }

    public bool IsOceanCoverageHigh
    {
        get => OceanCoveragePresetValue == OceanCoveragePreset.High;
        set => SetOceanCoveragePresetIfChecked(value, OceanCoveragePreset.High);
    }

    public bool IsOceanCoverageVeryHigh
    {
        get => OceanCoveragePresetValue == OceanCoveragePreset.VeryHigh;
        set => SetOceanCoveragePresetIfChecked(value, OceanCoveragePreset.VeryHigh);
    }


    private double _oceanCoverage = 60.0;
    public double OceanCoverage
    {
        get => _oceanCoverage;
        set
        {
            double boundedValue = Math.Clamp(value, 0.0, 100.0);
            if (SetProperty(ref _oceanCoverage, boundedValue))
                _settings.OceanCoverage = (float)boundedValue;
        }
    }

    private double _averageSurfaceTemperature = 15.0;
    public double AverageSurfaceTemperature
    {
        get => _averageSurfaceTemperature;
        set
        {
            if (SetProperty(ref _averageSurfaceTemperature, value))
                _settings.AverageSurfaceTemperature = (float)value;
        }
    }

    private bool _generateNorthPolarIcecap = true;
    public bool GenerateNorthPolarIcecap
    {
        get => _generateNorthPolarIcecap;
        set
        {
            if (SetProperty(ref _generateNorthPolarIcecap, value))
                _settings.GenerateNorthPolarIcecap = value;
        }
    }

    private bool _generateSouthPolarIcecap = true;
    public bool GenerateSouthPolarIcecap
    {
        get => _generateSouthPolarIcecap;
        set
        {
            if (SetProperty(ref _generateSouthPolarIcecap, value))
                _settings.GenerateSouthPolarIcecap = value;
        }
    }

    private LandformDensity _continentDensity = LandformDensity.Moderate;
    public LandformDensity ContinentDensity
    {
        get => _continentDensity;
        set
        {
            if (SetProperty(ref _continentDensity, value))
                _settings.ContinentDensity = value;
        }
    }

    private LandformDensity _islandDensity = LandformDensity.Moderate;
    public LandformDensity IslandDensity
    {
        get => _islandDensity;
        set
        {
            if (SetProperty(ref _islandDensity, value))
                _settings.IslandDensity = value;
        }
    }

    private bool _includeArchipelagos = true;
    public bool IncludeArchipelagos
    {
        get => _includeArchipelagos;
        set
        {
            if (SetProperty(ref _includeArchipelagos, value))
                _settings.IncludeArchipelagos = value;
        }
    }

    private bool _includeAtolls = true;
    public bool IncludeAtolls
    {
        get => _includeAtolls;
        set
        {
            if (SetProperty(ref _includeAtolls, value))
                _settings.IncludeAtolls = value;
        }
    }

    private bool _generateHeightMap= true;
    public bool GenerateHeightMap
    {
        get => _generateHeightMap;
        set
        {
            if (SetProperty(ref _generateHeightMap, value))
                _settings.GenerateHeightmap = value;
        }
    }

    public WorldGenerationSettings? Result { get; private set; }

    public ICommand RandomizeSettingsCommand { get; }
    public ICommand GenerateWorldCommand { get; }
    public ICommand CancelCommand { get; }

    public event Action<bool?>? RequestClose;

    public WorldGenerationViewModel()
    {
        RandomizeSettingsCommand = new RelayCommand(RandomizeSettings);
        GenerateWorldCommand = new RelayCommand(GenerateWorld);
        CancelCommand = new RelayCommand(Cancel);
    }

    private void RandomizeSettings()
    {
        WorldGenerationPreset preset = AvailablePresets[Random.Shared.Next(AvailablePresets.Length)];

        // Apply a coherent preset first, then introduce modest variation.
        if (_selectedPreset == preset)
        {
            WorldGenerationPresetDefaults.Apply(_settings, preset);
            NotifySettingsChanged();
        }
        else
        {
            SelectedPreset = preset;
        }

        OceanCoveragePresetValue =
            Enum.GetValues<OceanCoveragePreset>()[
                Random.Shared.Next(
                    Enum.GetValues<OceanCoveragePreset>().Length)];

        AverageSurfaceTemperature += Random.Shared.NextDouble() * 10.0 - 5.0;

        ContinentDensity = AvailableDensities[Random.Shared.Next(AvailableDensities.Length)];
        IslandDensity = AvailableDensities[Random.Shared.Next(AvailableDensities.Length)];

        _settings.Seed = Random.Shared.Next();
        OnPropertyChanged(nameof(Settings));
    }

    private void GenerateWorld()
    {
        Result = _settings;
        RequestClose?.Invoke(true);
    }

    private void Cancel()
    {
        Result = null;
        RequestClose?.Invoke(false);
    }

    private void NotifySettingsChanged()
    {
        OceanCoverage = _settings.OceanCoverage;

        OceanCoveragePresetValue = (OceanCoveragePreset)
            (int)OceanCoverage;

        AverageSurfaceTemperature = _settings.AverageSurfaceTemperature;
        GenerateNorthPolarIcecap = _settings.GenerateNorthPolarIcecap;
        GenerateSouthPolarIcecap = _settings.GenerateSouthPolarIcecap;
        ContinentDensity = _settings.ContinentDensity;
        IslandDensity = _settings.IslandDensity;
        IncludeArchipelagos = _settings.IncludeArchipelagos;
        IncludeAtolls = _settings.IncludeAtolls;
        GenerateHeightMap = _settings.GenerateHeightmap;
        OnPropertyChanged(nameof(Settings));
    }
}

public sealed record WorldGenerationPresetOption(WorldGenerationPreset Value, string Name);

public sealed record LandformDensityOption(LandformDensity Value, string Name);
