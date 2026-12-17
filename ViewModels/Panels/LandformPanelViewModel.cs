using RealmStudioShapeRenderingLib;
using RealmStudioX.Core;
using RealmStudioX.Infrastructure;
using RealmStudioX.WorldGeneration.HeightMapGeneration;
using RealmStudioX.WorldGeneration.LandformGeneration;
using RealmStudioX.WorldGeneration.LandformGeneration.ArchipelagoGeneration;
using RealmStudioX.WorldGeneration.LandformGeneration.AtollGeneration;
using RealmStudioX.WorldGeneration.LandformGeneration.ContinentGeneration;
using RealmStudioX.WorldGeneration.LandformGeneration.IslandGeneration;
using RealmStudioX.WorldGeneration.WorldGeneration;
using RealmStudioX.WPF.Editor;
using RealmStudioX.WPF.Editor.UserInterface;
using RealmStudioX.WPF.ViewModels.Controls;
using RealmStudioX.WPF.ViewModels.Dialogs;
using RealmStudioX.WPF.ViewModels.Infrastructure;
using RealmStudioX.WPF.ViewModels.Main;
using RealmStudioX.WPF.ViewModels.Painting;
using RealmStudioX.WPF.Views.Dialogs;
using SkiaSharp;
using SkiaSharp.Views.WPF;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Application = System.Windows.Application;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using Point = System.Windows.Point;

namespace RealmStudioX.WPF.ViewModels.Panels
{
    public class LandformPanelViewModel : ViewModelBase, IPaintToolViewModel, ILandformSettings
    {
        // -------------------------------------------------
        // Configuration
        // -------------------------------------------------
        private const float MinimumIslandArea = 400f;   // tune this; this could be made a user-configurable setting in the future.
                                                        // This is used to prevent tiny "islands" from being created when splitting landforms.
                                                        // it might also need to be made relative to the map size
                                                        // (e.g. a percentage of the total map area) rather than an absolute value,
                                                        // to be more intuitive for users working with different map sizes.

        private const float MinimumIslandWidth = 5f;
        private const float MinimumIslandHeight = 5f;

        private const int MinimumLandformPointCount = 5; // minimum number of points in a landform's geometry path to be considered valid

        private readonly MainWindowViewModel _mainWindowViewModel;
        public MainWindowViewModel MainViewModel => _mainWindowViewModel;

        private readonly EditorController _editor;
        private readonly AssetManager _assetManager;

        public ColorPalette? PaintPalette { get; }

        public LandformPanelViewModel(MainWindowViewModel mainViewModel, EditorController editor, AssetManager assetManager)
        {
            _mainWindowViewModel = mainViewModel;
            _editor = editor;
            _assetManager = assetManager;
            var browser = new AssetBrowser(_assetManager, AssetType.LandTexture);
            TextureBrowser = new AssetBrowserViewModel(browser);

            TextureBrowser.TextureSelectionChanged += LandformValuesChanged;

            var paletteBrowser = new AssetBrowser(_assetManager, AssetType.ColorPalette);

            IReadOnlyList<AssetDescriptor> paletteDescriptors = paletteBrowser.Assets;

            for (int i = 0; i < paletteDescriptors.Count; i++)
            {
                AssetDescriptor descriptor = paletteDescriptors[i];
                if (descriptor.Type == AssetType.ColorPalette)
                {
                    string xml = File.ReadAllText(descriptor.FilePath);
                    ColorPalette palette = MapFileMethods.DeserializeObject<ColorPalette>(xml);
                    if (palette != null && palette.PaletteType == ColorPaletteType.LandformColors)
                    {
                        PaintPalette = palette;

                        foreach (var colorEntry in PaintPalette.ColorEntries)
                        {
                            colorEntry.DisplayName = ColorPalette.GetColorName(colorEntry.Color);
                        }

                        break;
                    }
                }
            }
        }

        public readonly record struct LandformBoundary(SKPath Perimeter, SKRect Bounds);

        private readonly List<LandformBoundary> _landformBoundaries = [];

        public IReadOnlyList<LandformBoundary> LandformBoundaries => _landformBoundaries;

        public void UpdateLandformBoundaries()
        {
            MapLayer landformLayer = MapBuilder.GetMapLayerByIndex(_editor.Scene!.Map, MapBuilder.LANDFORMLAYER);

            _landformBoundaries.Clear();

            foreach (MapComponent2D shape in landformLayer.Shapes)
            {
                if (shape is Landform landform)
                {
                    _landformBoundaries.Add(new LandformBoundary(landform.PerimeterPath, landform.PerimeterPath.Bounds));
                }
            }
        }

