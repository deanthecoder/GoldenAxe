using System.Text.Json;

namespace GoldenAxe.Training;

internal static class FinaleTrainer
{
    public static void Train(int character, string recoveryFile, string directory, Dictionary<int, StagePolicy> stages, StagePolicy castleSeed)
    {
        const int workers = 6, population = 24;
        var random = new Random(5919);
        var campaigns = Enumerable.Range(0, workers).Select(_ => new HeadlessCampaign()).ToArray();
        var recovery = Enumerable.Range(0, workers).Select(_ => new ImitationPolicy(recoveryFile)).ToArray();
        var initial = stages.Values.Append(castleSeed).Distinct().ToArray();
        var elites = initial.Select(p => (Approach: p, Boss: p)).ToArray();
        var finalists = new HashSet<(StagePolicy Approach, StagePolicy Boss)>();
        for (var generation = 0; generation < 4; generation++)
        {
            var candidates = elites.ToList();
            while (candidates.Count < population)
            {
                var approach = elites[random.Next(elites.Length)].Approach;
                var boss = elites[random.Next(elites.Length)].Boss;
                if (random.Next(3) != 0)
                    approach = StagePolicy.Sample(random, approach);
                if (random.Next(3) != 0)
                    boss = StagePolicy.Sample(random, boss);
                if (!candidates.Contains((approach, boss)))
                    candidates.Add((approach, boss));
            }
            elites = Rank(candidates.ToArray(), 60000 + generation * 16, 16).Take(4).ToArray();
            finalists.UnionWith(elites);
        }

        var winner = Rank(finalists.ToArray(), 61000, 64).First();
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(Path.Combine(directory, "castle-approach.json"), JsonSerializer.Serialize(winner.Approach, options));
        File.WriteAllText(Path.Combine(directory, "death-adder.json"), JsonSerializer.Serialize(winner.Boss, options));

        (StagePolicy Approach, StagePolicy Boss)[] Rank((StagePolicy Approach, StagePolicy Boss)[] candidates, int firstSeed, int count)
        {
            var wins = new int[candidates.Length];
            var rewards = new double[candidates.Length];
            Parallel.For(0, workers, worker =>
            {
                var profiles = new Dictionary<int, StagePolicy>(stages);
                for (var i = worker; i < candidates.Length; i += workers)
                {
                    profiles[4] = candidates[i].Approach;
                    for (var seed = firstSeed; seed < firstSeed + count; seed++)
                    {
                        var controller = new RouteController(recovery[worker], profiles, candidates[i].Boss);
                        // Keep the entry distribution fixed to the demonstration tree on
                        // unprofiled stages, independently of later recovery manoeuvres.
                        var end = campaigns[worker].Run(character, seed, game => profiles.ContainsKey(game.AreaIndex)
                            ? controller.Read(game) : recovery[worker].Read(game)).Last();
                        if (end.Stage != 9)
                            continue;
                        if (end.Outcome == "cleared")
                        {
                            wins[i]++;
                            rewards[i] += end.Reserves * Game.MaxHeroHealth + end.Health;
                        }
                        else if (end.AdderHealth.HasValue)
                            rewards[i] += 64 - end.AdderHealth.Value;
                    }
                }
            });
            var order = Enumerable.Range(0, candidates.Length).OrderByDescending(i => wins[i])
                .ThenByDescending(i => rewards[i]).ToArray();
            Console.WriteLine($"Finale seeds {firstSeed}–{firstSeed + count - 1}: best {wins[order[0]]}/{count} campaigns, {candidates.Length} candidates.");
            return order.Select(i => candidates[i]).ToArray();
        }
    }
}
