using System.Text.Json;

namespace GoldenAxe.Training;

internal static class StageTrainer
{
    public static void Train(string recoveryFile, string outputFile, int character, int stage = 9, bool survival = false)
    {
        const int workers = 4;
        var population = survival ? 16 : 24;
        var generations = survival ? 4 : 6;
        var seedBase = survival ? 50000 + stage * 100 : 30000;
        var random = new Random(5917);
        var data = Enumerable.Range(0, workers)
            .Select(_ => new ArcadeData(ArcadeData.AssetDirectory, (stage - 1) / 2)).ToArray();
        var recovery = Enumerable.Range(0, workers).Select(_ => new ImitationPolicy(recoveryFile)).ToArray();
        StagePolicy[] elites = [];
        var finalists = new HashSet<StagePolicy>();
        for (var generation = 0; generation < generations; generation++)
        {
            // Competitors in a generation face identical games. Rotate seeds between generations.
            var candidates = Enumerable.Range(0, population).Select(i =>
                i < elites.Length ? elites[i] : StagePolicy.Sample(random,
                    elites.Length > 0 && i % 5 != 0 ? elites[random.Next(elites.Length)] : null)).ToArray();
            elites = Rank(candidates, seedBase + generation * 8, 8).Take(4).ToArray();
            foreach (var policy in elites)
                finalists.Add(policy);
        }

        var winner = Rank(finalists.ToArray(), survival ? seedBase + 50 : 31000, 32).First();
        File.WriteAllText(outputFile, JsonSerializer.Serialize(winner, new JsonSerializerOptions { WriteIndented = true }));
        return;

        StagePolicy[] Rank(StagePolicy[] policies, int firstSeed, int count)
        {
            var scores = new double[policies.Length];
            var wins = new int[policies.Length];
            Parallel.For(0, workers, worker =>
            {
                for (var i = worker; i < policies.Length; i += workers)
                {
                    for (var seed = firstSeed; seed < firstSeed + count; seed++)
                    {
                        var game = new Game(data[worker], character, new Random(seed), playOpening: stage == 1);
                        if (survival)
                            game.Hero.Health = Game.MaxHeroHealth / 4 * (1 + seed % 4);
                        var entryVitality = 0;
                        Fighter? boss = null;
                        while (!game.GameOver && !game.Complete && game.TickCount < HeadlessCampaign.StageTickLimit)
                        {
                            game.Tick(policies[i].Read(game, recovery[worker]));
                            if (stage == 9 && boss == null && game.Boss)
                            {
                                boss = game.Actors.FirstOrDefault(a => a.Kind == ActorKind.DeathAdder);
                                if (boss != null)
                                    entryVitality = game.Hero.Health + Game.MaxHeroHealth * game.Lives;
                            }
                        }
                        if (game.Complete)
                            wins[i]++;
                        // Win first. Credit reaching the boss with health in hand and dealing lasting damage.
                        scores[i] += (game.Complete ? 2000 + game.Lives * 20 : 0) +
                            (boss == null ? 0 : 100 + entryVitality * 0.25 + (64 - boss.Health) * 5) + game.Kills * 2;
                        if (survival)
                            scores[i] += (game.Complete ? game.Lives * Game.MaxHeroHealth + game.Hero.Health : 0)
                                + (game.Progress - 4096) * 0.05 - game.TickCount * 0.001;
                    }
                }
            });
            var order = Enumerable.Range(0, policies.Length).OrderByDescending(i => scores[i]).ToArray();
            Console.WriteLine($"Seeds {firstSeed}–{firstSeed + count - 1}: best {wins[order[0]]}/{count} clears, " +
                $"mean reward {scores[order[0]] / count:F1} over {policies.Length} candidates.");
            return order.Select(i => policies[i]).ToArray();
        }
    }
}
