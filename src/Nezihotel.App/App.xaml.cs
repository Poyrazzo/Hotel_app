using System.Windows;
using System.Windows.Threading;
using Nezihotel.App.Services;

namespace Nezihotel.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private readonly FileLogger _logger = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        _logger.Log("Bilgi", "Uygulama baslatildi.");
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.LogException("Beklenmeyen arayuz hatasi", e.Exception);

        MessageBox.Show(
            "Beklenmeyen bir hata olustu. Ayrintilar log dosyasina kaydedildi. Uygulama calismaya devam edecek.",
            "Nezihotel TGA Raporlayici",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);

        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            _logger.LogException("Olumcul hata", exception);
        }
    }
}
