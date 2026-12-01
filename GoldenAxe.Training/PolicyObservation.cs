namespace GoldenAxe.Training;

internal static class PolicyObservation
{
    public const int Version = 1;
    public const int Count = 39;

    public static void Write(Game game, float[] values)
    {
        var hero = game.Hero.Mount ?? game.Hero;
        Fighter? target = null, pickup = null, mount = null;
        double targetDistance = double.PositiveInfinity, pickupDistance = double.PositiveInfinity, mountDistance = double.PositiveInfinity;
        var nearby = 0;
        foreach (var actor in game.Actors)
        {
            if (actor.IsGone || actor == hero)
                continue;
            var dx = Math.Abs(actor.X - hero.X);
            var dz = Math.Abs(actor.Z - hero.Z);
            var distance = dx + 3 * dz;
            if (actor.Vulnerable && (actor.IsEnemy || actor.Rider?.IsEnemy == true || actor.Kind == ActorKind.Thief && actor.Items > 0))
            {
                if (dx < 64 && dz < 12)
                    nearby++;
                if (distance < targetDistance)
                    (target, targetDistance) = (actor, distance);
            }
            if (actor.Kind is ActorKind.Potion or ActorKind.CampPotion or ActorKind.Food && distance < pickupDistance)
                (pickup, pickupDistance) = (actor, distance);
            if (actor.IsMount && actor.Rider == null && distance < mountDistance)
                (mount, mountDistance) = (actor, distance);
        }

        var i = 0;
        void Add(double value) => values[i++] = (float)value;
        Add(game.AreaIndex);
        Add(game.IsCamp ? 1 : 0);
        Add(game.CanAdvance ? 1 : 0);
        Add(game.ProjectView(hero.X, hero.Z, hero.Y).X);
        Add(hero.X);
        Add(hero.Z);
        Add(hero.Y - game.Ground(hero.X, hero.Z));
        Add((int)hero.State);
        Add(hero.Facing);
        Add(hero.Vx);
        Add(hero.Vy);
        Add(hero.IsMount ? (int)hero.Kind : -1);
        Add(game.Hero.Health);
        Add(game.Potions);
        Add(nearby);
        Add(target == null ? -1 : (int)target.Kind);
        Add((target?.X ?? hero.X) - hero.X);
        Add((target?.Z ?? hero.Z) - hero.Z);
        Add((target?.Y ?? hero.Y) - hero.Y);
        Add(target == null ? -1 : (int)target.State);
        Add(target?.Facing ?? 0);
        Add(target?.Health ?? 0);
        Add(target?.FoodThief == true ? 1 : 0);
        Add(pickup == null ? -1 : (int)pickup.Kind);
        Add((pickup?.X ?? hero.X) - hero.X);
        Add((pickup?.Z ?? hero.Z) - hero.Z);
        Add(mount == null ? -1 : (int)mount.Kind);
        Add((mount?.X ?? hero.X) - hero.X);
        Add((mount?.Z ?? hero.Z) - hero.Z);
        Add(game.FindFloor(hero.X + 24, hero.Z) - hero.Z);
        Add(game.Ground(hero.X + 16, hero.Z) - hero.Y);
        Add(game.Ground(hero.X - 16, hero.Z) - hero.Y);
        Add(game.Ground(hero.X, hero.Z + 8) - hero.Y);
        Add(game.Ground(hero.X, hero.Z - 8) - hero.Y);
        Add(hero.StateTicks);
        Add(hero.Cooldown);
        Add(target?.Vx ?? 0);
        Add(target?.StateTicks ?? 0);
        Add(game.Boss ? 1 : 0);
    }
}
