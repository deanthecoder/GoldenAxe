// Code authored by Dean Edis (DeanTheCoder).
// Licensed under the MIT License.

using System.Globalization;
using GoldenAxe;
using GoldenAxe.Training;

const string usage = "Usage: GoldenAxe.Training [first-seed [count [scores.csv]]]";
if (args is ["--help"] or ["-h"])
{
    Console.WriteLine(usage);
    return 0;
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
var tyris = Array.FindIndex(HeroDefinition.All, hero => hero.MagicKey == "tyris");
foreach (var seed in Enumerable.Range(firstSeed, count))
{
    var controller = new CodedController();
    scores.AddRange(campaign.Run(tyris, seed, controller.Read));
}

if (args.Length == 3)
{
    using var output = File.CreateText(args[2]);
    output.WriteLine("seed,stage,outcome,ticks,kills,deaths,reserves,health,potions,scroll,adder_health");
    foreach (var s in scores)
        output.WriteLine($"{s.Seed},{s.Stage},{s.Outcome},{s.Ticks},{s.Kills},{s.Deaths},{s.Reserves},{s.Health},{s.Potions},{s.Scroll},{s.AdderHealth}");
}

Console.WriteLine($"Tyris | coded controller | seeds {firstSeed} to {(long)firstSeed + count - 1}");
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
