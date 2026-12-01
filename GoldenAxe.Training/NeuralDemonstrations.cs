using System.Runtime.InteropServices;

namespace GoldenAxe.Training;

internal static class NeuralDemonstrations
{
    public static void Record(string path, int firstSeed, int count, int hero, Func<RouteController> makeTeacher,
        NeuralPolicy? student, int recoveryStage = 0, bool castleInputs = false)
    {
        var campaign = new HeadlessCampaign();
        var version = Math.Max(castleInputs ? NeuralObservation.CastleVersion : NeuralObservation.Version,
            student?.ObservationVersion ?? NeuralObservation.Version);
        var sampleVersion = castleInputs ? NeuralObservation.CastleVersion : version;
        var sampleWidth = NeuralObservation.Width(sampleVersion);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("GADS"u8);
        writer.Write(sampleVersion);
        writer.Write(sampleWidth);
        var rows = 0;
        var wins = 0;
        foreach (var seed in Enumerable.Range(firstSeed, count))
        {
            var teacher = makeTeacher();
            var observation = new NeuralObservation(version);
            GameInput Read(Game game)
            {
                var label = teacher.Read(game);
                if (recoveryStage != 0 && (game.AreaIndex != (recoveryStage - 1) / 2 || game.IsCamp))
                {
                    // Alternate the approach to later stages to cover depleted lives and inventory.
                    return recoveryStage >= 5 && seed % 2 != 0 ? student!.Read(game) : label;
                }
                var values = observation.Read(game);
                var stride = castleInputs ? 2 : 4;
                if (!game.Complete && (game.TickCount % stride == seed % stride || label.Magic || label.Dismount))
                {
                    writer.Write(MemoryMarshal.AsBytes(values.AsSpan(0, sampleWidth)));
                    writer.Write(PolicyAction.Encode(label));
                    rows++;
                }
                var studentTurn = recoveryStage != 0 ? game.TickCount % 1560 < 1200 : game.TickCount % 480 < 300;
                return student != null && studentTurn ? student.Choose(values, game) : label;
            }
            var stages = campaign.Run(hero, seed, Read);
            var end = recoveryStage != 0 ? stages.First(s => s.Stage == recoveryStage || s.Outcome != "cleared") : stages.Last();
            if (end.Stage == (recoveryStage != 0 ? recoveryStage : 9) && end.Outcome == "cleared")
                wins++;
        }
        Console.WriteLine($"{rows:N0} labeled ticks from seeds {firstSeed}–{(long)firstSeed + count - 1}; {wins}/{count} clears during collection.");
    }
}
