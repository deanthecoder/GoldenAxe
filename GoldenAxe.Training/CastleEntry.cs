namespace GoldenAxe.Training;

internal sealed record CastleEntry(int Health, int Reserves, int Potions)
{
    public static CastleEntry Sample(int seed, CastleEntry[] entries, CastleEntry[] lastLife)
    {
        var pool = seed % 2 == 0 && lastLife.Length > 0 ? lastLife : entries;
        return pool[new Random(seed).Next(pool.Length)];
    }

    public static CastleEntry[] Read(string path)
    {
        using var reader = File.OpenText(path);
        if (reader.ReadLine() != "seed,stage,outcome,ticks,kills,deaths,reserves,health,potions,scroll,adder_health")
            throw new InvalidDataException("Expected a headless campaign score CSV.");
        var entries = new List<CastleEntry>();
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split(',');
            if (fields[1] == "8" && fields[2] == "cleared")
                entries.Add(new CastleEntry(int.Parse(fields[7]), int.Parse(fields[6]), int.Parse(fields[8])));
        }
        if (entries.Count == 0)
            throw new InvalidDataException("The score file contains no castle entries.");
        return entries.ToArray();
    }
}
