using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI.Dialogs;

public partial class CreateContainerDialog : Window
{
    public CreateContainerDialog(CreateContainerDialogViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        vm.CloseRequested += result => Close(result);
        Opened += async (_, _) => await vm.LoadImagesAsync();

        ImageButton.SizeChanged += (_, e) => PickerPanel.Width = e.NewSize.Width;
        ImagePopup.PlacementTarget = ImageButton;
        ImagePopup.Opened += (_, _) => Dispatcher.UIThread.Post(() => { ImageSearchBox.Focus(); });
        ImageSearchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && vm.FilteredImages.Count > 0)
                vm.SelectImage(vm.FilteredImages[0]);
            else if (e.Key == Key.Escape)
                vm.IsImagePickerOpen = false;
            else
                return;
            e.Handled = true;
        };
        ImageList.SelectionChanged += (_, _) =>
        {
            if (ImageList.SelectedItem is not string image) return;
            ImageList.SelectedItem = null;
            vm.SelectImage(image);
        };
    }
}
