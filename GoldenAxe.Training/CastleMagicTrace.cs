namespace GoldenAxe.Training;

internal static class CastleMagicTrace
{
    public static void Run(int hero, int seed, NeuralPolicy policy)
    {
        var potions = -1;
        var lives = -1;
        var targets = "";
        var bossDefeated = false;
        GameInput Read(Game game)
        {
            var input = policy.Read(game);
            if (game.AreaIndex != ArcadeData.AreaCount - 1)
                return input;

            if (!bossDefeated && game.Actors.Any(a => a.Kind == ActorKind.DeathAdder && a.Health == 0))
            {
                bossDefeated = true;
                Console.WriteLine($"Tick {game.TickCount}: Death Adder defeated.");
            }

            // Tick zero of the spell is visible on the update after the accepted input.
            if (game.MagicTick == 0)
                Console.WriteLine($"Tick {game.TickCount}: cast {potions} potion(s), targets [{targets}].");
            else if (game.Potions != potions || game.Lives != lives)
                Console.WriteLine($"Tick {game.TickCount}: {game.Potions} potion(s), {game.Lives} reserve(s), {game.Hero.Health} health.");
            potions = game.Potions;
            lives = game.Lives;
            if (input.Magic && potions > 0 && game.MagicTick < 0)
                targets = string.Join(", ", game.Actors.Where(game.CanHitWithMagic).Select(a => $"{a.Kind} ({a.Health} HP)"));
            return input;
        }
        var end = new HeadlessCampaign().Run(hero, seed, Read).Last();
        Console.WriteLine($"Seed {seed}: Stage {end.Stage} {end.Outcome}, {end.Health} health, {end.Potions} potion(s).");
    }
}
