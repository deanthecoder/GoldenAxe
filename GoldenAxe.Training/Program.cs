// Code authored by Dean Edis (DeanTheCoder).
// Licensed under the MIT License.

using System.Globalization;
using System.Text.Json;
using GoldenAxe;
using GoldenAxe.Training;

const string usage = """
    GoldenAxe.Training [first-seed [count [scores.csv]]]
    GoldenAxe.Training demonstrate samples.bin first-seed count
    GoldenAxe.Training recover model.json samples.bin first-seed count
    GoldenAxe.Training diagnose model.json seed
    GoldenAxe.Training evaluate model.json first-seed count [scores.csv]
    GoldenAxe.Training train-castle recovery.json tactics.json
    GoldenAxe.Training train-stage stage recovery.json tactics.json
    GoldenAxe.Training evaluate-route recovery.json tactics-directory first-seed count [scores.csv]
    GoldenAxe.Training train-finale recovery.json tactics-directory castle-seed.json
    GoldenAxe.Training diagnose-route recovery.json tactics-directory seed
    GoldenAxe.Training watch-route recovery.json tactics-directory seed
    GoldenAxe.Training teach-nn recovery.json tactics-directory samples.bin first-seed count [student.nn]
    GoldenAxe.Training recover-stageN recovery.json tactics-directory samples.bin first-seed count student.nn (N = 1, 3, 5, 7, 9)
    GoldenAxe.Training recover-castle-nn recovery.json tactics-directory samples.bin first-seed count student.nn
    GoldenAxe.Training evaluate-nn student.nn first-seed count [scores.csv]
    GoldenAxe.Training reward-nn initial.nn trained.nn
    GoldenAxe.Training reward-castle-nn castle.nn trained.nn campaign-scores.csv
    GoldenAxe.Training trial-castle-nn campaign-scores.csv first-seed count model.nn [other.nn ...]
    GoldenAxe.Training explore-nn initial.nn output.nn stall-ticks temperature
    GoldenAxe.Training reward-stageN stageN.nn trained.nn (N = 1, 3, 5, 7, 9)
    GoldenAxe.Training watch-nn student.nn seed
    GoldenAxe.Training trace-magic-nn student.nn seed
    GoldenAxe.Training evaluate-castle recovery.json tactics.json first-seed count [scores.csv]
    """;
if (args is ["--help"] or ["-h"])
{
    Console.WriteLine(usage);
    return 0;
}

var tyris = Array.FindIndex(HeroDefinition.All, hero => hero.MagicKey == "tyris");
if (args is ["trace-magic-nn", var traceModel, var magicSeed] && int.TryParse(magicSeed, out var traceSeed) && traceSeed >= 0)
{
    CastleMagicTrace.Run(tyris, traceSeed, new NeuralPolicy(traceModel));
    return 0;
}
if (args is ["trial-castle-nn", var entryFile, var trialStart, var trialCount, .. var models] && models.Length > 0 &&
    int.TryParse(trialStart, out var startSeed) && startSeed >= 0 && int.TryParse(trialCount, out var trials) &&
    trials > 0 && (long)startSeed + trials - 1 <= int.MaxValue)
{
    var entries = CastleEntry.Read(entryFile);
    var lastLife = entries.Where(entry => entry.Reserves == 0).ToArray();
    Parallel.ForEach(models, new ParallelOptions { MaxDegreeOfParallelism = 6 }, model =>
    {
        var policy = new NeuralPolicy(model);
        var runner = new HeadlessCampaign();
        var wins = 0;
        var deaths = 0;
        foreach (var seed in Enumerable.Range(startSeed, trials))
        {
            var entry = CastleEntry.Sample(seed, entries, lastLife);
            var score = runner.Run(tyris, seed, policy.Read, startingArea: 4, entry: entry).Single();
            if (score.Outcome == "cleared") wins++;
            deaths += score.Deaths;
        }
        Console.WriteLine($"{Path.GetFileName(model)},{wins},{trials},{deaths}");
    });
    return 0;
}
if (args is ["reward-castle-nn", var castleCandidate, var rewardedCastle, var entryScores])
{
    NeuralRewardTrainer.Train(tyris, castleCandidate, rewardedCastle, 9, CastleEntry.Read(entryScores));
    return 0;
}
if (args is ["explore-nn", var greedyModel, var exploratoryModel, var delay, var heat] &&
    int.TryParse(delay, out var ticks) && float.TryParse(heat, CultureInfo.InvariantCulture, out var temperature))
{
    var model = new NeuralPolicy(greedyModel);
    model.SetExploration(ticks, temperature);
    model.Save(exploratoryModel);
    return 0;
}
static int TargetStage(string command, string prefix) =>
    command.StartsWith(prefix, StringComparison.Ordinal) && command.Length == prefix.Length + 1 &&
    command[^1] is '1' or '3' or '5' or '7' or '9' ? command[^1] - '0' : 0;

