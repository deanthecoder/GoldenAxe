# Headless campaign evaluation

Run Tyris's coded controller over the full arcade campaign from the repository root with the .NET 8 SDK or later.

```sh
dotnet run --project GoldenAxe.Training -c Release
```

The default evaluation uses seeds 10000 through 10099. To replay the three timeouts individually, use first seed 10029, 10043 or 10055 and a count of 1. An optional third argument writes a CSV with one row per stage entered.

```sh
dotnet run --project GoldenAxe.Training -c Release -- 10029 1
dotnet run --project GoldenAxe.Training -c Release -- 10000 100 scores.csv
```

Each seed starts with a fresh game and controller. The simulation plays the forest opening, fights through five areas and visits all four camps. The desktop game's transition methods carry health, potions, reserves and the random stream forward. Presentation-only screens are skipped. The runner accepts a controller callback so other policies can play under the same rules.

## Tyris baseline

On game revision `18dd609`, all 100 attempts reached Death Adder. Tyris won 83 times, ran out of lives 14 times and timed out three times. Stage 9 accounted for 145 of the 157 deaths. Victories averaged 0.64 reserve lives remaining. Two complete evaluation runs produced identical CSVs. [Per-seed stage scores](Baselines/tyris-coded.csv)

Use these seeds for comparisons with the coded controller and a separate range for training. Compare full-campaign clears first, then deaths per attempt and timeouts. Reserve fresh seeds for a final check before replacing the controller.

## Reading the scores

- **Outcome** is `cleared`, `game_over` or `timeout`. Clearing Stage 9 wins the campaign. A timeout means the stage consumed 36,000 simulation ticks (ten in-game minutes).
- **Ticks** count 60 Hz gameplay updates through the stage outcome, including the forest dialogue and camp gameplay. End-of-stage presentation delays are excluded.
- **Kills** and **deaths** are counts for that stage. Deaths include the final life on game over.
- **Reserves**, **health** and **potions** are Tyris's values at the stage outcome. **Scroll** is the world scroll position in arcade units. **Adder health** is populated when Death Adder is in the actor list at the outcome.
