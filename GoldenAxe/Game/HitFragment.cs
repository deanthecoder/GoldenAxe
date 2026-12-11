using System;
using System.Collections.Generic;

namespace GoldenAxe;

internal readonly record struct HitFragment(double X, double Z, double Y, double GroundY, double Vx,
    double Vy, double Vz, byte Ink, int BloodShade, int Size, int Tick, int FlightTicks)
{
    private const double Gravity = 0.16;
    private const int GroundFadeTicks = 120;

    internal int Lifetime => FlightTicks + GroundFadeTicks;

    internal static void Scatter(List<HitFragment> output, ArcadeData data, Fighter target,
        double? hitX, double? hitY, int direction, Game game, int tick, bool heavy)
    {
        var pose = target.Animation.Current;
        var frame = data.Frames[pose.Frame];
        if (frame.Width == 0 || frame.Height == 0) return;
        var flip = ((pose.Flags & 1) != 0) ^ (target.Facing < 0);
        var left = target.X + pose.Dx * target.Facing + (flip ? -frame.Ox - frame.Width : frame.Ox);
        var top = target.Y + pose.Dy + frame.Oy;
        int cx = Math.Clamp((int)(hitX - left ?? frame.Width / 2), 0, frame.Width - 1);
        int cy = Math.Clamp((int)(hitY - top ?? frame.Height / 3), 0, frame.Height - 1);
        // Keep cosmetic randomness independent of campaign decisions.
        var random = new Random(unchecked(tick * 397 ^ target.Id));
        bool smallBurst = target.Kind is ActorKind.Hero or ActorKind.Villager;
        int count = smallBurst ? (heavy ? 8 : 5) : (heavy ? 23 : 14);
        for (int i = 0; i < count; i++)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                int x = Math.Clamp(cx + random.Next(-9, 10), 0, frame.Width - 1);
                int y = Math.Clamp(cy + random.Next(-8, 9), 0, frame.Height - 1);
                int atlasX = frame.X + (flip ? frame.Width - x - 1 : x);
                byte pen = data.SpritePens[(frame.Y + y) * data.SpriteStride + atlasX];
                bool sampled = pen is > 0 and < 15 && data.SpriteColors[target.Palette][pen] != 0;
                if (!sampled && (!smallBurst || attempt < 19)) continue;
                int blood = target.Kind != ActorKind.Skeleton && (!sampled || i % (smallBurst ? 5 : 3) == 0) ? random.Next(1, 4) : -1;
                double startX = left + x, startY = top + y;
                double vx = direction * (0.5 + random.NextDouble() * 2.3);
                double vy = -1.0 - random.NextDouble() * 2.4;
                double vz = (random.NextDouble() - 0.5) * 0.8;
                int flight = 0;
                double ground;
                do
                {
                    flight++;
                    ground = game.Ground(startX + vx * flight, target.Z + vz * flight);
                } while (vy + 2 * Gravity * flight < 0 || startY + (vy + Gravity * flight) * flight < ground);

                output.Add(new HitFragment(startX, target.Z, startY, ground, vx, vy, vz,
                    sampled ? data.SpritePalette[target.Palette][pen] : (byte)0, blood, random.Next(1, 4), tick, flight));
                break;
            }
        }
    }

    internal void Draw(PixelScreenData screen, Game game, byte[] blood, byte opacity, bool grounded)
    {
        int age = game.TickCount + game.EndStateTicks - Tick;
        if (age < 0 || age >= Lifetime || grounded != (age >= FlightTicks)) return;
        int t = Math.Min(age, FlightTicks);
        var point = game.ProjectView(X + Vx * t, Z + Vz * t, grounded ? GroundY : Y + (Vy + Gravity * t) * t);
        int x = (int)Math.Round(point.X), y = (int)Math.Round(point.Y);
        byte ink = BloodShade >= 0 ? blood[BloodShade] : Ink;
        screen.BeginTranslucentSprite((byte)(opacity * Math.Min(1, (Lifetime - age) / (double)GroundFadeTicks)));
        screen.SetPixel(x, y, ink);
        if (Size >= 2) screen.SetPixel(x + 1, y, ink);
        if (Size == 3 && !grounded) screen.SetPixel(x, y - 1, ink);
        screen.EndTranslucentSprite();
    }
}
