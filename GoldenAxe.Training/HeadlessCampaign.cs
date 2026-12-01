// Code authored by Dean Edis (DeanTheCoder).
// Licensed under the MIT License.

namespace GoldenAxe.Training;

internal sealed class HeadlessCampaign
{
    // Ten minutes of simulated play per stage, matching the playthrough capture limit.
    internal const int StageTickLimit = 60 * 60 * 10;
    private readonly ArcadeData[] m_areas = Enumerable.Range(0, ArcadeData.AreaCount)
        .Select(index => new ArcadeData(ArcadeData.AssetDirectory, index)).ToArray();

    public IEnumerable<StageScore> Run(int character, int seed, Func<Game, GameInput> readInput,
        Func<Game, bool>? endTrialEarly = null, int startingArea = 0, CastleEntry? entry = null)
    {
        var game = entry == null
            ? new Game(m_areas[startingArea], character, new Random(seed), playOpening: startingArea == 0)
            : new Game(m_areas[startingArea], character, new Random(seed), entry.Health, entry.Reserves, entry.Potions);
        if (startingArea != 0 && entry == null)
            game.Hero.Health = Game.MaxHeroHealth / 4 * (1 + seed % 4);
        while (true)
        {
            var stage = m_areas[game.AreaIndex].StageNumber + (game.IsCamp ? 1 : 0);
            var startingKills = game.Kills;
            var startingLives = game.Lives;
            var ticks = 0;
            while (!game.Complete && !game.GameOver && ticks < StageTickLimit)
            {
                game.Tick(readInput(game));
                ticks++;
                if (endTrialEarly != null && ticks % 60 == 0 && endTrialEarly(game))
                    break;
            }

            var outcome = game.GameOver ? "game_over" : game.Complete ? "cleared" : "timeout";
            // Lives counts reserves. The final death ends the game with the counter still at zero.
            var deaths = startingLives - game.Lives + (game.GameOver ? 1 : 0);
            var adder = game.Actors.FirstOrDefault(actor => actor.Kind == ActorKind.DeathAdder);
            yield return new StageScore(seed, stage, outcome, ticks, game.Kills - startingKills,
                deaths, game.Lives, game.Hero.Health, game.Potions, (int)game.Progress, adder?.Health);
            if (!game.Complete || game.GameOver)
                yield break;

            // The completion tick counts as the first end-delay tick in the desktop campaign.
            for (var endTicks = 1; endTicks < Campaign.EndDelayTicks(game); endTicks++)
                game.Tick(readInput(game));

            if (game.AreaIndex == m_areas.Length - 1)
                yield break;
            if (game.IsCamp)
                game = game.ContinueIn(m_areas[game.AreaIndex + 1]);
            else
                game.StartCamp();
        }
    }
}
