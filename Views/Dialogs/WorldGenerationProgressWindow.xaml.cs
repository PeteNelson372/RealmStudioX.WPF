using RealmStudioShapeRenderingLib;
using RealmStudioX.WorldGeneration.WorldGeneration;
using RealmStudioX.WPF.Editor.UserInterface;
using System.ComponentModel;
using System.Windows;

namespace RealmStudioX.WPF.Views.Dialogs
{
    /// <summary>
    /// Small, modeless progress window displayed while a world is generated.
    /// The owner of the generation operation handles cancellation and closes
    /// the window when the operation has finished.
    /// </summary>
    public partial class WorldGenerationProgressWindow : FloatingToolbar, INotifyPropertyChanged
    {
        public override string WindowId { get; } = Guid.NewGuid().ToString();

        private WorldGenerationProgress _progress = new()
        {
            Phase = WorldGenerationPhase.Preparing,
            Message = "Preparing world generation...",
            CompletedSteps = 0,
            TotalSteps = 1
        };

        public WorldGenerationProgress Progress
        {
            get => _progress;
            private set
            {
                if (Equals(_progress, value))
                    return;

                _progress = value;
                OnPropertyChanged(nameof(Progress));
            }
        }

        public event EventHandler? CancellationRequested;
        public event PropertyChangedEventHandler? PropertyChanged;

        public WorldGenerationProgressWindow()
        {
            InitializeComponent();
            DataContext = this;
        }

        public void UpdateProgress(WorldGenerationProgress progress)
        {
            ArgumentNullException.ThrowIfNull(progress);
            Progress = progress;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            CancellationRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
