using System.Windows;
using Nezihotel.App.ViewModels;

namespace Nezihotel.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainWindowViewModel();
    }
}
