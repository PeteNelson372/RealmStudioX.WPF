using RealmStudioShapeRenderingLib;
using RealmStudioX.WorldGeneration.WorldGeneration;
using RealmStudioX.WPF.ViewModels.Infrastructure;
using RealmStudioX.WPF.Views.Dialogs;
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
        get => Settings.Preset;
        set
        {
            WorldGenerationPresetDefaults.Apply(_settings, value);
            NotifySettingsChanged();

            SetProperty(ref _selectedPreset, value);
        }
    }


    private OceanCoveragePreset _oceanCoveragePresetValue = OceanCoveragePreset.Moderate;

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

                Settings.WorldPhysicalData.OceanCoverage = value switch
                {
                    OceanCoveragePreset.VeryLow => 25.0,
                    OceanCoveragePreset.Low => 40.0,
                    OceanCoveragePreset.Moderate => 55.0,
                    OceanCoveragePreset.High => 70.0,
                    OceanCoveragePreset.VeryHigh => 85.0,
                    _ => 55.0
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


    public WorldGenerationSettings? Result { get; private set; }

    public ICommand RandomizeSettingsCommand { get; }
    public ICommand GenerateWorldCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand OpenWorldPhysicalDataDialogCommand { get; }

    public event Action<bool?>? RequestClose;

    public WorldGenerationViewModel()
    {
        RandomizeSettingsCommand = new RelayCommand(RandomizeSettings);
        GenerateWorldCommand = new RelayCommand(GenerateWorld);
        CancelCommand = new RelayCommand(Cancel);
        OpenWorldPhysicalDataDialogCommand = new RelayCommand(OpenWorldPhysicalDataDialog);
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

        Settings.ContinentDensity = AvailableDensities[Random.Shared.Next(AvailableDensities.Length)];
        Settings.IslandDensity = AvailableDensities[Random.Shared.Next(AvailableDensities.Length)];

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

    private void OpenWorldPhysicalDataDialog()
    {
        WorldPhysicalCharacteristicsDialog worldDataDlg = new(this);

        bool? dialogResult = worldDataDlg.ShowDialog();
    }

    private void NotifySettingsChanged()
    {
        OnPropertyChanged(nameof(Settings));
    }
}

public sealed record WorldGenerationPresetOption(WorldGenerationPreset Value, string Name);

public sealed record LandformDensityOption(LandformDensity Value, string Name);
