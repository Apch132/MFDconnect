using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels;

namespace MFDConnect.UI.Views;

public sealed partial class ShellView : UserControl
{
    /// <summary>
    /// Design-time / XAML designer entry point.
    /// </summary>
    public ShellView()
        : this(new ShellViewModel())
    {
    }

    public ShellView(ShellViewModel viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
    }

    public ShellViewModel ViewModel { get; }
}