if (args is [var rewardCommand, var initialNetwork, var trainedNetwork] &&
    (rewardCommand == "reward-nn" || TargetStage(rewardCommand, "reward-stage") != 0))
{
    NeuralRewardTrainer.Train(tyris, initialNetwork, trainedNetwork, TargetStage(rewardCommand, "reward-stage"));
    return 0;
}
if (args is ["train-castle", var recoveryFile, var tacticsFile])
{
    StageTrainer.Train(recoveryFile, tacticsFile, tyris);
    return 0;
}
if (args is ["train-stage", var stageNumber, var recoveryModel, var stageModel] &&
    int.TryParse(stageNumber, out var stageToTrain) && stageToTrain is 1 or 3 or 5 or 7 or 9)
{
    StageTrainer.Train(recoveryModel, stageModel, tyris, stageToTrain, survival: true);
    return 0;
}
var tactics = new Dictionary<int, StagePolicy>();
StagePolicy? finale = null;
var diagnoseRoute = args.Length == 4 && args[0] == "diagnose-route";
var watchRoute = args.Length == 4 && args[0] == "watch-route";
var castleInputs = args.Length == 7 && args[0] == "recover-castle-nn";
var recoveryStage = castleInputs ? 9 : args.Length == 7 ? TargetStage(args[0], "recover-stage") : 0;
var teachNetwork = recoveryStage != 0 || args.Length is 6 or 7 && args[0] == "teach-nn";
var useRoute = diagnoseRoute || args.FirstOrDefault() == "evaluate-route";
var trainFinale = args.Length == 4 && args[0] == "train-finale";
if (teachNetwork || trainFinale || diagnoseRoute || watchRoute || args.Length is 5 or 6 && args[0] is "evaluate-castle" or "evaluate-route")
{
    StagePolicy Load(string path) => JsonSerializer.Deserialize<StagePolicy>(File.ReadAllText(path))
        ?? throw new InvalidDataException($"Missing tactics in {path}.");
    if (args[0] == "evaluate-castle")
        tactics.Add(4, Load(args[2]));
    else
    {
        for (var i = 0; i < ArcadeData.AreaCount; i++)
        {
            var file = Path.Combine(args[2], $"stage{i * 2 + 1}.json");
            if (File.Exists(file))
                tactics.Add(i, Load(file));
        }
        if (tactics.Count == 0)
            throw new InvalidDataException($"No stage profiles found in {args[2]}.");
        if (trainFinale)
        {
            FinaleTrainer.Train(tyris, args[1], args[2], tactics, Load(args[3]));
            return 0;
        }
        var approachFile = Path.Combine(args[2], "castle-approach.json");
        if (File.Exists(approachFile))
            tactics[4] = Load(approachFile);
        var bossFile = Path.Combine(args[2], "death-adder.json");
        if (File.Exists(bossFile))
            finale = Load(bossFile);
        if (teachNetwork)
        {
            if (!int.TryParse(args[4], out var start) || !int.TryParse(args[5], out var games) ||
                start < 0 || games <= 0 || (long)start + games - 1 > int.MaxValue)
            {
                Console.Error.WriteLine(usage);
                return 2;
            }
            var tree = new ImitationPolicy(args[1]);
            NeuralDemonstrations.Record(args[3], start, games, tyris, () => new RouteController(tree, tactics, finale),
                args.Length == 7 ? new NeuralPolicy(args[6]) : null, recoveryStage, castleInputs);
            return 0;
        }
        if (watchRoute)
        {
            if (!int.TryParse(args[3], out var seed) || seed < 0)
            {
                Console.Error.WriteLine(usage);
                return 2;
            }
            var controller = new RouteController(new ImitationPolicy(args[1]), tactics, finale);
            return LiveCampaign.Run(tyris, seed, controller.Read);
        }
    }
    args = [diagnoseRoute ? "diagnose" : "evaluate", args[1], .. args[3..]];
}

if (args is ["watch-nn", var networkFile, var watchSeed] && int.TryParse(watchSeed, out var replaySeed) && replaySeed >= 0)
    return LiveCampaign.Run(tyris, replaySeed, new NeuralPolicy(networkFile).Read);

var neural = args.FirstOrDefault() == "evaluate-nn";
var demonstrating = args.FirstOrDefault() == "demonstrate";
var evaluating = args.FirstOrDefault() == "evaluate";
var recovering = args.FirstOrDefault() == "recover";
var diagnosing = args.FirstOrDefault() == "diagnose";
string? policyFile = null;
string? sampleFile = null;
if (recovering && args.Length == 5)
{
    policyFile = args[1];
    sampleFile = args[2];
    args = args[3..];
}
else if (diagnosing && args.Length == 3)
{
    policyFile = args[1];
    args = [args[2], "1"];
}
else if (demonstrating || evaluating || neural)
{
    if (args.Length < 4 || args.Length > (demonstrating ? 4 : 5))
    {
        Console.Error.WriteLine(usage);
        return 2;
    }
    policyFile = args[1];
    if (demonstrating)
        sampleFile = args[1];
    args = args[2..];
}

