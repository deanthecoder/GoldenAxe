namespace GoldenAxe.Training;

/// <summary>
/// Combat options whose launch range, landing position and timing are selected by policy search.
/// The recovery tree handles travel, pickups and enemies beyond engagement range.
/// </summary>
internal sealed record StagePolicy(int LaunchRange, int LaneRange, int LandingOffset, int ApproachLane,
    int ChargeAge, int MagicTargets, int BossPriority)
{
    public GameInput Read(Game game, ImitationPolicy recovery)
    {
        var hero = game.Hero;
        if (game.IsCamp || game.Complete)
            return recovery.Read(game);
        if (game.AreaIndex == 2 && game.CanAdvance && StageTravel.Bridge(game) is { } crossing)
            return crossing;
        if (game.AreaIndex != ArcadeData.AreaCount - 1 && game.CanAdvance)
            return StageTravel.Advance(game);
        if (hero.Mount != null)
            return recovery.Read(game);

        Fighter? target = null;
        double best = double.PositiveInfinity;
        var targets = 0;
        var incoming = false;
        foreach (var actor in game.Actors)
        {
            if (actor.IsGone)
                continue;
            if (actor.Kind == ActorKind.LightningCharge && actor.Age >= ChargeAge && Math.Abs(actor.X - hero.X) < 140 ||
                actor.Kind == ActorKind.Lightning && (hero.X - actor.X) * actor.Facing is > -12 and < 80)
                incoming = true;
            if (!actor.IsEnemy || actor.Health <= 0 || actor.State == FighterState.Entering)
                continue;
            if (game.CanHitWithMagic(actor))
                targets++;
            var distance = Math.Abs(actor.X - hero.X) + Math.Abs(actor.Z - hero.Z) * 2;
            if (actor.Kind == ActorKind.DeathAdder)
                distance -= BossPriority;
            if (distance < best)
                (target, best) = (actor, distance);
        }

        if (target == null)
            return recovery.Read(game);
        var dx = target.X - hero.X;
        var dz = target.Z - hero.Z;
        var x = Math.Sign(dx);
        if (hero.IsFree && game.Potions > 0 && game.MagicTick < 0 &&
            (targets >= MagicTargets || target.Kind == ActorKind.DeathAdder && game.CanHitWithMagic(target)))
            return new GameInput(Magic: true);
        if (hero.State == FighterState.Jumping)
        {
            var landing = dx - hero.Facing * LandingOffset;
            return new GameInput(Math.Abs(landing) > 1 ? Math.Sign(landing) : 0,
                Math.Abs(dz) > 1 ? Math.Sign(dz) : 0, Attack: true);
        }
        if (hero.IsFree && incoming)
            return new GameInput(x, Jump: true, Run: true);
        if (Math.Abs(dx) > LaunchRange || Math.Abs(dz) > LaneRange || Math.Abs(target.Y - hero.Y) > 32)
            return recovery.Read(game);
        if (hero.IsFree && Math.Abs(dz) < ApproachLane && Math.Abs(dx) < LaunchRange / 2)
        {
            var side = dz >= 0 ? -1 : 1;
            var next = hero.Z + side * 6;
            if (Math.Abs(game.Ground(hero.X, next) - hero.Y) <= 8 && game.ProjectView(hero.X, next, hero.Y).Y is >= 16 and <= 208)
                return new GameInput(Z: side);
        }
        return new GameInput(x == 0 ? hero.Facing : x, Jump: true, Run: true);
    }

    public static StagePolicy Sample(Random random, StagePolicy? parent)
    {
        int Pick(int? previous, int low, int high) => previous.HasValue && random.NextDouble() < 0.65
            ? previous.Value : random.Next(low, high + 1);
        return new StagePolicy(Pick(parent?.LaunchRange, 36, 132), Pick(parent?.LaneRange, 8, 48),
            Pick(parent?.LandingOffset, -8, 18), Pick(parent?.ApproachLane, 0, 12),
            Pick(parent?.ChargeAge, 0, 42), Pick(parent?.MagicTargets, 1, 5), Pick(parent?.BossPriority, 0, 150));
    }
}
