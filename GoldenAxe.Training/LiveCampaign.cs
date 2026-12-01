using Avalonia;

namespace GoldenAxe.Training;

internal static class LiveCampaign
{
    public static int Run(int hero, int seed, Func<Game, GameInput> readInput)
    {
        int Watch() => AppBuilder.Configure(() => new App
        {
            StartCampaign = campaign => campaign.StartPlayback(hero, seed, readInput)
        }).UsePlatformDetect().StartWithClassicDesktopLifetime([]);

        if (!OperatingSystem.IsWindows() || Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            return Watch();

        var exitCode = 0;
        var ui = new Thread(() => exitCode = Watch());
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
        return exitCode;
    }
}
