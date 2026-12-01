namespace GoldenAxe.Training;

/// <summary>
/// Game-state inputs shared by demonstration recording and neural inference. Distances
/// are relative to the rider or mount. No controller decisions are included.
/// </summary>
internal sealed class NeuralObservation(int version)
{
    public const int Version = 1;
    public const int CastleVersion = 2;
    public const int MagicVersion = 3;
    public const int CastleFeatures = 48;
    private static readonly int KindCount = Enum.GetValues<ActorKind>().Length;
    private static readonly int StateCount = Enum.GetValues<FighterState>().Length;
    private static readonly int[] TerrainX = [-64, -24, -8, 0, 8, 16, 24, 40, 64, Game.HeroBargeDistance];
    private static readonly int[] TerrainZ = [-12, 0, 12];
    // Stage, hero state and kind, self measurements, two enemies, three objects,
    // three counts/flags, motion over four ticks, and the surrounding terrain.
    public static readonly int Count = ArcadeData.AreaCount + StateCount + KindCount + 18 +
        2 * (KindCount + StateCount + 12) + 3 * 7 + 3 + 3 + TerrainX.Length * TerrainZ.Length;

    internal static int Width(int version) => version switch
    {
        Version => Count,
        CastleVersion => Count + CastleFeatures,
        MagicVersion => Count + CastleFeatures + 2,
        _ => throw new InvalidDataException("Unknown neural observation version.")
    };

    private readonly float[] m_values = new float[Width(version)];
    private readonly (double X, double Z, double Y)[] m_history = new (double, double, double)[4];
    private Game? m_game;
    private int m_index;

    public float[] Read(Game game)
    {
        var hero = game.Hero.Mount ?? game.Hero;
        Fighter? nearest = null, vulnerable = null, pickup = null, mount = null, hazard = null;
        double nearDist = double.MaxValue, vulnerableDist = double.MaxValue, pickupDist = double.MaxValue,
            mountDist = double.MaxValue, hazardDist = double.MaxValue;
        var enemies = 0;
        var magicTargets = 0;
        var heavy = false;
        var incomingStrike = false;
        var nearLeft = false;
        var nearRight = false;
        foreach (var actor in game.Actors)
        {
            if (actor == hero || actor.IsGone)
                continue;
            var distance = Math.Abs(actor.X - hero.X) + Math.Abs(actor.Z - hero.Z) * 2;
            if ((actor.IsEnemy || actor.Rider?.IsEnemy == true || actor.Kind == ActorKind.Thief && actor.Items > 0) && actor.Health > 0)
            {
                enemies++;
                if (game.CanHitWithMagic(actor))
                {
                    magicTargets++;
                    if (version == MagicVersion)
                    {
                        heavy |= actor.IsHeavyEnemy;
                        if (Math.Abs(actor.X - hero.X) < 65 && Math.Abs(actor.Z - hero.Z) < 12 &&
                            Math.Abs(actor.Y - hero.Y) < 12 && (actor.IsFree || actor.State == FighterState.Attacking))
                        {
                            nearLeft |= actor.X < hero.X;
                            nearRight |= actor.X > hero.X;
                            incomingStrike |= game.HasImminentStrikeAgainst(actor, hero);
                        }
                    }
                }
                if (distance < nearDist)
                    (nearest, nearDist) = (actor, distance);
                if (actor.Vulnerable && distance < vulnerableDist)
                    (vulnerable, vulnerableDist) = (actor, distance);
            }
            if (actor.Kind is ActorKind.Potion or ActorKind.CampPotion or ActorKind.Food && distance < pickupDist)
                (pickup, pickupDist) = (actor, distance);
            if (actor.IsMount && actor.Rider == null && distance < mountDist)
                (mount, mountDist) = (actor, distance);
            if (actor.Kind is ActorKind.Lightning or ActorKind.LightningCharge or ActorKind.DeathAdder && distance < hazardDist)
                (hazard, hazardDist) = (actor, distance);
        }

        Array.Clear(m_values);
        m_index = 0;
        Category(game.AreaIndex, ArcadeData.AreaCount);
        Category((int)hero.State, StateCount);
        Category((int)hero.Kind, KindCount);
        var screen = game.ProjectView(hero.X, hero.Z, hero.Y);
        var floor = game.Ground(hero.X, hero.Z);
        Add(game.IsCamp ? 1 : 0); Add(game.Boss ? 1 : 0); Add(game.CanAdvance ? 1 : 0);
        Add((hero.X - 4096) / 1024); Add((hero.Z - 4180) / 48);
        Add((screen.X - 160) / 160); Add((screen.Y - 128) / 96);
        Add((hero.Y - floor) / 48); Add(hero.Facing); Add(hero.Vx / 4); Add(hero.Vy / 6);
        Add(game.Hero.Health / (double)Game.MaxHeroHealth); Add(game.Potions / 8.0);
        Add(hero.StateTicks / 40.0); Add(hero.Cooldown / 40.0); Add(hero.Invulnerable / 60.0);
        Add((game.FindFloor(hero.X + 24, hero.Z) - hero.Z) / 24);
        Add(hero.Animation.Index / 8.0);
        Enemy(nearest, hero);
        Enemy(vulnerable, hero);
        Object(pickup, hero); Object(mount, hero); Object(hazard, hero);
        Add(enemies / 4.0); Add(magicTargets / 4.0); Add(game.MagicTick >= 0 ? 1 : 0);

        if (game != m_game)
        {
            Array.Fill(m_history, (hero.X, hero.Z, hero.Y));
            m_game = game;
        }
        var slot = game.TickCount % m_history.Length;
        var previous = m_history[slot];
        Add((hero.X - previous.X) / 8); Add((hero.Z - previous.Z) / 4); Add((hero.Y - previous.Y) / 12);
        m_history[slot] = (hero.X, hero.Z, hero.Y);

        foreach (var x in TerrainX)
        foreach (var z in TerrainZ)
            Add((game.Ground(hero.X + x, hero.Z + z) - floor) / 32);
        if (version >= CastleVersion && game.AreaIndex == ArcadeData.AreaCount - 1)
            Castle(game, hero);
        if (version == MagicVersion)
        {
            m_values[^2] = heavy ? 1 : 0;
            m_values[^1] = incomingStrike || nearLeft && nearRight ? 1 : 0;
        }
        return m_values;
    }

