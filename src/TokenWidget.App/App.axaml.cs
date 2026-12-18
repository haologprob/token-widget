using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace TokenWidget.App;

public partial class App : Application
{
    AppHost? host;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            host = new AppHost(desktop);
            host.Start();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
