namespace GoldenAxe.Training;

internal static class StageTravel
{
    public static GameInput? Bridge(Game game)
    {
        var actor = game.Hero.Mount ?? game.Hero;
        if (actor.X is < 4380 or > 4912)
            return null;
        // The bridge deck narrows at its southern edge. Line up with the back half
        // before approaching the break, including after a respawn in a different lane.
        const int lane = 4180;
        var z = Math.Abs(actor.Z - lane) > 2 ? Math.Sign(lane - actor.Z) : 0;
        if (z != 0 && Math.Abs(game.Ground(actor.X, actor.Z + z * 4) - actor.Y) <= 12)
            return new GameInput(Z: z);
        if (actor.IsFree && actor.X >= 4736 &&
            TerrainNavigator.BridgeCrossing(game, actor, actor.X + 90) is { } crossing)
            return crossing;
        var ahead = game.Ground(actor.X + 18, actor.Z);
        if (actor.IsFree && ahead > 3840 && ahead < actor.Y - 12)
            return new GameInput(X: 1, Jump: true, Run: true);
        return new GameInput(X: 1);
    }

    public static GameInput Advance(Game game)
    {
        var actor = game.Hero.Mount ?? game.Hero;
        var z = game.FindFloor(actor.X + 24, actor.Z, keepVisible: true);
        var lane = Math.Abs(z - actor.Z) > 2 ? Math.Sign(z - actor.Z) : 0;
        var ground = game.Ground(actor.X + 16, actor.Z + lane * 4);
        if (actor.IsFree && (ground < actor.Y - 12 || ground >= 5248))
            return TerrainNavigator.Towards(game, actor, actor.X + 48, z);
        return new GameInput(1, lane);
    }
}
