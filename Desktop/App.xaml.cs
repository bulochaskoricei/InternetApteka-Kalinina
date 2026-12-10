using System.Windows;
namespace Apteka.Desktop;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e) { base.OnStartup(e); DispatcherUnhandledException += (s, a) => { MessageBox.Show(a.Exception.Message, "Интернет - аптека"); a.Handled = true; }; new MainWindow().Show(); }
}
