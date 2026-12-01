namespace GoldenAxe.Training;

/// <summary>
/// Combines the stage profiles, and breaks off an approach when the camera and fight stop progressing.
/// </summary>
internal sealed class RouteController(ImitationPolicy recovery, IReadOnlyDictionary<int, StagePolicy> tactics, StagePolicy? finale = null)
{
    private Game? m_game;
    private (int Scroll, int Kills, int EnemyHealth) m_lastScore;
    private int m_lastProgress;

    public GameInput Read(Game game)
    {
        if (game.IsCamp || game.Complete)
            return recovery.Read(game);
        tactics.TryGetValue(game.AreaIndex, out var policy);

        var health = 0;
        Fighter? nearest = null;
        var hero = game.Hero.Mount ?? game.Hero;
        var closest = double.PositiveInfinity;
        foreach (var enemy in game.Actors)
        {
            if (!enemy.IsEnemy || enemy.Health <= 0 || enemy.IsGone)
                continue;
            health += enemy.Health;
            if (enemy.Kind == ActorKind.DeathAdder && finale != null)
                policy = finale;
            var distance = Math.Abs(enemy.X - hero.X) + 2 * Math.Abs(enemy.Z - hero.Z);
            if (distance < closest)
                (nearest, closest) = (enemy, distance);
        }
        var score = ((int)game.Progress / 4, game.Kills, health);
        if (m_game != game || m_lastScore != score)
        {
            m_game = game;
            m_lastScore = score;
            m_lastProgress = game.TickCount;
        }
        var stalled = game.TickCount - m_lastProgress;
        if (stalled < (policy == null ? 900 : 360) || stalled % 360 >= 180)
            return policy == null ? recovery.Read(game) : policy.Read(game, recovery);

        // Interrupt a looping approach. A running jump can climb a bank that the
        // walking controller keeps pushing against, even when the enemy is on top.
        if (hero.IsMount)
            return new GameInput(Dismount: true);
        var dx = nearest == null ? 64 : nearest.X - hero.X;
        var dz = nearest == null ? game.FindFloor(hero.X + 48, hero.Z) - hero.Z : nearest.Z - hero.Z;
        var x = Math.Sign(dx);
        var z = Math.Abs(dz) > 2 ? Math.Sign(dz) : 0;
        if (hero.State == FighterState.Jumping)
            return new GameInput(Math.Abs(dx) > 5 ? x : 0, z, Attack: nearest != null);
        if (game.AreaIndex == 2 && game.CanAdvance && StageTravel.Bridge(game) is { } bridge)
            return bridge;
        if (nearest != null && Math.Abs(dx) < 40 && Math.Abs(dz) < 6 &&
            Math.Abs(hero.Y - nearest.Y) <= 12 && stalled / 360 % 2 == 0)
            return new GameInput(x, Attack: true);
        return new GameInput(x == 0 ? hero.Facing : x, z, Jump: true, Run: true);
    }
}
