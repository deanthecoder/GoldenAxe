// Code authored by Dean Edis (DeanTheCoder).
// Licensed under the MIT License.

namespace GoldenAxe.Training;

internal sealed record StageScore(int Seed, int Stage, string Outcome, int Ticks, int Kills, int Deaths,
    int Reserves, int Health, int Potions, int Scroll, int? AdderHealth);
