using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace GoldenAxe;

internal sealed class App : Application
{
    internal Action<Campaign> StartCampaign { get; init; }

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? [];
            desktop.MainWindow = new GameWindow(!Array.Exists(args, a => a == "--mute"), StartCampaign);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
