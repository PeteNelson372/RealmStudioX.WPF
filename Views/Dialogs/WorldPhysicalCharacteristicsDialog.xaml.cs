using RealmStudioX.WorldGeneration.WorldGeneration;
using RealmStudioX.WPF.Editor.UserInterface;
using RealmStudioX.WPF.ViewModels.Dialogs;
using System.Windows;

namespace RealmStudioX.WPF.Views.Dialogs;

public partial class WorldPhysicalCharacteristicsDialog : ModalDialog
{
    public override string WindowId { get; } = Guid.NewGuid().ToString();

    public WorldGenerationViewModel ViewModel { get; }

    public WorldPhysicalCharacteristicsDialog(WorldGenerationViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;

        DataContext = ViewModel;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
