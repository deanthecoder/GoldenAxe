namespace GoldenAxe;

/// <summary>
/// Describes the start of one area: the hero and what they carried into it.
/// </summary>
internal sealed record AreaCheckpoint(int Area, int Hero, int Health, int Lives, int Potions)
{
    // Zero health is possible: the hero can clear an area while dying.
    public bool IsValid =>
        Area is >= 0 and < ArcadeData.AreaCount &&
        Hero >= 0 && Hero < HeroDefinition.All.Length &&
        Health is >= 0 and <= Game.MaxHeroHealth &&
        Lives is >= 0 and <= Game.StartingLives &&
        Potions >= 0 && Potions <= HeroDefinition.All[Hero].PotionCapacity;
}
