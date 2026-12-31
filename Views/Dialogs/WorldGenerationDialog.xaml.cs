using RealmStudioX.WPF.Editor.UserInterface;
using RealmStudioX.WPF.ViewModels.Dialogs;
using RealmStudioX.WorldGeneration.WorldGeneration;

namespace RealmStudioX.WPF.Views.Dialogs;

public partial class WorldGenerationDialog : ModalDialog
{
    public override string WindowId { get; } = Guid.NewGuid().ToString();

    public WorldGenerationViewModel ViewModel { get; }

    public WorldGenerationSettings? Result => ViewModel.Result;

    public WorldGenerationDialog(WorldGenerationViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;

        ViewModel.RequestClose += OnRequestClose;

        DataContext = ViewModel;
    }

    private void OnRequestClose(bool? dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }
}
