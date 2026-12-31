using RealmStudioImageAnalysisLib;
using RealmStudioShapeRenderingLib;
using RealmStudioShapeRenderingLib.Logging;
using RealmStudioX.Core;
using RealmStudioX.Infrastructure;
using RealmStudioX.WPF.Editor;
using RealmStudioX.WPF.Editor.Services;
using RealmStudioX.WPF.Editor.Tools;
using RealmStudioX.WPF.Editor.UserInterface;
using RealmStudioX.WPF.EditorUtilities;
using RealmStudioX.WPF.Models.Map;
using RealmStudioX.WPF.Models.Startup;
using RealmStudioX.WPF.Models.UserInterface;
using RealmStudioX.WPF.ViewModels.Controls;
using RealmStudioX.WPF.ViewModels.Dialogs;
using RealmStudioX.WPF.ViewModels.Infrastructure;
using RealmStudioX.WPF.ViewModels.Panels;
using RealmStudioX.WPF.Views.Celestial;
using RealmStudioX.WPF.Views.Dialogs;
using SkiaSharp;
using SkiaSharp.Views.WPF;
using System.IO;
using System.Windows.Input;
using Application = System.Windows.Application;
using Cursors = System.Windows.Input.Cursors;

namespace RealmStudioX.WPF.ViewModels.Main
{
    public class MainWindowViewModel : ViewModelBase
    {
        public static App RealmStudioApp => (App)Application.Current;

        private readonly MainWindow _mainWindow;
        public static WindowManager WindowManager => ((App)Application.Current).WindowManager;

        private readonly EditorController _editor;

        public EditorController Editor
        {
            get { return _editor; }
        }

        private readonly ProjectManager _projectManager;

        public ProjectManager ProjectManager
        {
            get => _projectManager;
        }

        private readonly AssetManager _assetManager;

        public AssetManager AssetManager => _assetManager;

        private readonly FontManager _fontManager;

        public FontManager FontManager => _fontManager;

        public readonly ThemeManager _themeManager;
        public ThemeManager ThemeManager => _themeManager;

        private SKRect _viewPortSize = SKRect.Empty;

        public double ViewportPixelWidth => _viewPortSize.Width;
        public double ViewportPixelHeight => _viewPortSize.Height;

        public ProjectPanelViewModel ProjectViewModel { get; }

        public BackgroundPanelViewModel BackgroundViewModel { get; }

        public OceanPanelViewModel OceanViewModel { get; }

        public LandformPanelViewModel LandformViewModel { get; }

        public HeightMapPanelViewModel HeightMapViewModel { get; }

        public WaterPanelViewModel WaterViewModel { get; }

        public PathPanelViewModel PathViewModel { get; }

        public SymbolsPanelViewModel SymbolsViewModel {  get; }

        public LabelsPanelViewModel LabelsViewModel { get; }

        public OverlaysPanelViewModel OverlaysViewModel { get; }

        public FontSelectionViewModel FontPanelViewModel { get; }

        public MapScaleViewModel ScaleViewModel { get; }

        public RegionPanelViewModel RegionViewModel { get; }

        public DrawingPanelViewModel DrawingViewModel { get; }

        public ImportPanelViewModel ImportViewModel { get; }

        public NameGenConfigViewModel NameGenConfigViewModel { get; }

        public CommandService CommandService { get; }

        public RecoveryService RecoveryService { get; }

        public SelectionService SelectionService { get; }

        public PaintService PaintService { get; }

        public LayoutService LayoutService { get; }

        public LayoutPathTool LayoutTool { get; }

        public LayoutOptions Layout { get; }

        public ExportService ExportService { get; }

        public MapObjectDescriptionService MapObjectDescriptionService { get; }

        public HeightMapManager HeightMapManager { get; }

        public LandformPerimeterExtractionService PerimeterExtractionService { get; }

        public CelestialTextureResolver CelestialTextureResolver { get; }

        public WorldGenerationService WorldGenerationService { get; }

        public event Action? RequestOpenNameGeneratorConfig;

        public MainWindowViewModel(MainWindow mainWindow, EditorController editor, AssetManager assetManager, FontManager fontManager, ThemeManager themeManager)
        {
            _mainWindow = mainWindow;
            _editor = editor;
            _assetManager = assetManager;
            _fontManager = fontManager;
            _projectManager = new();

            CommandService = new(_projectManager.ProjectCommands, _editor.Commands);

            RecoveryService = new RecoveryService();

            ((App)Application.Current).RecoveryService = RecoveryService;

            Editor.SetCommandService(CommandService);

            CommandService.HasSavedChangesUpdate += RecoveryService.HasSavedChangesUpdate;

            SelectionService = new();

            Editor.SetSelectionService(SelectionService);
            
            PaintService = new(_assetManager, _editor, CommandService);

            Editor.SetPaintService(PaintService);

            LayoutService = new(this, Editor, SelectionService, CommandService);

            LayoutTool = new(Editor);
            Editor.SetLayoutTool(LayoutTool);
            Editor.SetLayoutService(LayoutService);

            ExportService = new(Editor);

            _themeManager = themeManager;

            MapObjectDescriptionService = new();

            Editor.SetMapObjectDescriptionService(MapObjectDescriptionService);

            // instantiate ViewModels for the panels; when adding a view model
            // remember to add a reference to it on the TabItem <panel:...> in MainTabs.xaml
            // and in MainWindow.xaml.cs ShowToolPanel() method

            // Project Panel
            ProjectViewModel = new ProjectPanelViewModel(this, _editor, _projectManager, MapObjectDescriptionService);

            // Background Panel
            BackgroundViewModel = new BackgroundPanelViewModel(_editor, _assetManager);

            // Ocean Panel
            OceanViewModel = new OceanPanelViewModel(this, _editor, _assetManager);

            // Landform Panel
            LandformViewModel = new LandformPanelViewModel(this,_editor, _assetManager);

            // Height Map Panel
            HeightMapViewModel = new HeightMapPanelViewModel(this);

            // Water Body Panel
            WaterViewModel = new WaterPanelViewModel(this, _editor, _assetManager);

            // Path Panel
            PathViewModel = new PathPanelViewModel(_editor, _assetManager);

            // Symbols Panel
            SymbolsViewModel = new SymbolsPanelViewModel(_editor, _assetManager);

            // Labels Panel
            LabelsViewModel = new LabelsPanelViewModel(this, _editor, _assetManager);

            // Overlays Panel
            OverlaysViewModel = new OverlaysPanelViewModel(_editor, _assetManager);

            // Font Panel (Font selection control)
            FontPanelViewModel = new FontSelectionViewModel(this, _fontManager);

            // Map Scale Control
            ScaleViewModel = new MapScaleViewModel(_editor);

            // Regions Panel
            RegionViewModel = new RegionPanelViewModel(_editor, _assetManager);

            // Drawing Panel
            DrawingViewModel = new DrawingPanelViewModel(this, _editor, _assetManager);

            ImportViewModel = new ImportPanelViewModel(this);

            NameGenConfigViewModel = new NameGenConfigViewModel(this);

            Layout = new LayoutOptions();

            HeightMapManager = new HeightMapManager(HeightMapViewModel);

            PerimeterExtractionService = new LandformPerimeterExtractionService();

            CelestialTextureResolver = new CelestialTextureResolver(this);

            WorldGenerationService = new WorldGenerationService(this, _editor, _assetManager);

            _editor.SetLabelsViewModel(LabelsViewModel);

            MapName = "Default";
        }

        // -------------------------
        // UI State
        // -------------------------

        private RenderContext? _renderContext;
        public RenderContext? RenderContext
        {
            get => _renderContext;
            set => _renderContext = value;
        }

        private int _selectedTabIndex = -1;

        public int SelectedTabIndex
        {
            get
            {
                return _selectedTabIndex;
            }

            set
            {
                _selectedTabIndex = value;
                OnPropertyChanged();
                CommandService.ProjectPanelSelected = _selectedTabIndex == 0;
            }
        }

        public bool AutoSaveEnabled
        {
            get => RecoveryService.AutoSaveEnabled;
            set => RecoveryService.AutoSaveEnabled = value;
        }

        private string _mapName = string.Empty;
        public string MapName
        {
            get => _mapName;
            set => SetProperty(ref _mapName, value);
        }

        private string _mapSizeLabel = string.Empty;
        public string MapSizeLabel
        {
            get => _mapSizeLabel;
            set => SetProperty(ref _mapSizeLabel, value);
        }

        private string _zoomLevelLabel = string.Empty;
        public string ZoomLevelLabel
        {
            get => _zoomLevelLabel;
            set => SetProperty(ref _zoomLevelLabel, value);
        }

