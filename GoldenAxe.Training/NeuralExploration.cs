namespace GoldenAxe.Training;

/// <summary>
/// Samples the network's action scores during a prolonged lack of campaign progress.
/// </summary>
internal sealed class NeuralExploration(int delay, float temperature)
{
    internal int Delay { get; } = delay;
    internal float Temperature { get; } = temperature;
    private Game? m_game;
    private int m_progress, m_lastChange, m_enemyHealth, m_kills, m_block = -1;
    private float[] m_noise = [];

    public int Select(Game game, float[] logits, int greedy)
    {
        if (game.IsCamp || game.Complete)
            return greedy;
        var health = 0;
        foreach (var actor in game.Actors)
            if (actor.IsEnemy && !actor.IsGone && actor.Health > 0)
                health += actor.Health;
        var progress = (int)game.Progress / 8;
        if (game != m_game || progress > m_progress || health != m_enemyHealth || game.Kills != m_kills)
        {
            if (game != m_game)
                m_block = -1;
            m_progress = game == m_game ? Math.Max(m_progress, progress) : progress;
            m_game = game;
            m_enemyHealth = health;
            m_kills = game.Kills;
            m_lastChange = game.TickCount;
        }
        var stalled = game.TickCount - m_lastChange;
        if (stalled < Delay)
            return greedy;

        // Keep the same preferences for eight ticks so a movement input has time to act.
        var block = game.TickCount / 8;
        if (block != m_block || m_noise.Length != logits.Length)
        {
            m_block = block;
            var random = new Random(31 * block + game.AreaIndex);
            if (m_noise.Length != logits.Length)
                m_noise = new float[logits.Length];
            for (var i = 0; i < m_noise.Length; i++)
                m_noise[i] = (float)-Math.Log(-Math.Log(Math.Max(double.Epsilon, random.NextDouble())));
        }
        // Gumbel-max samples the categorical distribution directly from its logits.
        var scale = Temperature * Math.Min(1f, (stalled - Delay + 1f) / Delay);
        var best = greedy;
        for (var i = 0; i < logits.Length; i++)
            if (logits[i] + scale * m_noise[i] > logits[best] + scale * m_noise[best])
                best = i;
        return best;
    }
}
