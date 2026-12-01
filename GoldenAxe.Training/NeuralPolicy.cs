using System.Numerics.Tensors;

namespace GoldenAxe.Training;

/// <summary>
/// Feed-forward ReLU classifier. All movement and button choices come from its logits.
/// </summary>
internal sealed class NeuralPolicy
{
    private readonly NeuralObservation m_observation;
    private readonly int m_version, m_inputCount;
    private readonly float[][] m_weights, m_biases, m_outputs;
    private readonly int[] m_actions;
    private readonly int[]? m_prefixWidths;
    private readonly bool m_castleUnitsInactiveElsewhere;
    private NeuralExploration? m_exploration;
    internal int ObservationVersion => m_version;
    internal bool UsesCastleInputs => m_version >= NeuralObservation.CastleVersion;

    public NeuralPolicy(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("GANN"u8))
            throw new InvalidDataException("Incompatible Tyris neural policy.");
        m_version = reader.ReadInt32();
        m_inputCount = reader.ReadInt32();
        if (m_inputCount != NeuralObservation.Width(m_version))
            throw new InvalidDataException("Incompatible Tyris neural observation.");
        m_observation = new NeuralObservation(m_version);
        var layers = reader.ReadInt32();
        if (layers is < 1 or > 8)
            throw new InvalidDataException("Invalid layer count.");
        m_weights = new float[layers][];
        m_biases = new float[layers][];
        m_outputs = new float[layers][];
        var inputs = m_inputCount;
        for (var layer = 0; layer < layers; layer++)
        {
            var width = reader.ReadInt32();
            if (width is < 1 or > 4096)
                throw new InvalidDataException("Invalid neural layer width.");
            m_weights[layer] = ReadFloats(inputs * width);
            m_biases[layer] = ReadFloats(width);
            m_outputs[layer] = new float[width];
            inputs = width;
        }
        m_actions = new int[inputs];
        for (var i = 0; i < inputs; i++)
            m_actions[i] = reader.ReadInt32();
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            var tag = reader.ReadBytes(4).AsSpan();
            if (tag.SequenceEqual("GEXP"u8) && m_exploration == null)
                SetExploration(reader.ReadInt32(), reader.ReadSingle());
            else if (tag.SequenceEqual("GSPL"u8) && UsesCastleInputs && layers == 3 && m_prefixWidths == null)
            {
                m_prefixWidths = [NeuralObservation.Count, reader.ReadInt32(), reader.ReadInt32()];
                for (var i = 1; i < 3; i++)
                    if (m_prefixWidths[i] <= 0 || m_prefixWidths[i] >= m_outputs[i - 1].Length)
                        throw new InvalidDataException("Invalid neural layer split.");
            }
            else
                throw new InvalidDataException("Unknown neural policy extension.");
        }
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException("Unexpected data after the neural policy.");
        m_castleUnitsInactiveElsewhere = CastleSuffixIsInactive();

        float[] ReadFloats(int count)
        {
            var values = new float[count];
            for (var i = 0; i < count; i++)
                values[i] = reader.ReadSingle();
            return values;
        }
    }

    public GameInput Read(Game game) => Choose(m_observation.Read(game), game);

    private bool CastleSuffixIsInactive()
    {
        if (m_prefixWidths == null || m_version != NeuralObservation.CastleVersion)
            return false;
        // In an earlier area the castle observations are zero, the area is one-hot,
        // and all remaining inputs lie in [-3, 3].
        for (var i = m_prefixWidths[1]; i < m_outputs[0].Length; i++)
        {
            var row = m_weights[0].AsSpan(i * m_inputCount, NeuralObservation.Count);
            var upper = (double)m_biases[0][i] + Math.Max(Math.Max(row[0], row[1]), Math.Max(row[2], row[3]));
            foreach (var weight in row[5..])
                upper += 3.0 * Math.Abs(weight);
            if (upper > 0)
                return false;
        }
        for (var i = m_prefixWidths[2]; i < m_outputs[1].Length; i++)
            if (m_biases[1][i] > 0 || m_weights[1].AsSpan(i * m_outputs[0].Length, m_prefixWidths[1]).ContainsAnyExcept(0f))
                return false;
        return true;
    }

    public void SetExploration(int delay, float temperature)
    {
        if (delay <= 0 || !float.IsFinite(temperature) || temperature <= 0)
            throw new InvalidDataException("Exploration delay and temperature must be positive.");
        m_exploration = new NeuralExploration(delay, temperature);
    }

    private NeuralPolicy(NeuralPolicy parent)
    {
        m_version = parent.m_version;
        m_inputCount = parent.m_inputCount;
        m_prefixWidths = parent.m_prefixWidths;
        m_castleUnitsInactiveElsewhere = parent.m_castleUnitsInactiveElsewhere;
        m_observation = new NeuralObservation(m_version);
        // Hidden layers are frozen during reward training. Each rollout has private
        // activations and its own trainable output layer.
        m_actions = parent.m_actions;
        if (parent.m_exploration is { } exploration)
            SetExploration(exploration.Delay, exploration.Temperature);
        m_weights = (float[][])parent.m_weights.Clone();
        m_biases = (float[][])parent.m_biases.Clone();
        m_weights[^1] = (float[])m_weights[^1].Clone();
        m_biases[^1] = (float[])m_biases[^1].Clone();
        m_outputs = parent.m_outputs.Select(layer => new float[layer.Length]).ToArray();
    }

    public NeuralPolicy VaryOutput(Random random, double scale, int? lastUnits = null)
    {
        var child = new NeuralPolicy(this);
        var width = m_weights[^1].Length / m_actions.Length;
        if (lastUnits is < 1 || lastUnits > width)
            throw new ArgumentOutOfRangeException(nameof(lastUnits));
        for (var action = 0; action < m_actions.Length; action++)
        {
            if (random.Next(3) != 0)
                continue;
            if (!lastUnits.HasValue)
                child.m_biases[^1][action] += Offset(0.8);
            for (var i = width - (lastUnits ?? width); i < width; i++)
                child.m_weights[^1][action * width + i] += Offset(0.09);
        }
        return child;

        float Offset(double range) => (float)((2 * random.NextDouble() - 1) * scale * range);
    }

    public void Save(string path)
    {
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("GANN"u8);
        writer.Write(m_version);
        writer.Write(m_inputCount);
        writer.Write(m_outputs.Length);
        for (var layer = 0; layer < m_outputs.Length; layer++)
        {
            writer.Write(m_outputs[layer].Length);
            foreach (var weight in m_weights[layer])
                writer.Write(weight);
            foreach (var bias in m_biases[layer])
                writer.Write(bias);
        }
        foreach (var action in m_actions)
            writer.Write(action);
        if (m_exploration is { } exploration)
        {
            writer.Write("GEXP"u8);
            writer.Write(exploration.Delay);
            writer.Write(exploration.Temperature);
        }
        if (m_prefixWidths != null)
        {
            writer.Write("GSPL"u8);
            writer.Write(m_prefixWidths[1]);
            writer.Write(m_prefixWidths[2]);
        }
    }

    public GameInput Choose(float[] inputs, Game? game = null)
    {
        var width = m_inputCount;
        var prefixOnly = m_castleUnitsInactiveElsewhere && inputs[4] == 0;
        for (var layer = 0; layer < m_outputs.Length; layer++)
        {
            var output = m_outputs[layer];
            var split = m_prefixWidths?[layer] ?? width;
            var active = prefixOnly && layer < 2 ? m_prefixWidths![layer + 1] : output.Length;
            for (var i = 0; i < active; i++)
            {
                var weights = m_weights[layer].AsSpan(i * width, width);
                // Keep the parent's dot-product reduction order when appending castle units.
                var score = m_biases[layer][i] + TensorPrimitives.Dot(inputs.AsSpan(0, split), weights[..split]);
                if (!prefixOnly && split < width)
                    score += TensorPrimitives.Dot(inputs.AsSpan(split, width - split), weights[split..]);
                output[i] = layer == m_outputs.Length - 1 ? score : Math.Max(0, score);
            }
            inputs = output;
            width = output.Length;
        }
        var chosen = TensorPrimitives.IndexOfMax(inputs);
        if (game != null && m_exploration != null)
            chosen = m_exploration.Select(game, inputs, chosen);
        return PolicyAction.Decode(m_actions[chosen]);
    }
}