        private string _drawingModeLabel = string.Empty;
        public string DrawingModeLabel
        {
            get => _drawingModeLabel;
            set => SetProperty(ref _drawingModeLabel, value);
        }

        private string _drawingLayerLabel = string.Empty;
        public string DrawingLayerLabel
        {
            get => _drawingLayerLabel;
            set => SetProperty(ref _drawingLayerLabel, value);
        }

        private string _drawingPointLabel = string.Empty;
        public string DrawingPointLabel
        {
            get => _drawingPointLabel;
            set => SetProperty(ref _drawingPointLabel, value);
        }

        private string _cursorPointLabel = string.Empty;
        public string CursorPointLabel
        {
            get => _cursorPointLabel;
            set => SetProperty(ref _cursorPointLabel, value);
        }

        private bool _renderHeightMap = false;
        public bool RenderHeightMap
        {
            get => _renderHeightMap;
            set
            {
                if (_renderHeightMap == value)
                    return;

                _renderHeightMap = value;

                if (_renderHeightMap)
                {
                    // build the heightmap overlay
                    Editor.Scene?.BuildHeightMapOverlay();
                }
                else
                {
                    Editor.Scene?.ClearHeightMapOverlay();
                }

                OnPropertyChanged();
            }
        }

        private bool _showImportPanel = false;
        public bool ShowImportPanel
        {
            get => _showImportPanel;
            set
            {
                if (_showImportPanel == value)
                    return;

                _showImportPanel = value;

                OnPropertyChanged();
            }
        }

        public double MaxScrollX =>
            _editor.Scene?.Map == null ? 0: _editor.Scene.Map.MapWidth * Zoom;

        public double MaxScrollY =>
            _editor.Scene?.Map == null ? 0: _editor.Scene.Map.MapHeight * Zoom;

        public double Zoom
        {
            get => _editor.Scene?.Camera.Zoom ?? 1.0;
            set
            {
                if (_editor.Scene == null || _editor.Scene.Camera == null)
                    return;

                var camera = _editor.Scene.Camera;

                // clamp to 10% to 800%
                value = Math.Clamp(value, 0.1, 8.0);

                if (Math.Abs(camera.Zoom - value) < 0.0001)
                    return;

                camera.SetZoom((float)value, _editor.Scene.Map.MapWidth, _editor.Scene.Map.MapHeight);

                // Notify UI that Zoom changed
                OnPropertyChanged(nameof(Zoom));
                OnPropertyChanged(nameof(MaxScrollX));
                OnPropertyChanged(nameof(MaxScrollY));

                UpdateZoomLabel(camera.Zoom);
            }
        }

        public void UpdateZoomLabel(double zoom)
        {
            ZoomLevelLabel = $"Zoom: {(int)(zoom * 100)}%";
        }

        public double ScrollX
        {
            get => -_editor.Scene?.Camera.Pan.X ?? 0;
            set
            {
                var cam = _editor.Scene?.Camera;

                if (cam == null)
                    return;

                var clamped = Math.Clamp(value, 0, MaxScrollX);

                cam.SetPan(new SKPoint(-(float)clamped, cam.Pan.Y),
                           _viewPortSize.Width, _viewPortSize.Height);

                OnPropertyChanged();
            }
        }

        public double ScrollY
        {
            get => -_editor.Scene?.Camera.Pan.Y ?? 0;

            set
            {
                var cam = _editor.Scene?.Camera;

                if (cam == null)
                    return;

                var clamped = Math.Clamp(value, 0, MaxScrollY);

                cam.SetPan(
                    new SKPoint(cam.Pan.X, -(float)clamped),
                    _viewPortSize.Width, _viewPortSize.Height);

                OnPropertyChanged();
            }
        }

        // ---------------------------------------------
        // Coordinate transforms
        // ---------------------------------------------

        public SKPoint ScreenToWorld(SKPoint screen)
        {
            var cam = Editor.Scene?.Camera;

            if (cam == null)
                return screen;

            return new SKPoint(
                (screen.X - cam.Pan.X) / cam.Zoom,
                (screen.Y - cam.Pan.Y) / cam.Zoom);
        }

        public SKPoint WorldToScreen(SKPoint world)
        {
            var cam = Editor.Scene?.Camera;

            if (cam == null)
                return world;

            return new SKPoint(
                world.X * cam.Zoom + cam.Pan.X,
                world.Y * cam.Zoom + cam.Pan.Y);
        }

        public SKRect WorldToScreen(SKRect world)
        {
            var cam = Editor.Scene?.Camera;

            if (cam == null)
                return world;

            return new SKRect(
                world.Left * cam.Zoom + cam.Pan.X,
                world.Top * cam.Zoom + cam.Pan.Y,
                world.Right * cam.Zoom + cam.Pan.X,
                world.Bottom * cam.Zoom + cam.Pan.Y);
        }

        // -------------------------
        // Commands (menu and buttons)
        // -------------------------

        public ICommand CheckForUpdatesCommand => new RelayCommand(() =>
        {
            MessageDialog dlg = MessageDialogFactory.InformationDialog("Update Available", "New version available. Please update to the latest version.");
            dlg.ShowDialog();
        });

        // -------------------------
        // New, Open, Save, Export, Exit Commands
        // -------------------------

        public ICommand NewOpenCommand => new RelayCommand(() =>
        {
            ShowCreateOpenDialog();
        });

        public void ShowCreateOpenDialog()
        {
            var dialog = new CreateOpenMapDialog();
            dialog.SetThemeManager(ThemeManager);

            var result = dialog.ShowDialog();

            if (result != true || dialog.ViewModel.Result == null)
            {
                return;
            }

            if ((bool)result)
            {
                CreateOpenPackageResult dlgResult = dialog.ViewModel.Result;

                if (dlgResult.CreationOperation == RealmCreationOperation.CreateProject)
                {
                    if (dlgResult.IsNew)
                    {
                        CreateRealmProject(dlgResult);
                    }
                    else
                    {
                        OpenRealmProject(dlgResult);
                    }
                }
            }
        }

        public ICommand SaveCommand => new RelayCommand(() =>
        {
            SaveRealmProject();
        });


        public ICommand ExportCommand => new RelayCommand(() =>
        {
            ExportDialog exportDlg = new();

            RealmExportViewModel realmExportVM = new(ExportService);

            exportDlg.DataContext = realmExportVM;

            var result = exportDlg.ShowDialog();

            if (result != null)
            {
                exportDlg.Close();
            }
        });

        public ICommand ExitCommand => new RelayCommand(() =>
        {
            if (!TryShutdown())
            {
                return;
            }

            Application.Current.Shutdown();
        });

        // -------------------------
        // Undo / Redo Commands
        // -------------------------

        public ICommand UndoCommand => new RelayCommand(() =>
        {
            CommandService.ActiveCommands.Undo();
        });

        public ICommand RedoCommand => new RelayCommand(() =>
        {
            CommandService.ActiveCommands.Redo();
        });

        // -------------------------
        // Cut, Copy, Paste, Clear Selection Commands
        // -------------------------

        public ICommand CutCommand => new RelayCommand(() =>
        {
            if (SelectionService.SelectedObjects.Count == 0)
            {
                return;
            }

            SelectionService.CopySelectedObjects();

            Cmd_CutObjects cutCmd = new(SelectionService.SelectedObjects, Editor.Scene!.Map);

            CommandService.ActiveCommands.Execute(cutCmd);

            CommandService.MarkMapModified();

            _mainWindow.SkiaControl?.Refresh();
        });

        public ICommand CopyCommand => new RelayCommand(() =>
        {
            SelectionService.CopySelectedObjects();
        });

        public ICommand PasteCommand => new RelayCommand(() =>
        {
            if (SelectionService.Clipboard == null || SelectionService.Clipboard.Items.Count == 0)
            {
                return;
            }

            Cmd_PasteObjects command = new(Editor.Scene!.Map, SelectionService.Clipboard, _editor.CurrentPointerState.WorldPoint);

            CommandService.ActiveCommands.Execute(command);

            SelectionService.SelectObjects(command.PastedObjects);

            CommandService.MarkMapModified();
            _editor.RequestRedraw();
        });

        public ICommand ClearSelectionCommand => new RelayCommand(() =>
        {
            SelectionService.ClearSelection();
        });

        // -------------------------
        // Change Map Size Command
        // -------------------------

