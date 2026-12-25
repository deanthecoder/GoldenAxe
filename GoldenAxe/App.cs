using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace GoldenAxe;

internal sealed class App : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? [];
            var window = new GameWindow(sound: !args.Contains("--mute"));
            if (args.Contains("--fullscreen"))
                window.WindowState = WindowState.FullScreen;
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
