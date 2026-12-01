namespace GoldenAxe.Training;

/// <summary>
/// Evolves the network's button logits using only rewards from its own campaigns.
/// </summary>
internal static class NeuralRewardTrainer
{
    public static void Train(int hero, string initialFile, string outputFile, int targetStage = 0, CastleEntry[]? entries = null)
    {
        const int workers = 6;
        var campaigns = Enumerable.Range(0, workers).Select(_ => new HeadlessCampaign()).ToArray();
        var random = new Random(30309);
        var original = new NeuralPolicy(initialFile);
        if (entries != null && !original.UsesCastleInputs)
            throw new InvalidDataException("Expected a trained v2 castle checkpoint for castle reward training.");
        NeuralPolicy[] parents = [original];
        var finalists = new HashSet<NeuralPolicy> { original };
        var trainingSeeds = entries != null ? 228000 : targetStage switch { 0 => 110000, 5 => 132000, _ => 170000 + targetStage * 2000 };
        var trainingEntries = entries?.Where((_, index) => index % 3 != 2).ToArray();
        var selectionEntries = entries?.Where((_, index) => index % 3 == 2).ToArray();
        if (selectionEntries is { Length: 0 })
            throw new ArgumentException("Castle reward training requires at least three campaign entries.");
        var lastLife = trainingEntries?.Where(entry => entry.Reserves == 0).ToArray();
        for (var generation = 0; generation < (targetStage != 0 ? 8 : 5); generation++)
        {
            var population = parents.ToList();
            if (!population.Contains(original))
                population.Add(original);
            while (population.Count < 24)
            {
                var parent = parents[random.Next(parents.Length)];
                var scale = 0.3 + 1.5 * random.NextDouble();
                // The stage adapter appends 48 units that are silent elsewhere.
                population.Add(parent.VaryOutput(random, scale, lastUnits: targetStage != 0 ? 48 : null));
            }
            parents = Rank(population.ToArray(), trainingSeeds + generation * 12, 12, shortTrial: true).Take(4).ToArray();
            finalists.UnionWith(parents.Take(2));
        }

        // Include the unmodified parent and use normal stage limits for selection.
        Rank(finalists.ToArray(), trainingSeeds + 1000, entries == null ? 32 : 64, shortTrial: false)[0].Save(outputFile);

        NeuralPolicy[] Rank(NeuralPolicy[] population, int firstSeed, int count, bool shortTrial)
        {
            var scores = new double[population.Length];
            var wins = new int[population.Length];
            Parallel.For(0, workers, worker =>
            {
                for (var candidate = worker; candidate < population.Length; candidate += workers)
                {
                    for (var seed = firstSeed; seed < firstSeed + count; seed++)
                    {
                        var lastChange = 0;
                        (int Area, bool Camp, int Scroll, int Kills, int Health) previous = default;
                        bool Stalled(Game game)
                        {
                            var health = 0;
                            foreach (var actor in game.Actors)
                                if (actor.IsEnemy && actor.Health > 0)
                                    health += actor.Health;
                            var state = (game.AreaIndex, game.IsCamp, (int)game.Progress / 4, game.Kills, health);
                            if (state != previous)
                                (previous, lastChange) = (state, game.TickCount);
                            return game.TickCount - lastChange >= 1200;
                        }

                        CastleEntry? entry = null;
                        if (entries != null)
                            entry = shortTrial ? CastleEntry.Sample(seed, trainingEntries!, lastLife!) :
                                CastleEntry.Sample(seed, selectionEntries!, []);
                        var stages = campaigns[worker].Run(hero, seed, population[candidate].Read, shortTrial ? Stalled : null,
                            startingArea: targetStage > 0 && (shortTrial || entry != null) ? (targetStage - 1) / 2 : 0, entry: entry);
                        foreach (var s in stages)
                        {
                            if (targetStage > 0 && s.Stage == targetStage)
                            {
                                if (s.Outcome == "cleared")
                                    wins[candidate]++;
                                scores[candidate] += 0.01 * s.Scroll + s.Kills - 12 * s.Deaths + s.Health * 0.1;
                                if (entries != null && s.AdderHealth.HasValue)
                                    scores[candidate] += (64 - s.AdderHealth.Value) * 0.5;
                                break;
                            }
                            if (s.Outcome == "cleared")
                                scores[candidate] += 100;
                            scores[candidate] += Math.Clamp((s.Scroll - 4096) / 1216.0, 0, 1) * 8 + s.Kills * 0.25 - s.Deaths * 5;
                            if (s.Stage == 9 && s.Outcome == "cleared")
                            {
                                wins[candidate]++;
                                scores[candidate] += 1000 + 10 * s.Reserves + s.Health * 0.1;
                            }
                        }
                    }
                }
            });
            // Rank by clears first, then by progress and survival.
            var order = Enumerable.Range(0, population.Length).OrderByDescending(i => wins[i])
                .ThenByDescending(i => scores[i]).ToArray();
            var objective = targetStage > 0 ? $"Stage {targetStage} clears" : "wins";
            Console.WriteLine($"Seeds {firstSeed}–{firstSeed + count - 1}, best {wins[order[0]]}/{count} {objective}, " +
                $"mean reward {scores[order[0]] / count:F1}, {population.Length} candidates.");
            return order.Select(i => population[i]).ToArray();
        }
    }
}