        public ICommand ChangeMapSizeCommand => new RelayCommand(() =>
        {
            if (_editor.Scene == null || _editor.Scene.Map == null)
            {
                return;
            }

            var dialog = new ResizeMapDialog(_editor.Scene.Map);
            var result = dialog.ShowDialog();

            if (result == true)
            {
                // Handle the result of the resize operation
                ResizeMapResult? dlgResult = dialog.ViewModel.Result;

                if (dlgResult != null)
                {
                    dlgResult.SelectedArea = new SKRect(0, 0, _editor.Scene!.Map.MapWidth, _editor.Scene!.Map.MapHeight);
                    dlgResult.CreationOperation = RealmCreationOperation.ResizeMap;

                    RealmStudioMap? resizedMap = ProjectViewModel.CreateMapFromMap(dlgResult,
                        _editor.Scene!.Map,
                        true,
                        true,
                        true,
                        true,
                        true,
                        true,
                        true,
                        true,
                        true,
                        true,
                        true,
                        true);

                    if (ProjectViewModel.Project != null && resizedMap != null)
                    {
                        ProjectViewModel.ImportMapIntoProject(ProjectViewModel.Project, resizedMap);

                        CommandService.MarkProjectDataModified();
                        _projectManager.NotifyProjectChanged();
                    }
                }
            }
        });

        public ICommand CreateDetailMapCommand => new RelayCommand(() =>
        {
            if (_editor.ActiveEditorTool is SelectionTool selectionTool && selectionTool.SelectedArea != SKRect.Empty)
            {
                var dialog = new DetailMapDialog(_editor, _editor.Scene!.Map, selectionTool.SelectedArea);
                var result = dialog.ShowDialog();

                if (result == true)
                {
                    // create the detail map

                    // Handle the result of the resize operation
                    ResizeMapResult? dlgResult = dialog.ViewModel.Result;                   

                    if (dlgResult != null)
                    {
                        dlgResult.CreationOperation = RealmCreationOperation.DetailMap;

                        RealmStudioMap? detailMap = ProjectViewModel.CreateMapFromMap(dlgResult,
                            _editor.Scene!.Map,
                            dlgResult.IncludeTerrainSymbols,
                            dlgResult.IncludeVegetationSymbols,
                            dlgResult.IncludeStructureSymbols,
                            dlgResult.IncludeMarkerSymbols,
                            dlgResult.IncludeLabels,
                            dlgResult.IncludeBoxes,
                            dlgResult.IncludePaths,
                            dlgResult.IncludeScale,
                            dlgResult.IncludeGrid,
                            dlgResult.IncludeRegions,
                            dlgResult.IncludeDrawnShapes,
                            dlgResult.IncludeHeightMap);

                        if (ProjectViewModel.Project != null && detailMap != null)
                        {
                            ProjectViewModel.ImportMapIntoProject(ProjectViewModel.Project, detailMap);

                            CommandService.MarkProjectDataModified();
                            _projectManager.NotifyProjectChanged();
                        }
                    }
                }
            }

        });

        public ICommand ImportCommand => new RelayCommand(() =>
        {
            ShowImportPanel = !ShowImportPanel;

            if (ShowImportPanel && _editor.Scene != null)
            {
                try
                {
                    Mouse.OverrideCursor = Cursors.Wait;
                    _editor.SetDrawingMode(MapDrawingMode.ImportLandforms);
                }
                finally
                {
                    Mouse.OverrideCursor = null;
                }
            }
        });
        

        public ICommand DisplayHeightMapCommand => new RelayCommand(() =>
        {
            RenderHeightMap = !RenderHeightMap;

            if (RenderHeightMap && _editor.Scene != null && HeightMapViewModel.SelectedPalette != null)
            {
                try
                {
                    Mouse.OverrideCursor = Cursors.Wait;
                    _editor.SetDrawingMode(MapDrawingMode.HeightMapPaint);

                    HeightMapManager.InitializeHeightMapPanel(_editor.Scene.Map, HeightMapViewModel.SelectedPalette);
                }
                finally
                {
                    Mouse.OverrideCursor = null;
                }
            }
        });

        public ICommand SelectHeightMapPaletteCommand => new RelayCommand(() =>
        {
            if (_editor.Scene != null)
            {
                var dialog = new SelectHeightMapPaletteDialog(this.HeightMapViewModel);
                var result = dialog.ShowDialog();

                if (result == true)
                {
                    if (HeightMapViewModel.UserSelectedPalette != null)
                    {
                        // set the height map palette
                        HeightMapViewModel.SelectedPalette = HeightMapViewModel.UserSelectedPalette;

                    }
                }
            }
        });

        public ICommand DisplayWorldGlobeCommand => new RelayCommand(() =>
        {
            WorldGlobeViewer globeViewer = new(this);
            globeViewer.Show();
        });


        // -------------------------
        // Realm Properties
        // -------------------------

        public ICommand OpenRealmPropertiesCommand => new RelayCommand(() =>
        {
            ProjectViewModel.OpenProjectPropertiesDialog();
        });
       

        // -------------------------
        // Reload Assets
        // -------------------------

        public ICommand ReloadAssetsCommand => new RelayCommand(async () =>
        {
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                await AssetManager.LoadAsync();
            }
            finally
            {
                Mouse.OverrideCursor = null;
                MessageDialogFactory.InformationDialog("Assets Reloaded", "Assets have been reloaded.").ShowDialog();
            }
        });

        // -------------------------
        // Application Preferences
        // -------------------------

        public ICommand OpenPreferencesCommand => new RelayCommand(() =>
        {
            ApplicationPreferencesDialog preferencesDialog = new(this);
            preferencesDialog.ShowDialog();
        });

        // -------------------------
        // Name Generator Config
        // -------------------------

        public ICommand OpenNameGeneratorConfigCommand => new RelayCommand(() =>
        {
            RequestOpenNameGeneratorConfig?.Invoke();
        });

        // -------------------------
        // About
        // -------------------------

        public ICommand OpenAboutCommand => new RelayCommand(() =>
        {
            var dialog = new AboutDialog(this);
            dialog.ShowDialog();
        });

        // -------------------------
        // Open World Generation Dialog
        // -------------------------

        public ICommand OpenWorldGenerationDialogCommand => new RelayCommand(async () =>
        {
            SelectionService.ClearSelection();
            Editor.SetDrawingMode(MapDrawingMode.None);

            await WorldGenerationService.GenerateWorldAsync();
        });

        // -------------------------
        // Selection Commands
        // -------------------------

        public ICommand AreaSelectCommand => new RelayCommand(() =>
        {
            SelectionService.ClearSelection();
            Editor.SetDrawingMode(MapDrawingMode.RealmAreaSelect);
            _editor.ActivateTool(EditorToolType.SelectionTool);
        });

        public ICommand LassoSelectCommand => new RelayCommand(() =>
        {
            SelectionService.ClearSelection();
            Editor.SetDrawingMode(MapDrawingMode.RealmLassoSelect);
            _editor.ActivateTool(EditorToolType.SelectionTool);
        });

        public ICommand SelectRealmAreaCommand => new RelayCommand(() =>
        {
            SelectionService.ClearSelection();
            Editor.SetDrawingMode(MapDrawingMode.AreaSelection);
            _editor.ActivateTool(EditorToolType.SelectionTool);
        });


        // -------------------------
        // Open 3D Viewer Command
        // -------------------------

        public ICommand Open3DViewerCommand => new RelayCommand(() =>
        {
            ThreeDViewer threeDViewer = new();
            threeDViewer.Show();
        });

        

        // -------------------------
        // Reset Zoom Command
        // -------------------------

        public ICommand ResetZoomCommand => new RelayCommand(() =>
        {
            _editor.Scene?.Camera?.Reset(_editor.Scene.Map.MapWidth, _editor.Scene.Map.MapHeight);
        });

        // -------------------------
        // Properties Dialogs
        // -------------------------

        public bool ObjectPropertiesDialogButtonEnabled
        {
            get
            {
                return SelectionService.PropertiesPopupEnabled;
            }
        }