    private void Castle(Game game, Fighter hero)
    {
        Fighter? opponent = null, boss = null, charge = null, bolt = null;
        var nearest = double.PositiveInfinity;
        foreach (var actor in game.Actors)
        {
            if (actor.IsGone)
                continue;
            if (actor.Kind == ActorKind.LightningCharge && (charge == null || Math.Abs(actor.X - hero.X) < Math.Abs(charge.X - hero.X)))
                charge = actor;
            if (actor.Kind == ActorKind.Lightning && (bolt == null || Math.Abs(actor.X - hero.X) < Math.Abs(bolt.X - hero.X)))
                bolt = actor;
            if (actor.Kind == ActorKind.DeathAdder && actor.Health > 0)
                boss = actor;
            else if (actor.IsEnemy && actor.Health > 0 && actor.State != FighterState.Entering)
            {
                var distance = Math.Abs(actor.X - hero.X) + 2 * Math.Abs(actor.Z - hero.Z);
                if (distance < nearest)
                    (opponent, nearest) = (actor, distance);
            }
        }
        Combatant(opponent);
        Combatant(boss);
        Projectile(charge);
        Projectile(bolt);
        Add(hero.IsFree ? 1 : 0); Add(game.Lives / 2.0);
        Add((game.Ground(hero.X, hero.Z - 6) - hero.Y) / 8);
        Add((game.Ground(hero.X, hero.Z + 6) - hero.Y) / 8);
        Add(game.ProjectView(hero.X, hero.Z - 6, hero.Y).Y / 100.0);
        Add(game.ProjectView(hero.X, hero.Z + 6, hero.Y).Y / 100.0);
        Add(hero.Moves.Jump == 0 ? 0 : 1); Add(game.Hero.Mount == null ? 0 : 1);

        void Combatant(Fighter? actor)
        {
            if (actor == null) { m_index += 12; return; }
            var dx = actor.X - hero.X;
            var dz = actor.Z - hero.Z;
            Add(1); Add(dx / 64); Add(dx / 12); Add(dz / 16); Add(dz / 3);
            Add((actor.Y - hero.Y) / 24); Add(dx * hero.Facing / 16);
            Add(Math.Abs(dx) / 64); Add(Math.Abs(dz) / 16);
            Add(actor.Health / 64.0); Add(actor.State == FighterState.Entering ? 1 : 0);
            Add(game.CanHitWithMagic(actor) ? 1 : 0);
        }
        void Projectile(Fighter? actor)
        {
            if (actor == null) { m_index += 8; return; }
            var dx = actor.X - hero.X;
            Add(1); Add(dx / 80); Add((actor.Z - hero.Z) / 16);
            Add(actor.Age / 30.0); Add(actor.Facing); Add(dx * actor.Facing / 40);
            Add(actor.Vx / 4); Add(Math.Abs(dx) / 64);
        }
    }

    private void Enemy(Fighter? actor, Fighter hero)
    {
        Category(actor == null ? -1 : (int)actor.Kind, KindCount);
        Category(actor == null ? -1 : (int)actor.State, StateCount);
        if (actor == null)
        {
            m_index += 12;
            return;
        }
        var dx = actor.X - hero.X;
        var dz = actor.Z - hero.Z;
        Add(dx / 64); Add(dx / 12); Add(dz / 16); Add(dz / 4); Add((actor.Y - hero.Y) / 24);
        Add(actor.Facing); Add(actor.Vx / 4); Add(actor.Health / 32.0); Add(actor.StateTicks / 40.0);
        Add(actor.FoodThief ? 1 : 0); Add(actor.Invulnerable / 30.0); Add(actor.Items / 4.0);
    }

    private void Object(Fighter? actor, Fighter hero)
    {
        if (actor == null)
        {
            m_index += 7;
            return;
        }
        Add(1); Add((int)actor.Kind / (double)KindCount);
        Add((actor.X - hero.X) / 64); Add((actor.Z - hero.Z) / 16); Add((actor.Y - hero.Y) / 32);
        Add(actor.Facing); Add(actor.Age / 60.0);
    }

    private void Category(int value, int size)
    {
        if (value >= 0)
            m_values[m_index + value] = 1;
        m_index += size;
    }

    private void Add(double value) => m_values[m_index++] = (float)Math.Clamp(value, -3, 3);
}
