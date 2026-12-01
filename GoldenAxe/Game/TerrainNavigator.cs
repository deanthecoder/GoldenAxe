// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

using System;
using System.Collections.Generic;

namespace GoldenAxe;

/// <summary>
/// Finds a short walking route around rock walls and holes in the arcade height map.
/// </summary>
/// <remarks>
/// Works on eight-pixel cells and permits small ledges that an unmounted fighter can jump.
/// </remarks>
internal static class TerrainNavigator
{
    private static readonly (int X, int Z)[] m_directions = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    public static GameInput? BridgeCrossing(Game game, Fighter hero, double targetX)
    {
        var direction = Math.Sign(targetX - hero.X);
        if (direction == 0)
            return null;
        // The break widens toward the front of the bridge. Probe this lane's actual banks.
        var edge = 1;
        while (edge <= 40 && game.Ground(hero.X + edge * direction, hero.Z) < 5248)
            edge++;
        if (edge > 40 || Math.Abs(targetX - hero.X) < edge)
            return null;
        var landing = hero.X + Game.HeroBargeDistance * direction;
        if (Math.Abs(game.Ground(landing, hero.Z) - hero.Y) > 12)
            return null;
        var speed = hero.Vx * direction;
        if (speed >= 3 && edge <= 24)
            return new GameInput(X: direction, Attack: true, Run: true);
        // From rest the six acceleration ticks consume 10.5 pixels before fire can start a barge.
        var ticks = Math.Max(0, Math.Ceiling((3 - Math.Max(0, speed)) * 2));
        var runup = ticks * Math.Max(0, speed) + ticks * (ticks + 1) / 4;
        return edge <= runup + 1 ? new GameInput(X: -direction) : new GameInput(X: direction, Run: true);
    }

    public static GameInput Towards(Game game, Fighter actor, double targetX, double targetZ, bool allowExit = false)
    {
        const int cellSize = 8;
        var canJump = !actor.IsMount && actor.Moves.Jump != 0;
        var start = (X: (int)Math.Floor(actor.X / cellSize), Z: (int)Math.Floor(actor.Z / cellSize));
        var left = game.Progress + (allowExit ? -64 : 12);
        var right = game.Progress + (allowExit ? 448 : 360);
        // Reinforcements can start behind the camera, outside the normal search window.
        if (actor.IsEnemy || actor.Rider?.IsEnemy == true)
        {
            left = Math.Min(left, start.X * cellSize);
            right = Math.Max(right, (start.X + 1) * cellSize);
        }
        var queue = new PriorityQueue<(int X, int Z), double>();
        var cost = new Dictionary<(int X, int Z), double> { [start] = 0 };
        var previous = new Dictionary<(int X, int Z), (int X, int Z)>();
        double Distance((int X, int Z) cell) => Math.Abs(cell.X * cellSize + 4 - targetX) + Math.Abs(cell.Z * cellSize + 4 - targetZ) * 2;
        var best = start;
        var bestDistance = Distance(start);
        queue.Enqueue(start, bestDistance);
        while (queue.TryDequeue(out var cell, out _) && cost.Count < 2500)
        {
            var distance = Distance(cell);
            if (distance < bestDistance)
            {
                best = cell;
                bestDistance = distance;
            }
            if (distance < 10)
                break;
            var height = game.Ground(cell.X * cellSize + 4, cell.Z * cellSize + 4);
            foreach (var direction in m_directions)
            {
                var next = (X: cell.X + direction.X, Z: cell.Z + direction.Z);
                var x = next.X * cellSize + 4;
                var z = next.Z * cellSize + 4;
                if (x < left || x > right || z < 3976 || z > 4472)
                    continue;
                var floor = game.Ground(x, z);
                if (floor <= 3840 || floor >= 5248 || height - floor > (canJump ? 56 : 12) || allowExit && floor - height > 12)
                    continue;
                // Check the same forward clearance used by the movement collision code.
                var edge = game.Ground(x + direction.X * 8, z);
                if (edge <= 3840 || edge >= 5248 || height - edge > (canJump ? 56 : 12) || allowExit && edge - height > 12)
                    continue;
                var nextCost = cost[cell] + 8 + (height - floor > 12 ? 24 : 0);
                if (cost.TryGetValue(next, out var oldCost) && oldCost <= nextCost)
                    continue;
                cost[next] = nextCost;
                previous[next] = cell;
                queue.Enqueue(next, nextCost + Distance(next));
            }
        }
        if (best == start)
            return default;
        while (previous[best] != start)
            best = previous[best];
        var dx = best.X * cellSize + 4 - actor.X;
        var dz = best.Z * cellSize + 4 - actor.Z;
        var inputX = Math.Abs(dx) > 2 ? Math.Sign(dx) : 0;
        var inputZ = Math.Abs(dz) > 2 ? Math.Sign(dz) : 0;
        var ahead = game.Ground(actor.X + inputX * 12, actor.Z + inputZ * 4);
        return new GameInput(inputX, inputZ, Jump: canJump && ahead < actor.Y - 12 && ahead > 3840);
    }
}
