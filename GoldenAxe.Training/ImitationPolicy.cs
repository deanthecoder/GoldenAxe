using System.Text.Json;

namespace GoldenAxe.Training;

internal sealed class ImitationPolicy
{
    private readonly float[] m_observation = new float[PolicyObservation.Count];
    private readonly int[] m_features, m_left, m_right, m_actions;
    private readonly double[] m_thresholds;

    public ImitationPolicy(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(file));
        var tree = document.RootElement;
        if (tree.GetProperty("version").GetInt32() != PolicyObservation.Version ||
            tree.GetProperty("features").GetInt32() != PolicyObservation.Count)
            throw new InvalidDataException("The model uses a different observation layout.");
        m_features = tree.GetProperty("feature").Deserialize<int[]>()!;
        m_left = tree.GetProperty("left").Deserialize<int[]>()!;
        m_right = tree.GetProperty("right").Deserialize<int[]>()!;
        m_actions = tree.GetProperty("action").Deserialize<int[]>()!;
        m_thresholds = tree.GetProperty("threshold").Deserialize<double[]>()!;
    }

    public GameInput Read(Game game)
    {
        PolicyObservation.Write(game, m_observation);
        var node = 0;
        while (m_left[node] >= 0)
            node = m_observation[m_features[node]] <= m_thresholds[node] ? m_left[node] : m_right[node];
        return PolicyAction.Decode(m_actions[node]);
    }
}