var firstSeed = 10000;
var count = 100;
if (args.Length > 3 || args.Length >= 1 && !int.TryParse(args[0], out firstSeed) ||
    args.Length >= 2 && !int.TryParse(args[1], out count) ||
    firstSeed < 0 || count <= 0 || (long)firstSeed + count - 1 > int.MaxValue)
{
    Console.Error.WriteLine(usage);
    return 2;
}

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var campaign = new HeadlessCampaign();
var scores = new List<StageScore>();
var network = neural ? new NeuralPolicy(policyFile!) : null;
var policy = evaluating || recovering || diagnosing ? new ImitationPolicy(policyFile!) : null;
using var samples = sampleFile != null ? new BinaryWriter(File.Create(sampleFile)) : null;
samples?.Write(PolicyObservation.Version);
samples?.Write(PolicyObservation.Count);
var observation = new float[PolicyObservation.Count];
foreach (var seed in Enumerable.Range(firstSeed, count))
{
    if (network != null)
    {
        scores.AddRange(campaign.Run(tyris, seed, network.Read));
        continue;
    }
    var route = useRoute ? new RouteController(policy!, tactics, finale) : null;
    GameInput Predict(Game game) => route != null ? route.Read(game) :
        !game.IsCamp && tactics.TryGetValue(game.AreaIndex, out var combat) ? combat.Read(game, policy!) : policy!.Read(game);
    if (evaluating)
    {
        scores.AddRange(campaign.Run(tyris, seed, Predict));
        continue;
    }
    var controller = new CodedController();
    GameInput Demonstrate(Game game)
    {
        var input = controller.Read(game);
        var prediction = policy == null ? input : Predict(game);
        if (diagnosing)
        {
            if (game.TickCount >= 35000 && game.TickCount % 119 == 0 ||
                game.Hero.State == FighterState.Respawning && game.Hero.StateTicks == 0)
            {
                var hero = game.Hero.Mount ?? game.Hero;
                var enemies = game.Actors.Where(a => a.IsEnemy && a.Health > 0)
                    .Select(a => $"{a.Kind}/{a.State} dx={a.X - hero.X:F0} dz={a.Z - hero.Z:F0}");
                Console.WriteLine($"area {game.AreaIndex} tick {game.TickCount} {hero.Kind}/{hero.State} x={hero.X:F0} z={hero.Z:F0} ground={game.Ground(hero.X, hero.Z)} " +
                    $"learner={prediction} teacher={input} enemies=[{string.Join(", ", enemies)}]");
            }
            return prediction;
        }
        if (!game.Complete && (game.TickCount % 4 == seed % 4 || input.Magic || input.Dismount))
        {
            PolicyObservation.Write(game, observation);
            foreach (var value in observation)
                samples!.Write(value);
            samples!.Write(PolicyAction.Encode(input));
        }
        // Let the learner encounter trouble, then record how the teacher plays out of it.
        return recovering && game.TickCount % 480 < 300 ? prediction : input;
    }
    scores.AddRange(campaign.Run(tyris, seed, demonstrating || recovering || diagnosing ? Demonstrate : controller.Read));
}

if (args.Length == 3)
{
    using var output = File.CreateText(args[2]);
    output.WriteLine("seed,stage,outcome,ticks,kills,deaths,reserves,health,potions,scroll,adder_health");
    foreach (var s in scores)
        output.WriteLine($"{s.Seed},{s.Stage},{s.Outcome},{s.Ticks},{s.Kills},{s.Deaths},{s.Reserves},{s.Health},{s.Potions},{s.Scroll},{s.AdderHealth}");
}

var controllerName = neural ? "neural network" : recovering ? "mixed teacher and learner" : evaluating || diagnosing ? "learned controller" : "coded controller";
Console.WriteLine($"Tyris | {controllerName} | seeds {firstSeed} to {(long)firstSeed + count - 1}");
Console.WriteLine("Stage  Entered  Cleared  Game over  Timeout  Deaths");
foreach (var stage in scores.GroupBy(s => s.Stage).OrderBy(g => g.Key))
{
    var cleared = stage.Count(s => s.Outcome == "cleared");
    var lost = stage.Count(s => s.Outcome == "game_over");
    var timedOut = stage.Count(s => s.Outcome == "timeout");
    Console.WriteLine($"{stage.Key,5}  {stage.Count(),7}  {cleared,7}  {lost,9}  {timedOut,7}  {stage.Sum(s => s.Deaths),6}");
}

var wins = scores.Where(s => s.Stage == ArcadeData.AreaCount * 2 - 1 && s.Outcome == "cleared").ToArray();
Console.WriteLine($"Campaign clears: {wins.Length}/{count} ({100.0 * wins.Length / count:F1}%).");
Console.WriteLine($"Deaths per attempt: {scores.Sum(s => s.Deaths) / (double)count:F2}.");
if (wins.Length > 0)
    Console.WriteLine($"Mean reserves on victory: {wins.Average(s => s.Reserves):F2}.");
return 0;