        public static void ClearHeightsOutsideLandforms(float[,] heightMap, IReadOnlyList<LandformBoundary> boundaries)
        {
            int width = heightMap.GetLength(0);
            int height = heightMap.GetLength(1);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool insideLandform = false;

                    foreach (LandformBoundary boundary in boundaries)
                    {
                        if (!boundary.Bounds.Contains(x, y))
                            continue;

                        if (boundary.Perimeter.Contains(x, y))
                        {
                            insideLandform = true;
                            break;
                        }
                    }

                    if (!insideLandform)
                        heightMap[x, y] = 0.0f;
                }
            }
        }

        private GeneratedLandformType _selectedLandformType = GeneratedLandformType.Island;
        
        public GeneratedLandformType SelectedLandformType
        {
            get => _selectedLandformType;
            set => SetProperty(ref _selectedLandformType, value);
        }

        private LandformCoastlineStyle _selectedCoastlineStyle = LandformCoastlineStyle.HatchPattern;

        public LandformCoastlineStyle SelectedCoastlineStyle
        {
            get => _selectedCoastlineStyle;
            set
            {
                if (SetProperty(ref _selectedCoastlineStyle, value))
                {
                    LandformValuesChanged();
                }
            }
        }

        private int _coastlineEffectDistance = 120;
        public int CoastlineEffectDistance
        {
            get => _coastlineEffectDistance;
            set
            {
                if (SetProperty(ref _coastlineEffectDistance, value))
                {
                    LandformValuesChanged();
                }
            }
        }

        public int MinLandformBrushSize { get; } = 4;
        public int MaxLandformBrushSize { get; } = 512;

        private int _landformBrushSize = 64;
        public int LandformBrushSize
        {
            get => _landformBrushSize;
            set
            {
                var clamped = Math.Clamp(value, MinLandformBrushSize, MaxLandformBrushSize);

                _landformBrushSize = clamped;
                
                OnPropertyChanged();
            }
        }

        private int _landformShadingDepth = 16;
        public int LandformShadingDepth
        {
            get => _landformShadingDepth;
            set
            {
                if (SetProperty(ref _landformShadingDepth, value))
                {
                    LandformValuesChanged();
                }
            }
        }

        private Color _landformOutlineColor = Color.FromArgb(255, 65, 55, 40);
        public Color LandformOutlineColor
        {
            get => _landformOutlineColor;
            set
            {
                if (SetProperty(ref _landformOutlineColor, value))
                {
                    _landformOutlineBrush.Color = value;
                    LandformValuesChanged();
                }
            }
        }

        private SolidColorBrush _landformOutlineBrush = new(Color.FromArgb(255, 65, 55, 40));

        public Brush LandformOutlineBrush => _landformOutlineBrush;

        public int _landformOutlineWidth = 2;

        public int LandformOutlineWidth
        {
            get => _landformOutlineWidth;
            set
            {
                if (SetProperty(ref _landformOutlineWidth, value))
                {
                    LandformValuesChanged();
                }
            }
        }

        private Color _landformBackgroundColor = Colors.White;
        public Color LandformBackgroundColor
        {
            get => _landformBackgroundColor;
            set
            {
                if (SetProperty(ref _landformBackgroundColor, value))
                {
                    _landformBackgroundBrush.Color = value;
                    LandformValuesChanged();
                }
            }
        }

        private SolidColorBrush _landformBackgroundBrush = new(Colors.White);

        public Brush LandformBackgroundBrush => _landformBackgroundBrush;


        private Color _coastlineColor = Color.FromArgb(187, 156, 195, 183);
        public Color CoastlineColor
        {
            get => _coastlineColor;
            set
            {
                if (SetProperty(ref _coastlineColor, value))
                {
                    _coastlineColorBrush.Color = value;
                    LandformValuesChanged();
                }
            }
        }

        private SolidColorBrush _coastlineColorBrush = new(Color.FromArgb(187, 156, 195, 183));

        public Brush CoastlineColorBrush => _coastlineColorBrush;

        private bool _textureFill = true;
        public bool TextureFill
        {
            get => _textureFill;
            set
            {
                if (SetProperty(ref _textureFill, value))
                {
                    LandformValuesChanged();
                }
            }
        }

        public string? LandformTextureId => TextureBrowser.SelectedAssetId;


        public int MinLandformEraserSize { get; } = 4;
        public int MaxLandformEraserSize { get; } = 512;

        public int _landformEraserSize = 64;

        public int LandformEraserSize
        {
            get => _landformEraserSize;
            set
            {
                var clamped = Math.Clamp(value, MinLandformEraserSize, MaxLandformEraserSize);

                _landformEraserSize = clamped;
                OnPropertyChanged();
            }
        }

        public AssetBrowserViewModel TextureBrowser { get; }

        public ObservableCollection<BrushPatternItem> BrushPatterns => _mainWindowViewModel.PaintService.BrushPatterns;

        public BrushPatternItem? SelectedBrushPattern
        {
            get => _mainWindowViewModel.PaintService.Settings.SelectedBrushPattern;
            set
            {
                _mainWindowViewModel.PaintService.Settings.SelectedBrushPattern = value;

                OnPropertyChanged(nameof(SelectedBrushPattern));

                MainViewModel.OnDrawingModeChanged(_editor.CurrentDrawingMode);
            }
        }

        public ICommand SelectBrushPatternCommand =>
            new RelayCommand(
                parameter =>
                {
                    if (parameter is not BrushPatternItem pattern)
                    {
                        return;
                    }

                    MainViewModel.PaintService.Settings.SelectedBrushPattern = pattern;

                    OnPropertyChanged(nameof(SelectedBrushPattern));

                    IsBrushPopupOpen = false;
                }, usesParameter: true);

        private bool _isBrushPopupOpen;

        public bool IsBrushPopupOpen
        {
            get => _isBrushPopupOpen;

            set => SetProperty(ref _isBrushPopupOpen, value);
        }

        // painting color

        private SKColor _paintingColor = SKColors.Black;
        public SKColor PaintingColor
        {
            get => _paintingColor;
            set
            {
                if (SetProperty(ref _paintingColor, value))
                {
                    _paintingColorBrush.Color = value.ToColor();
                    _mainWindowViewModel.PaintService.Settings.SelectedColor = value;
                }
            }
        }

        private SolidColorBrush _paintingColorBrush = new(Colors.Black);
        public Brush PaintingColorBrush => _paintingColorBrush;

        // brush spacing
        public int BrushSpacing
        {
            get => _mainWindowViewModel.PaintService.Settings.BrushSpacing;
            set
            {
                _mainWindowViewModel.PaintService.Settings.BrushSpacing = value;
            }
        }

        public int MinBrushSize { get; } = 1;
        public int MaxBrushSize { get; } = 256;

        public int PaintBrushSize
        {
            get => _mainWindowViewModel.PaintService.Settings.BrushSize;
            set
            {
                var clamped = Math.Clamp(value, MinBrushSize, MaxBrushSize);
                _mainWindowViewModel.PaintService.Settings.BrushSize = clamped;

                OnPropertyChanged();
            }
        }

        public void MouseWheelBrushSizeChanged(int delta)
        {
            int newSize = PaintBrushSize + delta;
            PaintBrushSize = newSize;

            _mainWindowViewModel.PaintService.Settings.BrushSize = PaintBrushSize;
        }

        private CancellationTokenSource? _worldGenerationCancellation;

        private bool _isWorldGenerationRunning;

        public bool IsWorldGenerationRunning
        {
            get => _isWorldGenerationRunning;
            private set => SetProperty(ref _isWorldGenerationRunning, value);
        }

        private WorldGenerationProgress? _worldGenerationProgress;

        public WorldGenerationProgress? WorldGenerationProgress
        {
            get => _worldGenerationProgress;
            private set => SetProperty(ref _worldGenerationProgress, value);
        }

        private void LandformValuesChanged()
        {
            if (_assetManager == null)
                return;

            string hatchTextureId = (_assetManager).GetByName(AssetType.HatchTexture, "Random Hatch")[0].Id;
            string dashTextureId = (_assetManager).GetByName(AssetType.HatchTexture, "Watercolor Dashes")[0].Id;

            LandformShadingSettings shading = new()
            {
                UseTextureBackground = TextureFill,
                LandformBackgroundColor = LandformBackgroundColor.ToSKColor(),
                LandformOutlineColor = LandformOutlineColor.ToSKColor(),
                LandformTextureId = TextureBrowser.SelectedAssetId,
                LandformTextureScale = 1.0f,
                LandformTextureMirror = false,
                LandformOutlineWidth = LandformOutlineWidth,
                LandShadingDepth = LandformShadingDepth,
            };

            CoastlineSettings coastlineSettings = new()
            {
                CoastlineStyle = SelectedCoastlineStyle,
                EffectDistance = CoastlineEffectDistance,
                CoastlineColor = CoastlineColor.ToSKColor(),
                HatchTextureId = hatchTextureId,
                DashTextureId = dashTextureId,
            };

            _editor.UpdateSelectedLandform(shading, coastlineSettings);
        }

        // commands
        public ICommand SelectCommand => new RelayCommand(() =>
        {
            _editor.SetDrawingMode(MapDrawingMode.ShapeSelect);
            _editor.ActivateTool(EditorToolType.SelectionTool);
        });

        public ICommand PaintCommand => new RelayCommand(() =>
        {
            _editor.SetDrawingMode(MapDrawingMode.LandPaint);
            _editor.ActivateTool(EditorToolType.LandformTool, (ILandformSettings)this);

        });

        public ICommand EraseCommand => new RelayCommand(() =>
        {
            _editor.SetDrawingMode(MapDrawingMode.LandErase);
            _editor.ActivateTool(EditorToolType.LandformTool, (ILandformSettings)this);
        });

        public ICommand FillLandformCommand => new RelayCommand(() =>
        {

        });

        public ICommand ClearLandformCommand => new RelayCommand(() =>
        {

        });

        public ICommand GenerateLandformsCommand => new RelayCommand(async () =>
        {
            var options = new LandformGenerationOptions();

            SKRect selectionBounds =
                MainViewModel.Editor.SelectionService!.SelectedArea;

            if (SelectedLandformType != GeneratedLandformType.World &&
                selectionBounds.IsEmpty)
            {
                return;
            }

            try
            {
                switch (SelectedLandformType)
                {
                    case GeneratedLandformType.Archipelago:
                        {
                            Mouse.OverrideCursor = Cursors.Wait;

                            LandformGroupGenerationResult result =
                                ArchipelagoGenerator.Generate(selectionBounds, options);

                            CreateLandformsFromGroupGenerationResult(result);
                        }
                        break;

                    case GeneratedLandformType.Atoll:
                        {
                            Mouse.OverrideCursor = Cursors.Wait;

                            LandformGroupGenerationResult result =
                                AtollGenerator.Generate(selectionBounds, options);

                            CreateLandformsFromGroupGenerationResult(result);
                        }
                        break;

                    case GeneratedLandformType.Continent:
                        {
                            Mouse.OverrideCursor = Cursors.Wait;

                            LandformGroupGenerationResult result =
                                ContinentGeometryGenerator.Generate(selectionBounds, options);

                            CreateLandformsFromGroupGenerationResult(result);
                        }
                        break;

                    case GeneratedLandformType.Island:
                        {
                            Mouse.OverrideCursor = Cursors.Wait;

                            LandformGenerationResult generationResult =
                                IslandGeometryGenerator.Generate(
                                    selectionBounds,
                                    options);

                            CreateLandformFromGenerationResult(generationResult);
                        }
                        break;

                    case GeneratedLandformType.World:
                        {
                            await GenerateWorldAsync();
                        }
                        break;

                    default:
                        throw new InvalidOperationException(
                            "Unsupported landform generation type: " +
                            SelectedLandformType);
                }
            }
            catch (Exception ex)
            {
                MessageDialog dlg = MessageDialogFactory.ErrorDialog(
                    "Error Generating Landforms",
                    "An error occurred while generating landforms: " + ex.Message);

                dlg.ShowDialog();
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        });

        public ICommand CancelWorldGenerationCommand => new RelayCommand(() =>
        {
            _worldGenerationCancellation?.Cancel();
        });

        private async Task GenerateWorldAsync()
        {
            if (IsWorldGenerationRunning)
                return;

            MapLayer landformLayer = MapBuilder.GetMapLayerByIndex(
                _editor.Scene!.Map,
                MapBuilder.LANDFORMLAYER);

            if (landformLayer.Shapes.Count > 0)
            {
                MessageDialog confirmationDialog =
                    MessageDialogFactory.ConfirmationDialog(
                        "World Generation",
                        "World generation alters the entire map. Existing landforms may be " +
                        "modified, merged, or replaced. Continue?");

                confirmationDialog.ShowDialog();

                if (((MessageDialogViewModel)confirmationDialog.DataContext).Result
                    != MessageDialogResult.Yes)
                {
                    return;
                }
            }

            WorldGenerationDialog worldDlg = new();

            bool? dialogResult = worldDlg.ShowDialog();

            if (dialogResult != true || worldDlg.Result == null)
                return;

            WorldGenerationSettings settings = worldDlg.Result;

            SKRect mapBounds = new(
                0f,
                0f,
                _editor.Scene!.Map.MapWidth,
                _editor.Scene.Map.MapHeight);

            // Obtain the main window and its Skia control.
            Window owner = Application.Current.MainWindow
                ?? throw new InvalidOperationException(
                    "The application main window is unavailable.");

            if (owner is not MainWindow mainWindow ||
                mainWindow.FormsHost == null)
            {
                throw new InvalidOperationException(
                    "The main window's Forms host is unavailable.");
            }

            WindowManager windowManager =
                ((App)Application.Current).WindowManager;

            WorldGenerationProgressWindow progressWindow =
                windowManager.Create<WorldGenerationProgressWindow>();

            // Anchor the progress window at the top-left corner of the
            // Skia control, inset by five pixels horizontally and vertically.
            windowManager.AttachToControl(
                progressWindow,
                owner,
                mainWindow.FormsHost,
                new Point(0, 0),
                5,
                5);

            using CancellationTokenSource cancellationSource = new();

            _worldGenerationCancellation = cancellationSource;
            IsWorldGenerationRunning = true;

            void RequestCancellation(object? sender, EventArgs e)
            {
                cancellationSource.Cancel();

                progressWindow.UpdateProgress(
                    progressWindow.Progress with
                    {
                        Message = "Cancelling world generation..."
                    });
            }

            progressWindow.CancellationRequested += RequestCancellation;

            windowManager.Show(progressWindow);

            WorldGenerationResult? generationResult = null;

            try
            {
                // Create Progress on the UI thread so that updates are
                // automatically marshalled back to the UI synchronization context.
                IProgress<WorldGenerationProgress> progress =
                    new Progress<WorldGenerationProgress>(value =>
                    {
                        if (progressWindow.IsVisible)
                            progressWindow.UpdateProgress(value);
                    });

                // Perform geometry generation on a background thread.
                generationResult = await Task.Run(
                    () => WorldGenerator.Generate(
                        mapBounds,
                        settings,
                        progress,
                        cancellationSource.Token),
                    cancellationSource.Token);

                cancellationSource.Token.ThrowIfCancellationRequested();

                // Preserve the actual seed selected by WorldGenerator. When
                // settings.Seed is null, WorldGenerator has already chosen one.
                int generatedWorldSeed = generationResult.Seed;

                // Apply generated geometry to the map on the UI thread.
                // This commits the generated landforms through the existing
                // undoable command workflow.
                CreateLandformsFromWorldGenerationResult(generationResult);
                generationResult = null;

                if (settings.GenerateHeightmap)
                {
                    cancellationSource.Token.ThrowIfCancellationRequested();

                    RealmStudioMap map = _editor.Scene!.Map;

                    MapLayer heightMapLayer = MapBuilder.GetMapLayerByIndex(
                        map,
                        MapBuilder.HEIGHTMAPLAYER);

                    MapHeightMap heightMap = heightMapLayer.Shapes
                        .OfType<MapHeightMap>()
                        .FirstOrDefault()
                        ?? throw new InvalidOperationException(
                            "The map does not contain a heightmap component.");

                    float[,] liveHeightMap = heightMap.HeightMap
                        ?? throw new InvalidOperationException(
                            "The map heightmap has not been initialized.");

                    if (liveHeightMap.GetLength(0) != map.MapWidth ||
                        liveHeightMap.GetLength(1) != map.MapHeight)
                    {
                        throw new InvalidOperationException(
                            "The map heightmap dimensions do not match the map dimensions.");
                    }

                    MapLayer generatedLandformLayer = MapBuilder.GetMapLayerByIndex(
                        map,
                        MapBuilder.LANDFORMLAYER);

                    HeightMapGenerationSettings heightMapSettings = new()
                    {
                        Seed = generatedWorldSeed
                    };

                    progressWindow.UpdateProgress(new WorldGenerationProgress
                    {
                        Phase = WorldGenerationPhase.HeightmapGeneration,
                        Message = "Preparing terrain height generation...",
                        CompletedSteps = 0,
                        TotalSteps = 1
                    });


                    WorldGenerationProgressReporter heightMapReporter =
                        new(progress);

                    // Generate into a detached buffer on a worker thread.
                    // The live heightmap remains unchanged until the task
                    // completes successfully and cancellation is checked.
                    HeightMapGenerationResult heightMapResult = await Task.Run(
                        () => HeightMapGenerator.GenerateStaged(
                            heightMap,
                            generatedLandformLayer,
                            heightMapSettings,
                            heightMapReporter,
                            cancellationSource.Token),
                        cancellationSource.Token);

                    cancellationSource.Token.ThrowIfCancellationRequested();

                    // Commit on the UI thread. Array.Copy preserves the
                    // existing HeightMap array instance used by editor tools.
                    Array.Copy(
                        heightMapResult.Elevations,
                        liveHeightMap,
                        heightMapResult.Elevations.Length);

                    heightMap.InvalidateContours();

                    // Rebuild per-landform display bitmaps and the editing mask.
                    _mainWindowViewModel.HeightMapManager.RefreshGeneratedHeightMap(
                        map,
                        heightMap);

                    progressWindow.UpdateProgress(new WorldGenerationProgress
                    {
                        Phase = WorldGenerationPhase.HeightmapGeneration,
                        Message = "Terrain height generation complete.",
                        CompletedSteps = 1,
                        TotalSteps = 1
                    });
                }
            }
            catch (OperationCanceledException)
                when (cancellationSource.IsCancellationRequested)
            {
                // Cancellation is an expected outcome, not an error.
            }
            finally
            {
                // If the result was not consumed by the map-creation method,
                // dispose of its geometry here.
                generationResult?.Dispose();

                progressWindow.CancellationRequested -= RequestCancellation;

                if (progressWindow.IsVisible)
                    windowManager.Close(progressWindow);

                _worldGenerationCancellation = null;
                IsWorldGenerationRunning = false;
            }
        }

        private void DrawDebugRectanglesOnWorkLayer(SKRect mapBounds, WorldGenerationResult generationResult)
        {
            System.Diagnostics.Debug.WriteLine(
                $"World generation seed: {generationResult.Seed}");

            System.Diagnostics.Debug.WriteLine(
                $"Generated landforms: {generationResult.Landforms.Count}");

            float landCoverage = LandAreaEstimator.EstimateCoverage(
                mapBounds,
                generationResult.Landforms);

            System.Diagnostics.Debug.WriteLine(
                $"Land coverage: {landCoverage:P1}");

            System.Diagnostics.Debug.WriteLine(
                $"Ocean coverage: {1f - landCoverage:P1}");

            MapLayer workLayer = MapBuilder.GetMapLayerByIndex(
                _editor.Scene!.Map,
                MapBuilder.WORKLAYER);
            
            workLayer.Clear();
            workLayer.Drawable = true;

            foreach (WorldFeatureRectangle feature in generationResult.FeatureRectangles)
            {
                SKRect bounds = feature.Bounds;
                DrawnRectangle drawnRectangle = new()
                {
                    TopLeft = new SKPoint(bounds.Left, bounds.Top),
                    BottomRight = new SKPoint(bounds.Right, bounds.Bottom),
                    FillType = DrawingFillType.None,
                    RectangleColor = SKColors.Red,
                    Bounds = bounds
                };
                workLayer.Add(drawnRectangle);
            }
        }

        private void CreateLandformFromGenerationResult(LandformGenerationResult generationResult)
        {
            if (_editor.CommandService == null)
            {
                throw new InvalidOperationException(
                    "The editor command service is not available.");
            }

            RealmStudioMap map = _editor.Scene!.Map;
            
            MapLayer landformLayer = MapBuilder.GetMapLayerByIndex(map, MapBuilder.LANDFORMLAYER);

            Landform lf = new();

            ApplyCurrentSettings(lf);

            using var simplifiedPath = Utilities.SimplifyPath(generationResult.Geometry);

            //Debug.WriteLine(
            //    $"Landform geometry: {result.Geometry.PointCount:N0} -> " +
            //    $"{simplifiedPath.PointCount:N0} points");

            if (simplifiedPath.PointCount < MinimumLandformPointCount)
            {
                //Debug.WriteLine("Discarding degenerate landform: " + simplifiedPath.PointCount + " points");
                return;
            }

            SKRect bounds = simplifiedPath.Bounds;

            if (bounds.Width < MinimumIslandWidth || bounds.Height < MinimumIslandHeight)
            {
                //Debug.WriteLine(
                //    $"Discarding degenerate landform: " +
                //    $"{bounds.Width:F1} x {bounds.Height:F1}");

                return;
            }

            lf.ReplaceGeometry(simplifiedPath);

            lf.EndInteractive();

            var command = new Cmd_ModifyLandforms(landformLayer);
            command.RegisterNewLandform(lf);

            LandformPanelViewModel.MergeOverlappingLandforms(command, landformLayer);

            // Execute through the editor's command service.
            _editor.CommandService.ActiveCommands.Execute(command);

            generationResult.Dispose();
        }

        private void CreateLandformsFromGroupGenerationResult(
            LandformGroupGenerationResult generationResult)
        {
            if (_editor.CommandService == null)
            {
                throw new InvalidOperationException(
                    "The editor command service is not available.");
            }

            RealmStudioMap map = _editor.Scene!.Map;

            MapLayer landformLayer =
                MapBuilder.GetMapLayerByIndex(
                    map,
                    MapBuilder.LANDFORMLAYER);


            var command = new Cmd_ModifyLandforms(landformLayer);

            foreach (LandformGenerationResult result
                     in generationResult.Landforms)
            {
                Landform lf = new();

                ApplyCurrentSettings(lf);

                using var simplifiedPath = Utilities.SimplifyPath(result.Geometry);

                //Debug.WriteLine(
                //    $"Landform geometry: {result.Geometry.PointCount:N0} -> " +
                //    $"{simplifiedPath.PointCount:N0} points");

                if (simplifiedPath.PointCount < MinimumLandformPointCount)
                {
                    //Debug.WriteLine("Discarding degenerate landform: " + simplifiedPath.PointCount + " points");
                    continue;
                }

                SKRect bounds = simplifiedPath.Bounds;

                if (bounds.Width < MinimumIslandWidth || bounds.Height < MinimumIslandHeight)
                {
                    //Debug.WriteLine(
                    //    $"Discarding degenerate landform: " +
                    //    $"{bounds.Width:F1} x {bounds.Height:F1}");

                    continue;
                }

                lf.ReplaceGeometry(simplifiedPath);

                lf.EndInteractive();

                command.RegisterNewLandform(lf);
            }

            // merge pass to ensure that any overlapping landforms are merged into a single landform.

            LandformPanelViewModel.MergeOverlappingLandforms(command, landformLayer);

            _editor.CommandService.ActiveCommands.Execute(command);

            generationResult.Dispose();
        }

        private void CreateLandformsFromWorldGenerationResult(
            WorldGenerationResult generationResult)
        {
            if (_editor.CommandService == null)
            {
                throw new InvalidOperationException(
                    "The editor command service is not available.");
            }

            RealmStudioMap map = _editor.Scene!.Map;

            MapLayer landformLayer =
                MapBuilder.GetMapLayerByIndex(
                    map,
                    MapBuilder.LANDFORMLAYER);

            MapLayer landDrawingLayer =
                MapBuilder.GetMapLayerByIndex(
                    map,
                    MapBuilder.LANDDRAWINGLAYER);


            var command = new Cmd_ModifyLandforms(landformLayer);

            foreach (LandformGenerationResult result
                     in generationResult.Landforms)
            {
                Landform lf = new();
                ApplyCurrentSettings(lf);

                lf.TerrainType = result.TerrainType;

                using var simplifiedPath = Utilities.SimplifyPath(result.Geometry);

                //Debug.WriteLine(
                //    $"Landform geometry: {result.Geometry.PointCount:N0} -> " +
                //    $"{simplifiedPath.PointCount:N0} points");

                if (simplifiedPath.PointCount < MinimumLandformPointCount)
                {
                    //Debug.WriteLine("Discarding degenerate landform: " + simplifiedPath.PointCount + " points");
                    continue;
                }

                SKRect bounds = simplifiedPath.Bounds;

                if (bounds.Width < MinimumIslandWidth || bounds.Height < MinimumIslandHeight)
                {
                    //Debug.WriteLine(
                    //    $"Discarding degenerate landform: " +
                    //    $"{bounds.Width:F1} x {bounds.Height:F1}");

                    continue;
                }

                lf.ReplaceGeometry(simplifiedPath);

                lf.EndInteractive();

                command.RegisterNewLandform(lf);
            }


            // merge pass to ensure that any overlapping landforms are merged into a single landform.

            LandformPanelViewModel.MergeOverlappingLandforms(command, landformLayer);

            _editor.Scene!.MarkLandClipPathModified();

            landformLayer.InvalidateAllTiles();
            landDrawingLayer.InvalidateAllTiles();

            _editor.CommandService.ActiveCommands.Execute(command);

            generationResult.Dispose();
        }

        private void ApplyCurrentSettings(Landform landform)
        {
            string hatchTextureId =
                _assetManager.GetByName(
                    AssetType.HatchTexture,
                    "Random Hatch")[0].Id;

            string dashTextureId =
                _assetManager.GetByName(
                    AssetType.HatchTexture,
                    "Watercolor Dashes")[0].Id;

            landform.Shading = new LandformShadingSettings
            {
                UseTextureBackground = TextureFill,
                LandformBackgroundColor = LandformBackgroundColor.ToSKColor(),
                LandformOutlineColor = LandformOutlineColor.ToSKColor(),
                LandformTextureId = TextureBrowser.SelectedAssetId,
                LandformTextureScale = 1.0f,
                LandformTextureMirror = false,
                LandformOutlineWidth = LandformOutlineWidth,
                LandShadingDepth = LandformShadingDepth
            };

            landform.Coastline = new CoastlineSettings
            {
                CoastlineStyle = SelectedCoastlineStyle,
                EffectDistance = CoastlineEffectDistance,
                CoastlineColor = CoastlineColor.ToSKColor(),
                HatchTextureId = hatchTextureId,
                DashTextureId = dashTextureId
            };

            landform.ResolveAssets(_assetManager);
        }


        // paint
        public ICommand PaintBrushCommand => new RelayCommand(() =>
        {
            _mainWindowViewModel.PaintService.Settings.BrushSize = PaintBrushSize;
            _mainWindowViewModel.PaintService.Settings.SelectedColor = PaintingColor;

            _editor.SetActiveDrawingLayer(MapBuilder.GetMapLayerByIndex(_editor.Scene!.Map, MapBuilder.LANDDRAWINGLAYER));
            _editor.SetDrawingMode(MapDrawingMode.DrawingPaint);
            _editor.ActivateTool(EditorToolType.PaintTool);
        });

        public ICommand ErasePaintCommand => new RelayCommand(() =>
        {
            _mainWindowViewModel.PaintService.Settings.BrushSize = PaintBrushSize;

            _editor.SetActiveDrawingLayer(MapBuilder.GetMapLayerByIndex(_editor.Scene!.Map, MapBuilder.LANDDRAWINGLAYER));
            _editor.SetDrawingMode(MapDrawingMode.LandErase);
            _editor.ActivateTool(EditorToolType.PaintTool);
        });

        public ICommand SelectPaletteColorCommand => new RelayCommand(SelectPaletteColor =>
        {
            if (SelectPaletteColor is SKColor color)
            {
                PaintingColor = color;
            }
        });

        // -------------------------------------------------
        // Merging/splitting landforms
        // -------------------------------------------------

        public static void MergeOverlappingLandforms(
            Cmd_ModifyLandforms modifyCommand,
            MapLayer layer)
        {
            ArgumentNullException.ThrowIfNull(modifyCommand);
            ArgumentNullException.ThrowIfNull(layer);

            // The generated landforms are the seeds of the consolidation.
            var group = new HashSet<Landform>(
                modifyCommand.NewLandforms.Where(IsUsableLandform));

            if (group.Count == 0)
                return;

            // Expand the group to include existing landforms connected to
            // the generated group by one or more overlaps.
            bool groupExpanded;

            do
            {
                groupExpanded = false;

                foreach (var shape in layer.Shapes)
                {
                    if (shape is not Landform candidate)
                        continue;

                    if (group.Contains(candidate) ||
                        modifyCommand.IsRemoved(candidate) ||
                        !IsUsableLandform(candidate))
                    {
                        continue;
                    }

                    if (group.Any(member => PathsOverlap(
                            member.HitPath,
                            candidate.HitPath)))
                    {
                        group.Add(candidate);
                        groupExpanded = true;
                    }
                }
            }
            while (groupExpanded);

            // Consolidate all overlapping pairs in the connected group.
            // Restart after every merge because the survivor's geometry changes.
            var workingSet = group.ToList();

            bool merged;

            do
            {
                merged = false;

                for (int i = 0; i < workingSet.Count && !merged; i++)
                {
                    Landform first = workingSet[i];

                    if (!IsUsableLandform(first))
                        continue;

                    for (int j = i + 1; j < workingSet.Count; j++)
                    {
                        Landform second = workingSet[j];

                        if (!IsUsableLandform(second))
                            continue;

                        if (!PathsOverlap(first.HitPath, second.HitPath))
                            continue;

                        Landform survivor = ChooseSurvivor(first, second);
                        Landform absorbed = survivor == first ? second : first;

                        // Resolve classification before modifying either landform.
                        LandformTerrainType terrainType =
                            ResolveMergedTerrainType(survivor, absorbed);

                        using SKPath? unionPath =
                            survivor.HitPath.Op(
                                absorbed.HitPath,
                                SKPathOp.Union);

                        if (unionPath == null || unionPath.IsEmpty)
                            continue;

                        // Existing survivors need their original state captured
                        // before their geometry or classification is changed.
                        if (!modifyCommand.IsNew(survivor))
                            modifyCommand.CaptureBefore(survivor);

                        survivor.RestoreGeometry(unionPath);

                        survivor.TerrainType = terrainType;

                        survivor.InvalidateRenderCache();

                        modifyCommand.RegisterRemovedLandform(absorbed);

                        workingSet.Remove(absorbed);

                        merged = true;
                        break;
                    }
                }
            }
            while (merged);
        }

        private static LandformTerrainType ResolveMergedTerrainType(
            Landform survivor,
            Landform absorbed)
        {
            if (survivor.TerrainType == LandformTerrainType.Unclassified)
                return absorbed.TerrainType;

            return survivor.TerrainType;
        }

        private static bool IsUsableLandform(Landform landform)
        {
            return landform.HitPath != null &&
                   !landform.HitPath.IsEmpty &&
                   landform.HitPath.PointCount > 0;
        }

        private static bool PathsOverlap(SKPath firstPath, SKPath secondPath)
        {
            if (firstPath.IsEmpty || secondPath.IsEmpty)
                return false;

            if (!firstPath.Bounds.IntersectsWith(secondPath.Bounds))
                return false;

            using SKPath intersection = new();

            bool succeeded = firstPath.Op(
                secondPath,
                SKPathOp.Intersect,
                intersection);

            if (!succeeded)
            {
                succeeded = secondPath.Op(
                    firstPath,
                    SKPathOp.Intersect,
                    intersection);
            }

            if (succeeded && !intersection.IsEmpty)
                return true;

            // Try the raster test whenever PathOps doesn't find an intersection.
            return RasterPathsOverlap(firstPath, secondPath);
        }

        private static Landform ChooseSurvivor(Landform first, Landform second)
        {
            bool firstHasDescription =
                !string.IsNullOrWhiteSpace(first.LandformName) ||
                !string.IsNullOrWhiteSpace(first.LandformDescription);

            bool secondHasDescription =
                !string.IsNullOrWhiteSpace(second.LandformName) ||
                !string.IsNullOrWhiteSpace(second.LandformDescription);

            // Prefer the landform that already has descriptive information.
            if (firstHasDescription != secondHasDescription)
                return firstHasDescription ? first : second;

            // If both or neither have descriptive information, retain
            // the landform with the larger filled geometry.
            double firstArea = EstimateFilledArea(first.HitPath);
            double secondArea = EstimateFilledArea(second.HitPath);

            return firstArea >= secondArea ? first : second;
        }

        private static double EstimateFilledArea(SKPath path)
        {
            if (path.IsEmpty)
                return 0.0;

            SKRect bounds = path.Bounds;

            if (bounds.Width <= 0f || bounds.Height <= 0f)
                return 0.0;

            const int maximumDimension = 256;

            float scale = maximumDimension /
                Math.Max(bounds.Width, bounds.Height);

            int width = Math.Max(
                1,
                (int)MathF.Ceiling(bounds.Width * scale));

            int height = Math.Max(
                1,
                (int)MathF.Ceiling(bounds.Height * scale));

            using SKBitmap bitmap = new(
                new SKImageInfo(
                    width,
                    height,
                    SKColorType.Gray8,
                    SKAlphaType.Opaque));

            using (SKCanvas canvas = new(bitmap))
            using (SKPaint paint = new())
            {
                canvas.Clear(SKColors.Black);

                // Scale first, then translate, so the path bounds map
                // to the local bitmap coordinates.
                canvas.Scale(scale);
                canvas.Translate(-bounds.Left, -bounds.Top);

                paint.Color = SKColors.White;
                paint.Style = SKPaintStyle.Fill;
                paint.IsAntialias = false;

                canvas.DrawPath(path, paint);
                canvas.Flush();
            }

            long filledPixels = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (bitmap.GetPixel(x, y).Red > 0)
                        filledPixels++;
                }
            }

            return filledPixels / ((double)scale * scale);
        }

        private static bool RasterPathsOverlap(SKPath firstPath, SKPath secondPath)
        {
            if (firstPath.IsEmpty || secondPath.IsEmpty)
                return false;

            SKRect firstBounds = firstPath.Bounds;
            SKRect secondBounds = secondPath.Bounds;

            float overlapLeft =
                Math.Max(firstBounds.Left, secondBounds.Left);

            float overlapTop =
                Math.Max(firstBounds.Top, secondBounds.Top);

            float overlapRight =
                Math.Min(firstBounds.Right, secondBounds.Right);

            float overlapBottom =
                Math.Min(firstBounds.Bottom, secondBounds.Bottom);

            if (overlapRight <= overlapLeft ||
                overlapBottom <= overlapTop)
            {
                return false;
            }

            int left = (int)Math.Floor(overlapLeft);
            int top = (int)Math.Floor(overlapTop);
            int right = (int)Math.Ceiling(overlapRight);
            int bottom = (int)Math.Ceiling(overlapBottom);

            int width = right - left;
            int height = bottom - top;

            if (width <= 0 || height <= 0)
                return false;

            using SKBitmap firstMask =
                RasterizePath(firstPath, left, top, width, height);

            using SKBitmap secondMask =
                RasterizePath(secondPath, left, top, width, height);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (firstMask.GetPixel(x, y).Red > 0 &&
                        secondMask.GetPixel(x, y).Red > 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static SKBitmap RasterizePath(
            SKPath path,
            int left,
            int top,
            int width,
            int height)
        {
            SKBitmap bitmap = new(
                new SKImageInfo(
                    width,
                    height,
                    SKColorType.Gray8,
                    SKAlphaType.Opaque));

            using (SKCanvas canvas = new(bitmap))
            using (SKPaint paint = new())
            {
                canvas.Clear(SKColors.Black);

                // Convert world coordinates to local mask coordinates.
                canvas.Translate(-left, -top);

                paint.Color = SKColors.White;
                paint.Style = SKPaintStyle.Fill;
                paint.IsAntialias = false;

                canvas.DrawPath(path, paint);
                canvas.Flush();
            }

            return bitmap;
        }

        public void ProcessPotentialSplit(Landform lf, Cmd_ModifyLandforms modifyCommand)
        {
            if (lf.HitPath.IsEmpty)
            {
                modifyCommand.RegisterRemovedLandform(lf);
                return;
            }

            var contours = RealmStudioShapeRenderingLib.Utilities.ExtractContours(lf.HitPath);

            if (contours.Count <= 1)
            {
                return;
            }

            const float minArea = MinimumIslandArea;
            var validContours = new List<SKPath>();

            foreach (var contour in contours)
            {
                float area = ComputeArea(contour);
                if (area >= minArea)
                {
                    validContours.Add(contour);
                }
            }

            if (validContours.Count == 0)
            {
                modifyCommand.RegisterRemovedLandform(lf);
                return;
            }

            if (validContours.Count == 1)
            {
                lf.ReplaceGeometry(validContours[0]);
                return;
            }

            // TRUE SPLIT

            lf.EndInteractive();
            modifyCommand.RegisterRemovedLandform(lf);

            foreach (var contour in validContours)
            {
                var newLand = new Landform();
                newLand.CloneSettingsFrom(lf);

                newLand.ResolveAssets(_mainWindowViewModel.AssetManager);

                newLand.ReplaceGeometry(contour);
                newLand.EndInteractive();

                modifyCommand.RegisterNewLandform(newLand);

                newLand.InvalidateRenderCache();
            }
        }

        private static float ComputeArea(SKPath path)
        {
            if (path == null || path.IsEmpty)
                return 0f;

            float totalArea = 0f;

            using var measure = new SKPathMeasure(path, false);

            const int sampleCount = 64;
            var points = new SKPoint[sampleCount];

            do
            {
                float length = measure.Length;

                if (length <= 0f)
                    continue;

                for (int i = 0; i < sampleCount; i++)
                {
                    float distance = length * i / (sampleCount - 1);
                    measure.GetPosition(distance, out points[i]);
                }

                totalArea += Math.Abs(Shoelace(points));

            } while (measure.NextContour());

            return totalArea;
        }

        private static float Shoelace(ReadOnlySpan<SKPoint> pts)
        {
            if (pts.Length < 3)
                return 0f;

            float area = 0f;

            for (int i = 0; i < pts.Length; i++)
            {
                var p1 = pts[i];
                var p2 = pts[(i + 1) % pts.Length];

                area += (p1.X * p2.Y) - (p2.X * p1.Y);
            }

            return area * 0.5f;
        }
    }

    public interface ILandformSettings
    {
        int LandformBrushSize { get; }
        GeneratedLandformType SelectedLandformType { get; }
        LandformCoastlineStyle SelectedCoastlineStyle { get; }
        int CoastlineEffectDistance { get; }
        int LandformShadingDepth { get; }
        Color LandformOutlineColor { get; }
        int LandformOutlineWidth { get; }
        Color LandformBackgroundColor { get; }
        Color CoastlineColor { get; }
        bool TextureFill { get; }
        string? LandformTextureId { get; }
        int LandformEraserSize { get; }
    }
}