        public ICommand OpenObjectPropertiesDialogCommand => new RelayCommand(() =>
        {
            try
            {
                if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is Landform lf)
                {
                    OpenLandformPropertiesDialog(lf);
                }
                else if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is WaterSystem ws)
                {
                    OpenWaterSystemPropertiesDialog(ws);
                }
                else if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is Lake lake)
                {
                    OpenLakePropertiesDialog(lake);
                }
                else if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is River river)
                {
                    OpenRiverPropertiesDialog(river);
                }
                else if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is PaintedWaterBody waterBody)
                {
                    OpenWaterBodyPropertiesDialog(waterBody);
                }
                else if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is MapSymbol mapSymbol)
                {
                    OpenMapSymbolPropertiesDialog(mapSymbol);
                }
                else if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is MapRegion mapRegion)
                {
                    OpenMapRegionPropertiesDialog(mapRegion);
                }
                else if (SelectionService!.PrimarySelection != null && SelectionService.PrimarySelection!.ReferencedShape is MapPath mapPath)
                {
                    OpenMapPathPropertiesDialog(mapPath);
                }
            }
            finally
            {
            }
        });

        LandformProperties? _landformPropertiesDlg = null;

        private void OpenLandformPropertiesDialog(Landform lf)
        {
            try
            {
                _landformPropertiesDlg = new(lf, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _landformPropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseLandformProperties()
        {
            if (_landformPropertiesDlg != null)
            {
                _landformPropertiesDlg.Close();
                _landformPropertiesDlg = null;
            }
        }

        WaterSystemProperties? _waterSystemPropertiesDlg = null;

        private void OpenWaterSystemPropertiesDialog(WaterSystem ws)
        {
            try
            {
                _waterSystemPropertiesDlg = new(ws, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _waterSystemPropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseWaterSystemProperties()
        {
            if (_waterSystemPropertiesDlg != null)
            {
                _waterSystemPropertiesDlg.Close();
                _waterSystemPropertiesDlg = null;
            }
        }


        LakeProperties? _lakePropertiesDlg = null;

        private void OpenLakePropertiesDialog(Lake lake)
        {
            try
            {
                _lakePropertiesDlg = new(lake, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _lakePropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseLakeProperties()
        {
            if (_lakePropertiesDlg != null)
            {
                _lakePropertiesDlg.Close();
                _lakePropertiesDlg = null;
            }
        }

        RiverProperties? _riverPropertiesDlg = null;

        private void OpenRiverPropertiesDialog(River river)
        {
            try
            {
                _riverPropertiesDlg = new(river, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _riverPropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseRiverProperties()
        {
            if (_riverPropertiesDlg != null)
            {
                _riverPropertiesDlg.Close();
                _riverPropertiesDlg = null;
            }
        }

        WaterBodyProperties? _waterbodyPropertiesDlg = null;

        private void OpenWaterBodyPropertiesDialog(PaintedWaterBody waterBody)
        {
            try
            {
                _waterbodyPropertiesDlg = new(waterBody, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _waterbodyPropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseWaterBodyProperties()
        {
            if (_waterbodyPropertiesDlg != null)
            {
                _waterbodyPropertiesDlg.Close();
                _waterbodyPropertiesDlg = null;
            }
        }

        MapSymbolProperties? _mapSymbolPropertiesDlg = null;

        private void OpenMapSymbolPropertiesDialog(MapSymbol mapSymbol)
        {
            try
            {
                _mapSymbolPropertiesDlg = new(mapSymbol, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _mapSymbolPropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseMapSymbolProperties()
        {
            if (_mapSymbolPropertiesDlg != null)
            {
                _mapSymbolPropertiesDlg.Close();
                _mapSymbolPropertiesDlg = null;
            }
        }

        RegionProperties? _mapRegionPropertiesDlg = null;

        private void OpenMapRegionPropertiesDialog(MapRegion mapRegion)
        {
            try
            {
                _mapRegionPropertiesDlg = new(mapRegion, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _mapRegionPropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseMapRegionProperties()
        {
            if (_mapRegionPropertiesDlg != null)
            {
                _mapRegionPropertiesDlg.Close();
                _mapRegionPropertiesDlg = null;
            }
        }

        MapPathProperties? _mapPathPropertiesDlg = null;

        private void OpenMapPathPropertiesDialog(MapPath mapPath)
        {
            try
            {
                _mapPathPropertiesDlg = new(mapPath, this)
                {
                    Owner = System.Windows.Application.Current.MainWindow,
                };

                _mapPathPropertiesDlg.ShowDialog();
            }
            finally
            {
            }
        }

        public void CloseMapPathProperties()
        {
            if (_mapPathPropertiesDlg != null)
            {
                _mapPathPropertiesDlg.Close();
                _mapPathPropertiesDlg = null;
            }
        }

        // -------------------------
        // Layout Methods
        // -------------------------
        public ICommand AlignLeftCommand => new RelayCommand(() =>
        {
            LayoutService.AlignLeft();
        });

        public ICommand AlignCenterCommand => new RelayCommand(() =>
        {
            LayoutService.AlignCenter();
        });

        public ICommand AlignRightCommand => new RelayCommand(() =>
        {
            LayoutService.AlignRight();
        });

        public ICommand AlignTopCommand => new RelayCommand(() =>
        {
            LayoutService.AlignTop();
        });

        public ICommand AlignMiddleCommand => new RelayCommand(() =>
        {
            LayoutService.AlignMiddle();
        });

        public ICommand AlignBottomCommand => new RelayCommand(() =>
        {
            LayoutService.AlignBottom();
        });

        public ICommand LayoutOnPathCommand => new RelayCommand(() =>
        {
            LayoutService.LayoutOnPath();
        });

        public ICommand DrawPathCommand => new RelayCommand(() =>
        {
            _editor.SetDrawingMode(MapDrawingMode.DrawFreeformLayoutPath);
            _editor.ActivateTool(EditorToolType.LayoutPathTool);
        });

        public ICommand DrawArcCommand => new RelayCommand(() =>
        {
            _editor.SetDrawingMode(MapDrawingMode.DrawArcLayoutPath);
            _editor.ActivateTool(EditorToolType.LayoutPathTool);
        });

        private bool _applyToBackground = true;
        public bool ApplyToBackground
        {
            get => _applyToBackground;
            set
            {
                _applyToBackground = value;
                ThemeManager.ApplyToBackground = value;
            }
        }

        public bool ApplyToOcean
        {
            get => ThemeManager.ApplyToOcean;
            set
            {
                ThemeManager.ApplyToOcean = value;
            }
        }

         public bool ApplyToLandforms
        {
            get => ThemeManager.ApplyToLandforms;
            set
            {
                ThemeManager.ApplyToLandforms = value;
            }
        }

        public bool ApplyToFreshwater
        {
            get => ThemeManager.ApplyToFreshwater;
            set
            {
                ThemeManager.ApplyToFreshwater = value;
            }
        }

        public bool ApplyToPaths
        {
            get => ThemeManager.ApplyToPaths;
            set
            {
                ThemeManager.ApplyToPaths = value;
            }
        }

        public bool ApplyToSymbolColors
        {
            get => ThemeManager.ApplyToSymbolColors;
            set
            {
                ThemeManager.ApplyToSymbolColors = value;
            }
        }

        public bool ApplyToLabels
        {
            get => ThemeManager.ApplyToLabels;
            set
            {
                ThemeManager.ApplyToLabels = value;
            }
        }

        public bool ApplyToLabelPresets
        {
            get => ThemeManager.ApplyToLabelPresets;
            set
            {
                ThemeManager.ApplyToLabelPresets = value;
            }
        }

        private string? _selectedTheme;
        public string? SelectedTheme
        {
            get => _selectedTheme;
            set => SetProperty(ref _selectedTheme, value);
        }

        SaveApplyThemeDialog? saveApplyThemeDlg = null;

        public ICommand OpenThemeDialogCommand => new RelayCommand(() =>
        {
            saveApplyThemeDlg = new()
            {
                DataContext = this
            };

            saveApplyThemeDlg.ShowDialog();
        });

        public ICommand CancelThemeDialogCommand => new RelayCommand(() =>
        {
            saveApplyThemeDlg?.Close();
            saveApplyThemeDlg = null;
        });

        public ICommand ApplyThemeCommand => new RelayCommand(() =>
        {
            FindAndApplyTheme(SelectedTheme);

            saveApplyThemeDlg?.Close();
            saveApplyThemeDlg = null;
        });

        public ICommand CreateThemeCommand => new RelayCommand(() =>
        {
            ThemeNameDialog themeNameDialog = new()
            {
                DataContext = this
            };

            bool? result = themeNameDialog.ShowDialog();

            if (result == true)
            {
                if (!string.IsNullOrEmpty(SelectedTheme) && !ThemeManager.ThemeNames.Contains(SelectedTheme))
                {
                    if (UserInterfaceUtilities.IsValidFileName(SelectedTheme))
                    {
                        // create and save a new theme based on the current settings in the UI
                        MapTheme newTheme = new()
                        {
                            ThemeName = SelectedTheme,
                            IsDefaultTheme = false,
                            IsSystemTheme = false,
                            BackgroundTextureId = BackgroundViewModel.TextureBrowser.SelectedAssetId,
                            BackgroundTextureScale = BackgroundViewModel.TextureScale,
                            MirrorBackgroundTexture = BackgroundViewModel.MirrorTexture,
                            OceanTextureId = OceanViewModel.TextureBrowser.SelectedAssetId,
                            OceanTextureScale = OceanViewModel.TextureScale,
                            OceanTextureOpacity = OceanViewModel.TextureOpacity,
                            MirrorOceanTexture = OceanViewModel.MirrorTexture,
                            OceanColorOverlayEnabled = OceanViewModel.OceanColor.ToSKColor() != SKColors.Transparent,
                            OceanOverlayColor = OceanViewModel.OceanColor.ToSKColor(),
                            UseLandformTextureBackground = LandformViewModel.TextureFill,
                            LandformBackgroundColor = LandformViewModel.LandformBackgroundColor.ToSKColor(),
                            LandformOutlineColor = LandformViewModel.LandformOutlineColor.ToSKColor(),
                            LandformTextureId = LandformViewModel.TextureBrowser.SelectedAssetId,
                            LandformOutlineWidth = LandformViewModel.LandformOutlineWidth,
                            LandformShadingDepth = LandformViewModel.LandformShadingDepth,
                            CoastlineStyle = LandformViewModel.SelectedCoastlineStyle,
                            CoastlineEffectDistance = LandformViewModel.CoastlineEffectDistance,
                            EnableCoastlineBlur = true,
                            CoastlineColor = LandformViewModel.CoastlineColor.ToSKColor(),
                            ShorelineColor = WaterViewModel.ShorelineColor.ToSKColor(),
                            DeepWaterColor = WaterViewModel.DeepWaterColor.ToSKColor(),
                            ShallowWaterColor = WaterViewModel.ShallowWaterColor.ToSKColor(),
                            PathColor = PathViewModel.PathColor.ToSKColor(),
                            LabelFontFamily = LabelsViewModel.FontStyle.Family,
                            LabelFontSize = LabelsViewModel.FontStyle.Size,
                            LabelFontBold = LabelsViewModel.FontStyle.Bold,
                            LabelFontItalic = LabelsViewModel.FontStyle.Italic,
                            LabelColor = LabelsViewModel.LabelColor.ToSKColor(),
                            LabelOutlineColor = LabelsViewModel.OutlineColor.ToSKColor(),
                            LabelOutlineWidth = LabelsViewModel.OutlineWidth,
                            LabelGlowColor = LabelsViewModel.GlowColor.ToSKColor(),
                            LabelGlowStrength = (int)LabelsViewModel.GlowStrength,
                            VignetteColor = BackgroundViewModel.VignetteColor.ToSKColor(),
                            VignetteShape = BackgroundViewModel.VignetteType,
                            VignetteStrength = (int)BackgroundViewModel.VignetteStrength,
                            CustomSymbolColors = [SymbolsViewModel.SymbolColor1.ToSKColor(), SymbolsViewModel.SymbolColor2.ToSKColor(), SymbolsViewModel.SymbolColor3.ToSKColor()],
                        };

                        string themePath = Path.Combine(_themeManager.ThemesFolder, newTheme.ThemeName) + RealmStudioFileFormat.RealmStudioThemeExtension;

                        try
                        {
                            MapFileMethods.SerializeTheme(newTheme, themePath);
                            _themeManager.ThemeNames.Add(newTheme.ThemeName);
                            _themeManager.Themes.Add(newTheme);

                            MessageDialog dlg = MessageDialogFactory.InformationDialog("Theme Saved", $"Theme {newTheme.ThemeName} saved.");
                            dlg.ShowDialog();
                        }
                        catch (Exception ex)
                        {
                            MessageDialog dlg = MessageDialogFactory.ErrorDialog("Error Saving Theme", "An error occured saving the theme: " + ex.Message);
                            dlg.ShowDialog();
                        }
                    }
                }
            }
        });

        // -------------------------
        // Other Methods
        // -------------------------

        public static string GenerateName()
        {
            List<INameGenerator> generators = AssetManager.GetAllNameGenerators();

            string generatedName = string.Empty;

            if (generators.Count > 0)
            {
                int guardCount = 0;
                int maxTries = 100;

                while (string.IsNullOrEmpty(generatedName) && guardCount < maxTries)
                {
                    guardCount++;
                    string name = NameManager.GenerateRandomPlaceName(generators);

                    if (!string.IsNullOrEmpty(name))
                    {
                        generatedName = name;
                    }
                }
            }

            return generatedName;
        }

        public static string GenerateWaterFeatureName()
        {
            string generatedName = string.Empty;

            int guardCount = 0;
            int maxTries = 100;

            while (string.IsNullOrEmpty(generatedName) && guardCount < maxTries)
            {
                guardCount++;
                string name = NameManager.GenerateRandomWaterFeatureName();

                if (!string.IsNullOrEmpty(name))
                {
                    generatedName = name;
                }
            }

            return generatedName;
        }

        public void SaveRealmProject(bool isClosing = false)
        {
            try
            {
                // save the map project as a zip package
                RealmStudioProject? currentProject = ProjectManager.CurrentProject;

                if (currentProject == null)
                {
                    return;
                }

                RealmStudioMap map = _editor.Scene!.Map;

                currentProject.ActiveMapId = map.MapId;

                string mapFileName = map.MapId + RealmStudioFileFormat.RawMapExtension;

                if (string.IsNullOrEmpty(map.MapPath))
                {
                    string mapPath = Path.Join(ApplicationPreferences.Current.RootRealmsDirectory, mapFileName);
                    map.MapPath = mapPath;
                }

                string mapPreviewFileName = map.MapId + ".png";

                MapProjectMetadata projectMeta = currentProject.Metadata!;

                if (string.IsNullOrWhiteSpace(projectMeta.ProjectId))
                {
                    projectMeta.ProjectId = Guid.NewGuid().ToString();

                    RealmStudioXLogger.Info(
                        $"Assigned ProjectId {projectMeta.ProjectId} " +
                        $"to legacy project '{projectMeta.ProjectName}'.");
                }

                MapProjectEntry? mapEntry = null;
                int entryIndex = -1;

                // find the project entry for the map
                for (int i = 0; i < currentProject.Maps.Count; i++)
                {
                    MapProjectEntry mpe = currentProject.Maps[i];

                    if (mpe.MapId == map.MapId)
                    {
                        mapEntry = mpe;
                        entryIndex = i;
                        break;
                    }
                }

                // create a bitmap with the same aspect ratio as the map
                SKBitmap preview = CreateMapPreview(map);

                if (mapEntry == null)
                {
                    mapEntry ??= MapProjectHandler.CreateProjectEntry(map, preview.Copy());
                }
                else
                {
                    mapEntry.Preview = preview.Copy();
                }

                MapMetadata mapMetadata = mapEntry.Metadata!;

                mapMetadata.PreviewFile = mapPreviewFileName;
                mapMetadata.Modified = DateTime.Now;
                projectMeta.Modified = DateTime.Now;

                mapEntry.Metadata = mapMetadata;

                if (entryIndex > -1)
                {
                    currentProject.Maps[entryIndex] = mapEntry;
                }
                else
                {
                    currentProject.Maps.Add(mapEntry);
                }

                string projectFileName = currentProject.Metadata!.ProjectName;
                string mapProjectPath = Path.Join(ApplicationPreferences.Current.RootRealmsDirectory, projectFileName + RealmStudioFileFormat.PackageExtension);

                MapFileMethods.SaveProject(mapProjectPath, currentProject);

                if (!isClosing)
                {
                    ProjectViewModel.LoadProject(currentProject);
                }

                CommandService.MarkSaved();

                if (ApplicationPreferences.Current.PlaySoundEnabled)
                {
                    SoundService.PlaySound("savesound2.wav");
                }

                _editor.State.StatusMessage = $"Project {currentProject.Metadata.ProjectName} saved.";

            }
            catch (Exception ex)
            {
                MessageDialogFactory.ErrorDialog("Error Saving Realm Project", "An error occurred while saving the project. Check the log file for details.");
                RealmStudioXLogger.Exception("SaveRealmProject", ex);
            }
        }

        private SKBitmap CreateMapPreview(RealmStudioMap map)
        {
            using SKBitmap previewFull = new(map.MapWidth, map.MapHeight);
            using SKCanvas canvas = new(previewFull);

            _editor.Scene!.RenderForExport(canvas);

            SKBitmap preview = Utilities.ResizeBitmap(previewFull, 200, 200 * map.MapHeight / map.MapWidth);

            return preview;
        }

        public void FindAndApplyTheme(string? themeName)
        {
            if (string.IsNullOrEmpty(themeName))
            {
                return;
            }

            LabelsViewModel.LabelPresets.Clear();

            foreach (var tn in ThemeManager.ThemeNames)
            {
                if (string.Equals(tn, themeName, StringComparison.OrdinalIgnoreCase))
                {
                    MapTheme? theme = ThemeManager.LoadThemeByName(themeName);

                    if (theme != null)
                    {
                        ThemeManager.ResolveThemeAssets(theme, this);
                        ThemeManager.ApplyTheme(theme, this);
                    }
                }
            }

            LabelsViewModel.AddLabelPresets();
        }

        public void FindAndApplyDefaultTheme()
        {
            LabelsViewModel.LabelPresets.Clear();

            foreach (var th in ThemeManager.Themes)
            {
                if (th.IsDefaultTheme)
                {
                    MapTheme? theme = ThemeManager.LoadThemeByName(th.ThemeName);

                    if (theme != null)
                    {
                        ThemeManager.ResolveThemeAssets(theme, this);
                        ThemeManager.ApplyTheme(theme, this);
                    }
                }
            }

            LabelsViewModel.AddLabelPresets();
        }

        public bool TryShutdown()
        {
            bool shutdown = false;

            if (ProjectManager.CurrentProject == null)
            {
                shutdown = true;
            }

            if (!CommandService.HasUnsavedChanges)
            {
                shutdown = true;
            }

            if (!shutdown)
            {
                // Save / Don't Save / Cancel
                MessageDialog dlg = MessageDialogFactory.SaveConfirmationDialog("Save Project", "There are unsaved changes. Save the project?");

                dlg.ShowDialog();

                switch (((MessageDialogViewModel)dlg.DataContext).Result)
                {
                    case MessageDialogResult.Yes:
                        SaveRealmProject(true);
                        shutdown = true;
                        break;
                    case MessageDialogResult.No:
                        shutdown = true;
                        break;
                    case MessageDialogResult.Cancel:
                        shutdown = false;
                        break;
                }
            }

            if (shutdown && ProjectManager.CurrentProject != null)
            {
                RecoveryService.RemoveRecoveryPackages(ProjectManager.CurrentProject);
            }

            return shutdown;
        }

        public void OnDrawingModeChanged(MapDrawingMode mode)
        {
            DrawingModeLabel = SetDrawingModeLabel();
        }

        public void CreateRealmProject(CreateOpenPackageResult result)
        {
            if (!result.IsNew)
            {
                OpenRealmProject(result);
            }
            else
            {
                if (string.IsNullOrEmpty(result.MapName))
                {
                    result.MapName = "Default";
                }

                if (string.IsNullOrEmpty(result.FilePath))
                {
                    result.FilePath = result.MapName + RealmStudioFileFormat.RawMapExtension;
                }

                // Create new realm project and map
                RealmStudioMap map = CreateMap(result);

                RealmStudioProject mapProject = new();

                MapProjectMetadata metadata = new()
                {
                    ProjectName = result.MapName,
                    ProjectFilePath = result.FilePath,
                    Description = map.RealmDescription,
                    RealmType = result.ProjectType,
                    Created = DateTime.Now,
                    Modified = DateTime.Now,
                };


                mapProject.Metadata = metadata;

                mapProject.ActiveMapId = map.MapId;

                MapProjectEntry entry = MapProjectHandler.CreateProjectEntry(map, null);

                mapProject.Maps.Add(entry);

                RealmStudioXLogger.Info($"Creating and Opening project: {mapProject.Metadata.ProjectName}, Id: {mapProject.Metadata.ProjectId}");
                RealmStudioXLogger.Info($"Creating and Opening map: {map.MapName}, Id: {map.MapId}");

                ProjectManager.OpenProject(mapProject);

                ProjectViewModel.LoadProject(mapProject);

                InitializeScene(map);

                MapName = mapProject.Metadata.ProjectName + ": " + map.MapName;
                MapSizeLabel = $"Map Size: {map.MapWidth} x {map.MapHeight}, Map Area: {map.MapAreaWidth} x {map.MapAreaHeight} {map.MapAreaUnits}";

                _editor.UpdateMapScene();

                SetDrawingLayerLabel();

                string? themeName = result.Theme;

                if (!string.IsNullOrEmpty(themeName))
                {
                    FindAndApplyTheme(themeName);
                }
                else
                {
                    FindAndApplyDefaultTheme();
                }

                _editor.State.StatusMessage = $"Project {mapProject.Metadata.ProjectName} created and opened.";
            }
        }

        public static RealmStudioMap CreateMap(CreateOpenPackageResult result)
        {
            if (string.IsNullOrEmpty(result.MapName))
            {
                result.MapName = "Default";
            }

            if (string.IsNullOrEmpty(result.FilePath))
            {
                result.FilePath = result.MapName + RealmStudioFileFormat.RawMapExtension;
            }

            RealmStudioMap map = MapBuilder.CreateMap(result.FilePath, result.MapName, result.Width, result.Height, result.MapAreaWidth, result.MapAreaHeight, result.MapAreaUnits);
            map.RealmType = result.MapType;

            return map;
        }

        public static RealmStudioMap? CreateMap(ResizeMapResult resizeMapResult)
        {
            if (resizeMapResult.Map == null)
            {
                return null;
            }

            string mapName = resizeMapResult.Map.MapName;

            if (string.IsNullOrEmpty(mapName))
            {
                mapName = "Default";
            }

            if (resizeMapResult.CreationOperation == RealmCreationOperation.ResizeMap)
            {
                mapName += " (resized)";
            }
            else if (resizeMapResult.CreationOperation == RealmCreationOperation.DetailMap)
            {
                mapName += " (detail)";
            }

            string mapPath = mapName + RealmStudioFileFormat.RawMapExtension;

            string mapAreaUnits = resizeMapResult.Map.MapAreaUnits ?? "miles";

            float mapAreaWidth = resizeMapResult.Map.MapAreaWidth;
            float mapAreaHeight = resizeMapResult.Map.MapAreaHeight;

            RealmMapType realmMapType = resizeMapResult.Map.RealmType;

            RealmStudioMap map = MapBuilder.CreateMap(mapPath, mapName, resizeMapResult.Width, resizeMapResult.Height, mapAreaWidth, mapAreaHeight, mapAreaUnits);

            map.RealmType = realmMapType;
            map.RealmDescription = resizeMapResult.Map.RealmDescription;

            return map;
        }

        public void OpenRealmProject(CreateOpenPackageResult result)
        {
            RealmStudioMap? map = null;
            RealmStudioProject? project = null;

            if (result.IsNew)
            {
                CreateRealmProject(result);
            }
            else
            {
                if (result.Project == null)
                {
                    return;
                }

                // Load existing map project
                project = result.Project;
                
                if (project != null)
                {
                    map = FindActiveMap(project);
                }
            }

            if (project != null && map != null)
            {
                if (string.IsNullOrWhiteSpace(project.Metadata!.ProjectId))
                {
                    project.Metadata.ProjectId =
                        Guid.NewGuid().ToString();

                    RealmStudioXLogger.Info(
                        $"Assigned ProjectId {project.Metadata.ProjectId} " +
                        $"to project '{project.Metadata.ProjectName}'.");
                }

                RealmStudioXLogger.Info($"Opening project: {project.Metadata.ProjectName}, Id: {project.Metadata.ProjectId}");
                RealmStudioXLogger.Info($"Opening map: {map.MapName}, Id: {map.MapId}");

                // check for recovery files
                List<RecoveryPackage> recoveryPackages = RecoveryService.GetRecoveryPackages(project);

                RealmStudioXLogger.Info($"Located {recoveryPackages.Count} recovery packages for the project.");

                ProjectManager.OpenProject(project);

                ProjectViewModel.LoadProject(project);

                OpenMap(project, map);

                if (string.IsNullOrEmpty(project.Metadata!.ProjectFilePath) && !string.IsNullOrEmpty(result.FilePath))
                {
                    project.Metadata.ProjectFilePath = result.FilePath;
                }

                FindAndApplyDefaultTheme();

                _editor.State.StatusMessage = $"Project {project.Metadata.ProjectName} opened.";

                ProcessRecoveryPackages(project, recoveryPackages);
            }
        }

        private void ProcessRecoveryPackages(RealmStudioProject project, List<RecoveryPackage> recoveryPackages)
        {
            foreach (RecoveryPackage recoveryPackage in recoveryPackages)
            {
                MessageDialog dlg = MessageDialogFactory.MapRecoveryDialog("Recovery File Found",
                    $"A recovery package for map {recoveryPackage.Map.MapName} has been found. Would you like to restore the map, import it as a new map, or ignore it?");

                dlg.ShowDialog();

                switch (((MessageDialogViewModel)dlg.DataContext).Result)
                {
                    case MessageDialogResult.Restore:
                        RestoreMap(project, recoveryPackage);
                        CommandService.MarkProjectDataModified();
                        break;
                    case MessageDialogResult.Import:
                        ImportMapFromRecovery(project, recoveryPackage);
                        CommandService.MarkProjectDataModified();
                        break;
                    case MessageDialogResult.Ignore:
                        break;
                }
            }
        }

        public void RestoreMap(RealmStudioProject project,  RecoveryPackage recoveryPackage)
        {
            RealmStudioMap map = recoveryPackage.Map;
            MapProjectEntry? mapEntry = null;
            int entryIndex = -1;

            // find the project entry for the map
            for (int i = 0; i < project.Maps.Count; i++)
            {
                MapProjectEntry mpe = project.Maps[i];

                if (mpe.MapId == map.MapId)
                {
                    mapEntry = mpe;
                    entryIndex = i;
                    break;
                }
            }

            // create a bitmap with the same aspect ratio as the map
            SKBitmap preview = CreateMapPreview(map);

            if (mapEntry == null)
            {
                mapEntry ??= MapProjectHandler.CreateProjectEntry(map, preview.Copy());
            }
            else
            {
                mapEntry.Preview = preview.Copy();
            }

            string mapPreviewFileName = map.MapId + ".png";
            MapMetadata mapMetadata = mapEntry.Metadata;

            mapMetadata.PreviewFile = mapPreviewFileName;
            mapMetadata.Modified = DateTime.Now;
            project.Metadata.Modified = DateTime.Now;

            mapEntry.Metadata = mapMetadata;
            mapEntry.Map = map;

            if (entryIndex > -1)
            {
                project.Maps[entryIndex] = mapEntry;
            }
            else
            {
                project.Maps.Add(mapEntry);
            }

            OpenMap(project, map);
        }

        public void ImportMapFromRecovery(RealmStudioProject project, RecoveryPackage recoveryPackage)
        {
            RealmStudioMap map = recoveryPackage.Map;
            map.MapName = $"{map.MapName} (Recovered: {DateTime.Now})";
            map.MapId = Guid.NewGuid().ToString();      // since the recovered map is being imported, give it a new Guid id

            // create a bitmap with the same aspect ratio as the map
            SKBitmap preview = CreateMapPreview(map);

            MapProjectEntry mapEntry = MapProjectHandler.CreateProjectEntry(map, preview.Copy());

            string mapPreviewFileName = map.MapId + ".png";
            MapMetadata mapMetadata = mapEntry.Metadata;

            mapMetadata.PreviewFile = mapPreviewFileName;
            mapMetadata.Modified = DateTime.Now;
            project.Metadata.Modified = DateTime.Now;

            mapEntry.Metadata = mapMetadata;

            project.Maps.Add(mapEntry);

            ProjectManager.OpenProject(project);

            ProjectViewModel.LoadProject(project);

            OpenMap(project, map);
        }

        public static RealmStudioMap FindActiveMap(RealmStudioProject project)
        {
            RealmStudioMap? map = null;
            string activeMapId = project.ActiveMapId;

            // get the active map

            foreach (MapProjectEntry entry in project.Maps)
            {
                if (entry.MapId == activeMapId)
                {
                    map = entry.Map;
                    break;
                }
            }

            // couldn't find an active map, so use the first map in the project
            if (map == null)
            {
                map = project.Maps[0].Map;
                project.ActiveMapId = project.Maps[0].MapId;
            }

            return map;
        }

        public void OpenMap(RealmStudioProject project, RealmStudioMap map)
        {
            try
            {
                _editor.State.StatusMessage = $"Opening Map {map.MapName}.";

                Mouse.OverrideCursor = Cursors.Wait;

                InitializeScene(map);

                MapName = project.Metadata.ProjectName + ": " + map.MapName;
                MapSizeLabel = $"Map Size: {map.MapWidth} x {map.MapHeight}, Map Area: {map.MapAreaWidth} x {map.MapAreaHeight} {map.MapAreaUnits}";

                ScaleViewModel.UnitLabel = map.MapAreaUnits;
                ScaleViewModel.FontStyle = new FontStyleModel
                {
                    Family = "Segoe UI",
                    Size = 14,
                };

                FinalizeMapLoad(map);

                _editor.Scene!.MarkLandClipPathModified();
                _editor.Scene!.MarkWaterSystemClipPathModified();

                PaintService.SetMapDimensions(map.MapWidth, map.MapHeight);

                _editor.SetActiveDrawingLayer(MapBuilder.GetMapLayerByIndex(_editor.Scene!.Map, MapBuilder.DRAWINGLAYER));

                _editor.SetDrawingMode(MapDrawingMode.None);

                _editor.Commands.ClearAll();

                RecoveryService.SelectedProject = project;
                RecoveryService.SelectedMap = map;

                SelectionService.ClearSelection();
                SelectedTabIndex = 1;

                HeightMapViewModel.SetCurrentHeightMap(map);

                _editor.State.StatusMessage = $"Map {map.MapName} opened.";

                _editor.RequestRedraw();
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        public void FinalizeMapLoad(RealmStudioMap map)
        {
            PlacedMapFrame? pmf = null;
            MapGrid? grid = null;

            // construct missing layers for the map - some maps may be missing the worklayer or other layers;
            // this method constructs the missing layers so the map can be rendered
            MapBuilder.ConstructMissingLayersForMap(map);

            // go through the map and load textures and bitmaps, etc.
            // load shape assets
            AssetInitializer.InitializeMapShapeAssets(map, _assetManager, _fontManager);

            bool addHeightMap = true;

            MapLayer heightMapLayer = MapBuilder.GetMapLayerByIndex(map, MapBuilder.HEIGHTMAPLAYER);

            // finalize the geometry of the shapes
            foreach (MapLayer layer in map.MapLayers)
            {
                // set the LayerRect correcly
                layer.LayerRect = new SKRect(0, 0, map.MapWidth, map.MapHeight);

                foreach (MapComponent2D shape  in layer.Shapes)
                {
                    shape.FinalizeShapeGeometry(map);

                    // special handling to set frame
                    if (shape is PlacedMapFrame frame && frame.FrameDefinition != null)
                    {
                        pmf = frame;
                    }

                    // special handling to set grid
                    if (shape is MapGrid mg)
                    {
                        grid = mg;
                    }
                }

                layer.RebuildIndexes();
            }

            foreach (MapComponent2D mc2d in heightMapLayer.Shapes)
            {
                if (mc2d is MapHeightMap hm)
                {
                    try
                    {
                        // deserialize the HeightMap, then
                        // reconstruct the MapHeightMap from
                        // the deserialized values

                        if (hm.HeightMap == null || hm.HeightMap.Length == 0)
                        {
                            hm.Initialize(map.MapWidth, map.MapHeight);
                        }
                        else
                        {
                            hm.RebuildHypsometricColorLookup();
                        }

                        addHeightMap = false;

                        heightMapLayer.RebuildIndexes();
                    }
                    catch (Exception e)
                    {
                        MessageDialog dlg = MessageDialogFactory.ErrorDialog("Create Height Map Error", "An error occured deserializing the height map: " + e.Message);
                        dlg.ShowDialog();
                        addHeightMap = true;
                    }
                }
            }

            
            if (addHeightMap)
            {
                MapHeightMap newHeightMap = HeightMapManager.CreateHeightMap(map.MapWidth, map.MapHeight);

                heightMapLayer.Clear();
                heightMapLayer.Add(newHeightMap);

                heightMapLayer.RebuildIndexes();
            }
            

            foreach (WaterSystem ws in map.WaterSystems)
            {
                ws.FinalizeWaterSystem(map);
            }

            // background
            if (!string.IsNullOrEmpty(map.Background.TextureId))
            {
                TextureFillRequest fillRequest = new()
                {
                    TextureId = map.Background.TextureId,
                    Scale = (float)map.Background.Scale,
                    Mirror = map.Background.Mirror,
                };

                _editor.FillBackground(fillRequest);
            }

            // ocean texture
            if (!string.IsNullOrEmpty(map.Ocean.TextureId))
            {
                TextureFillRequest applyTextureRequest = new()
                {
                    TextureId = map.Ocean.TextureId,
                    Scale = (float)map.Ocean.Scale,
                    Opacity = map.Ocean.TextureOpacity,
                    Mirror = map.Ocean.Mirror,
                    Color = map.Ocean.OverlayColor,
                };

                _editor.ApplyOceanTexture(applyTextureRequest);
            }

            // set the frame
            if (pmf != null && pmf.FrameDefinition != null)
            {
                _editor.SetFrame(pmf.FrameDefinition, pmf.FrameTint, pmf.FrameScale);
            }

            // set the grid (the view model has to be set with the grid values)
            if (grid != null)
            {
                OverlaysViewModel.GridColor = grid.GridColor.ToColor();
                OverlaysViewModel.GridEnabled = true;
                OverlaysViewModel.GridLineWidth = grid.GridLineWidth;
                OverlaysViewModel.GridLayer = grid.GridLayerIndex;
                OverlaysViewModel.GridSize = grid.GridSize;
                OverlaysViewModel.GridType = grid.GridType;
                OverlaysViewModel.ShowGridSize = grid.ShowGridSize;
            }

            MapLayer landDrawingLayer = MapBuilder.GetMapLayerByIndex(_editor.Scene!.Map, MapBuilder.LANDDRAWINGLAYER);

            foreach (MapComponent2D shape in landDrawingLayer.Shapes)
            {
                if (shape is PaintedLine pl)
                {
                    pl.RequiresLandformClipping = true;
                }
            }

            MapLayer waterDrawingLayer = MapBuilder.GetMapLayerByIndex(_editor.Scene!.Map, MapBuilder.WATERDRAWINGLAYER);

            foreach (MapComponent2D shape in waterDrawingLayer.Shapes)
            {
                if (shape is PaintedLine pl)
                {
                    pl.RequiresWaterSystemClipping = true;
                }
            }


            foreach (MapLayer layer in map.MapLayers)
            {
                layer.InvalidateAllTiles();
            }

            foreach (WaterSystem waterSystem in _editor.Scene!.Map.WaterSystems)
            {
                waterSystem.InvalidateRenderCache();
            }
        }

        public void InitializeScene(RealmStudioMap map)
        {
            ArgumentNullException.ThrowIfNull(_renderContext);

            MapScene newScene = new(map, _fontManager)
            {
                RenderContext = _renderContext
            };

            newScene.Camera.Viewport = new SKRect(0, 0, map.MapWidth, map.MapHeight);
            _editor.SetScene(newScene, this);

            AttachScene(newScene);
        }

        public void AttachScene(MapScene scene)
        {
            // Unhook old if needed (optional for now)

            var camera = scene.Camera;

            camera.ViewChanged += OnCameraChanged;

            // Sync immediately
            OnCameraChanged();
        }

        public void SetViewPortSize(SKRect rect)
        {
            _viewPortSize = rect;

            OnPropertyChanged(nameof(ViewportPixelWidth));
            OnPropertyChanged(nameof(ViewportPixelHeight));
            OnPropertyChanged(nameof(MaxScrollX));
            OnPropertyChanged(nameof(MaxScrollY));

        }

        private void OnCameraChanged()
        {
            OnPropertyChanged(nameof(ScrollX));
            OnPropertyChanged(nameof(ScrollY));
            OnPropertyChanged(nameof(MaxScrollX));
            OnPropertyChanged(nameof(MaxScrollY));
            OnPropertyChanged(nameof(ViewportPixelWidth));
            OnPropertyChanged(nameof(ViewportPixelHeight));
        }

        public string SetDrawingModeLabel()
        {
            string modeText = "Drawing Mode: ";

            modeText += _editor.CurrentDrawingMode switch
            {
                MapDrawingMode.None => "None",
                MapDrawingMode.LandPaint => "Paint Landform",
                MapDrawingMode.LandErase => "Erase Landform",
                MapDrawingMode.LandColorErase => "Erase Landform Color",
                MapDrawingMode.LandColor => "Color Landform",
                MapDrawingMode.OceanErase => "Erase Ocean",
                MapDrawingMode.OceanPaint => "Paint Ocean",
                MapDrawingMode.ColorSelect => "Select Color",
                MapDrawingMode.LandformSelect => "Select Landform",
                MapDrawingMode.LandformHeightMapSelect => "Select Landform",
                MapDrawingMode.WaterPaint => "Paint Water Feature",
                MapDrawingMode.WaterErase => "Erase Water Feature",
                MapDrawingMode.WaterColor => "Color Water Feature",
                MapDrawingMode.WaterColorErase => "Erase Water Feature Color",
                MapDrawingMode.LakePaint => "Paint Lake",
                MapDrawingMode.RiverPaint => "Paint River",
                MapDrawingMode.RiverEdit => "Edit River",
                MapDrawingMode.WaterFeatureSelect => "Select Water Feature",
                MapDrawingMode.PathPaint => "Draw Path",
                MapDrawingMode.PathSelect => "Select Path",
                MapDrawingMode.PathEdit => "Edit Path",
                MapDrawingMode.SymbolErase => "Erase Symbol",
                MapDrawingMode.SymbolPlace => "Place Symbol",
                MapDrawingMode.SymbolSelect => "Select Symbol",
                MapDrawingMode.SymbolColor => "Color Symbol",
                MapDrawingMode.DrawFreeformLayoutPath => "Draw Freeform Layout Path",
                MapDrawingMode.DrawArcLayoutPath => "Draw Arc Layout Path",
                MapDrawingMode.DrawLabel => "Place Label",
                MapDrawingMode.LabelSelect => "Select Label",
                MapDrawingMode.DrawBox => "Draw Box",
                MapDrawingMode.PlaceWindrose => "Place Windrose",
                MapDrawingMode.SelectMapScale => "Move Map Scale",
                MapDrawingMode.DrawMapMeasure => "Draw Map Measure",
                MapDrawingMode.RegionPaint => "Draw Region",
                MapDrawingMode.RegionSelect => "Select Region",
                MapDrawingMode.RealmAreaSelect => "Select in Rectangular Area",
                MapDrawingMode.RealmLassoSelect => "Select in Drawn Area",
                MapDrawingMode.HeightMapPaint => "Paint Height Map",
                MapDrawingMode.MapHeightIncrease => "Increase Map Height",
                MapDrawingMode.MapHeightDecrease => "Decrease Map Height",
                MapDrawingMode.MapHeightSmooth => "Smooth Height Map Area",
                MapDrawingMode.DrawingLine => "Draw Line",
                MapDrawingMode.DrawingErase => "Erase",
                MapDrawingMode.DrawingPaint => "Paint",
                MapDrawingMode.DrawingRectangle => "Draw Rectangle",
                MapDrawingMode.DrawingEllipse => "Draw Ellipse",
                MapDrawingMode.DrawingPolygon => "Draw Polygon",
                MapDrawingMode.DrawingStamp => "Stamp",
                MapDrawingMode.DrawingDiamond => "Draw Diamond",
                MapDrawingMode.DrawingRoundedRectangle => "Draw Rounded Rectangle",
                MapDrawingMode.DrawingTriangle => "Draw Triangle",
                MapDrawingMode.DrawingRightTriangle => "Draw Right Triangle",
                MapDrawingMode.DrawingHexagon => "Draw Hexagon",
                MapDrawingMode.DrawingPentagon => "Draw Pentagon",
                MapDrawingMode.DrawingArrow => "Draw Arrow",
                MapDrawingMode.DrawingFivePointStar => "Draw 5-Point Star",
                MapDrawingMode.DrawingSixPointStar => "Draw 6-Point Star",
                MapDrawingMode.DrawingSelect => "Select Drawn Object",
                MapDrawingMode.InteriorFloorPaint => "Paint Interior Floor",
                MapDrawingMode.ShapeSelect => "Select Any Shape",
                MapDrawingMode.AreaSelection => "Select Realm Area",
                MapDrawingMode.ImportLandforms => "Import Landforms",
                MapDrawingMode.SelectImportRegions => "Select Import Regions",
                MapDrawingMode.TraceImportRegion => "Trace Import Region",
                _ => "Undefined",
            };

            // get the selected brush and add the brush name to the modeText
            modeText += ". Selected Brush: " + DrawingViewModel?.SelectedBrushPattern?.Name;

            return modeText;
        }

        internal void SetDrawingLayerLabel()
        {
            if (_editor.ActiveDrawingLayer != null)
            {
                DrawingLayerLabel = _editor.ActiveDrawingLayer.MapLayerName.ToString().ToUpperInvariant();
            }
            else
            {
                DrawingLayerLabel = "NONE";
            }
        }


    }
}
