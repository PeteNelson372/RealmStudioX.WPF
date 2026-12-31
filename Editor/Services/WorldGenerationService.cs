using RealmStudioShapeRenderingLib;
using RealmStudioX.Core;
using RealmStudioX.Infrastructure;
using RealmStudioX.WorldGeneration.HeightMapGeneration;
using RealmStudioX.WorldGeneration.LandformGeneration;
using RealmStudioX.WorldGeneration.WorldGeneration;
using RealmStudioX.WPF.Editor.UserInterface;
using RealmStudioX.WPF.ViewModels.Controls;
using RealmStudioX.WPF.ViewModels.Dialogs;
using RealmStudioX.WPF.ViewModels.Infrastructure;
using RealmStudioX.WPF.ViewModels.Main;
using RealmStudioX.WPF.ViewModels.Panels;
using RealmStudioX.WPF.Views.Dialogs;
using SkiaSharp;
using SkiaSharp.Views.WPF;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Application = System.Windows.Application;
using Point = System.Windows.Point;

namespace RealmStudioX.WPF.Editor.Services
{
    public class WorldGenerationService : ViewModelBase
    {
        private readonly MainWindowViewModel _mainWindowViewModel;
        private readonly EditorController _editor;

        private readonly AssetManager _assetManager;

        private AssetBrowserViewModel TextureBrowser { get; }

        private const float MinimumIslandWidth = 5f;
        private const float MinimumIslandHeight = 5f;

        private const int MinimumLandformPointCount = 5; // minimum number of points in a landform's geometry path to be considered valid

        private WorldGenerationViewModel _worldGenerationViewModel;

        public WorldGenerationViewModel WorldGenerationViewModel => _worldGenerationViewModel;

        private CancellationTokenSource? _worldGenerationCancellation;

        public WorldGenerationService(MainWindowViewModel mainViewModel, EditorController editor, AssetManager assetManager)
        {
            _mainWindowViewModel = mainViewModel;
            _editor = editor;
            _assetManager = assetManager;

            var browser = new AssetBrowser(_assetManager, AssetType.LandTexture);
            TextureBrowser = new AssetBrowserViewModel(browser);

            _worldGenerationViewModel = new();
        }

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

        public ICommand CancelWorldGenerationCommand => new RelayCommand(() =>
        {
            _worldGenerationCancellation?.Cancel();
        });

        public async Task GenerateWorldAsync()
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

            WorldGenerationDialog worldDlg = new(WorldGenerationViewModel);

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

                ILandformSettings landformSettings = _mainWindowViewModel.LandformViewModel;

                // Apply generated geometry to the map on the UI thread.
                // This commits the generated landforms through the existing
                // undoable command workflow.
                CreateLandformsFromWorldGenerationResult(generationResult, landformSettings);
                generationResult = null;

                if (settings.GenerateHeightMap)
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
                            landformLayer,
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

                    progressWindow.UpdateProgress(new WorldGenerationProgress
                    {
                        Phase = WorldGenerationPhase.CellGridGeneration,
                        Message = "Generating map cell grid...",
                        CompletedSteps = 0,
                        TotalSteps = 1
                    });

                    SpatialCellGridSettings gridSettings = new();

                    SpatialCellGrid cellGrid = SpatialCellGridGenerator.Generate(
                        landformLayer,
                        _editor.Scene!.Map.MapWidth,
                        _editor.Scene!.Map.MapHeight,
                        gridSettings,
                        heightMap,
                        cancellationSource.Token);

                    _editor.Scene!.Map.SpatialCellGrid = cellGrid;

                    progressWindow.UpdateProgress(new WorldGenerationProgress
                    {
                        Phase = WorldGenerationPhase.CellGridGeneration,
                        Message = "Map cell grid generation complete.",
                        CompletedSteps = 1,
                        TotalSteps = 1
                    });

                    string cellDebugImgFile = Path.Combine(
                        Environment.GetFolderPath(
                            Environment.SpecialFolder.Desktop),
                        "SpatialCellGrid.png");

                    SpatialCellGridDiagnostics.SavePng(
                        cellGrid,
                        cellDebugImgFile,
                        outputScale: 1.0f,
                        showSites: false,
                        showCentroids: false,
                        showCellIds: false);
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

        public void CreateLandformsFromWorldGenerationResult(WorldGenerationResult generationResult, ILandformSettings settings)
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
                ApplyCurrentSettings(lf, settings);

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

        public void CreateLandformFromGenerationResult(LandformGenerationResult generationResult, ILandformSettings settings)
        {
            if (_editor.CommandService == null)
            {
                throw new InvalidOperationException(
                    "The editor command service is not available.");
            }

            RealmStudioMap map = _editor.Scene!.Map;

            MapLayer landformLayer = MapBuilder.GetMapLayerByIndex(map, MapBuilder.LANDFORMLAYER);

            Landform lf = new();

            ApplyCurrentSettings(lf, settings);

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

        public void CreateLandformsFromGroupGenerationResult(
            LandformGroupGenerationResult generationResult, ILandformSettings settings)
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

                ApplyCurrentSettings(lf, settings);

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

        private void ApplyCurrentSettings(Landform landform, ILandformSettings settings)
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
                UseTextureBackground = settings.TextureFill,
                LandformBackgroundColor = settings.LandformBackgroundColor.ToSKColor(),
                LandformOutlineColor = settings.LandformOutlineColor.ToSKColor(),
                LandformTextureId = TextureBrowser.SelectedAssetId,
                LandformTextureScale = 1.0f,
                LandformTextureMirror = false,
                LandformOutlineWidth = settings.LandformOutlineWidth,
                LandShadingDepth = settings.LandformShadingDepth
            };

            landform.Coastline = new CoastlineSettings
            {
                CoastlineStyle = settings.SelectedCoastlineStyle,
                EffectDistance = settings.CoastlineEffectDistance,
                CoastlineColor = settings.CoastlineColor.ToSKColor(),
                HatchTextureId = hatchTextureId,
                DashTextureId = dashTextureId
            };

            landform.ResolveAssets(_assetManager);
        }
    }
}
