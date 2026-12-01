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

## Tyris imitation experiment

Run the saved decision tree with the .NET runner. It chooses a controller input on every tick using 39 observations of Tyris, nearby actors, pickups, mounts and terrain.

```sh
dotnet run --project GoldenAxe.Training -c Release -- evaluate GoldenAxe.Training/Baselines/tyris-imitation.json 10000 100 scores.csv
```

To fit the tree again, install NumPy and scikit-learn in a Python environment. The reference run used Python 3.12, NumPy 2.5.3 and scikit-learn 1.9.1.

```sh
dotnet run --project GoldenAxe.Training -c Release -- demonstrate samples.bin 0 32
python GoldenAxe.Training/train-tyris.py samples.bin model.json
```

The demonstrations pair the current observations with the coded controller's next button press. The recorder samples one tick in four and keeps every magic and dismount input. The 32 campaigns supplied 285,011 examples of 36 distinct combinations of buttons and directions. During evaluation the learned controller plays alone. This first experiment measures how far imitation gets before introducing reward-based training.

On the 100 benchmark seeds, 54 runs cleared Stage 1, 25 reached Stage 5, four reached Stage 7 and one reached Stage 9 (seed 10090). None finished the campaign. Stage 1 accounted for 28 game overs and 18 timeouts, with 12 of those timeouts at scroll position 5312. [Per-seed imitation scores](Baselines/tyris-imitation.csv)

## Learning to recover

On seed 10009 the first learner pushed diagonally into the left boundary while two Bad Brothers stood to her right. Replaying the same tick with the teacher observing showed it wanted to move right. To see both controllers' inputs during the closing ticks of a stall, run `diagnose` followed by a model path and seed.

During recovery training, the learner drives for five seconds and the teacher drives for three. The recorder labels both phases with the teacher's input. Each new tree trains on all the examples collected so far. Evaluation gives the learner every tick.

```sh
dotnet run --project GoldenAxe.Training -c Release -- recover GoldenAxe.Training/Baselines/tyris-imitation.json recovery1.bin 32 48
python GoldenAxe.Training/train-tyris.py samples.bin round1.json --recoveries recovery1.bin
dotnet run --project GoldenAxe.Training -c Release -- recover round1.json recovery2.bin 80 48
python GoldenAxe.Training/train-tyris.py samples.bin round2.json --recoveries recovery1.bin recovery2.bin
dotnet run --project GoldenAxe.Training -c Release -- evaluate round2.json 10000 100 scores.csv
```

Over development seeds 1000–1015, the initial model and successive recovery models cleared Stage 1 in 9, 13 and 15 of 16 attempts. The second recovery model trained on 1,158,575 examples. On benchmark seeds 10000–10099 it cleared Stage 1 in all 100 attempts, reached Stage 9 in 54 and won none. Death Adder was present at the end of 24 of those 54 Stage 9 runs. On fresh seeds 20000–20099 it cleared Stage 1 in 99 attempts, reached Stage 9 in 58 and won none. The coded controller won 91 of those fresh campaigns. [Saved recovery model](Baselines/tyris-recovery.json) · [Per-seed benchmark scores](Baselines/tyris-recovery.csv)

## Stage 9 reward training

Tyris uses the recovery tree through Stage 8. In the castle she can also choose from hand-written combat moves for jumping, steering the landing, reacting to lightning and casting magic. An evolutionary search tunes seven combat parameters by playing the stage. Each generation evaluates 24 candidates on the same eight seeds, keeps four, then varies their parameters for the next generation. The reward credits clears, health and reserves carried to the boss, enemy kills and damage to Death Adder.

Training uses six generations on seeds 30000–30047. Each isolated Stage 9 starts with full health, two reserves and one potion. The strongest candidates compete on selection seeds 31000–31031. Full campaign evaluation starts in Stage 1 with normal carry-over and uses the chosen parameters throughout Stage 9.

```sh
dotnet run --project GoldenAxe.Training -c Release -- train-castle GoldenAxe.Training/Baselines/tyris-recovery.json tactics.json
dotnet run --project GoldenAxe.Training -c Release -- evaluate-castle GoldenAxe.Training/Baselines/tyris-recovery.json tactics.json 10000 100 scores.csv
```

The chosen tactics cleared all 32 selection starts. On benchmark seeds 10000–10099, 54 campaigns reached Stage 9 and 40 won. The recovery tree alone won zero and the coded controller won 83. On fresh seeds 40000–40099, 60 campaigns reached Stage 9 and 40 won, against 84 wins for the coded controller. Using the same combat options at the midpoint of each search range (84, 28, 5, 6, 21, 3, 75 in model field order) timed out on all 60 castle entries on the fresh seeds. Seed 10000 is a repeatable end-to-end victory. [Selected tactics](Baselines/tyris-castle.json) · [Per-seed benchmark scores](Baselines/tyris-castle.csv)

## Full campaign with stage tactics

To watch Tyris live with sound, use the following command from the repository root. Press **P** to pause or resume.

```sh
dotnet run --project GoldenAxe.Training -c Release -- watch-route GoldenAxe.Training/Baselines/tyris-recovery.json GoldenAxe.Training/Baselines/route 10013
```

Run the saved Tyris policy from the repository root. Seed 10013 previously exhausted her lives on Stage 5 and is a short example to replay headlessly.

```sh
dotnet run --project GoldenAxe.Training -c Release -- evaluate-route GoldenAxe.Training/Baselines/tyris-recovery.json GoldenAxe.Training/Baselines/route 10013 1
```

Stage 5 replays showed Tyris walking into a pit, losing lives at the bridge gap, and reversing direction repeatedly while the camera was free to advance. On cleared stretches she now follows walkable ground. At the bridge she lines up, jumps onto the deck, then uses the same terrain and run-up calculation available to the coded controller. When neither enemy health, kills nor scroll changes for a prolonged period, she breaks off her current approach. The recovery tree supplies her inputs at camp and handles most of the forest.

Stages 3, 5, 7 and 9 have separate combat profiles. To reproduce them, run `train-stage STAGE recovery.json stageN.json` for each of those four stages, writing the files to the same directory. Each stage search varies starting health and rewards clears, retained health and reserve lives. The search uses the 32 seeds starting at 50000 + 100 × stage, then selects finalists on another 32 starting 50 seeds later.

Next run `train-finale recovery.json tactics-directory GoldenAxe.Training/Baselines/tyris-castle.json`. This searches for a pair of profiles, one for the castle approach and one that takes over when Death Adder appears. Each trial plays from the forest with normal inventory and life carry-over. Candidate pairs compete on four successive sets of 16 seeds starting at 60000. The finalists play 64 further campaigns starting at 61000. Winning campaigns rank first, with surviving health and reserves on wins and boss damage on losses as tie-breakers.

The finale search uses the recovery tree on unprofiled stages. The evaluated controller also interrupts a prolonged forest stall. On the original benchmark it cleared Stage 5 in all 100 campaigns and won 99, up from 40 wins for the castle-only policy. On final comparison seeds 80000–80499, both controllers reached Stage 9 on all 500 attempts. Tyris won 498 campaigns and averaged 0.59 deaths per attempt. The coded controller won 438 and averaged 1.54. Tyris cleared 62 seeds the coded controller missed and lost two that it cleared. [Benchmark stage scores](Baselines/tyris-route.csv) · [Paired outcomes for all 500 seeds](Baselines/tyris-route-comparison.csv)

## Standalone Tyris neural network

The network chooses the buttons for every gameplay tick, including camp, bridge and boss inputs. Its 254 observations include nearby actors, terrain in both directions and the hero's displacement over the last four ticks. Two fully connected ReLU layers of 96 and 64 units predict a joint button combination. Python trains the weights on CPU. The C# runner reads them directly from a binary file.

From the repository root, the following PowerShell commands reproduce the demonstration and correction rounds. They write large intermediate sample files to the temporary directory.

```powershell
$project = 'GoldenAxe.Training'
$models = "$project/Baselines"
$teacher = "$models/tyris-recovery.json"
$route = "$models/route"
$demo = "$env:TEMP/ga-tyris-neural-demo.bin"
$validation = "$env:TEMP/ga-tyris-neural-validation.bin"
$first = "$env:TEMP/ga-tyris-network1.nn"
$second = "$env:TEMP/ga-tyris-network2.nn"
$third = "$env:TEMP/ga-tyris-network3.nn"
$corrections = "$env:TEMP/ga-tyris-neural-correct.bin"
$more = "$env:TEMP/ga-tyris-neural-correct2.bin"
dotnet run --project $project -c Release -- teach-nn $teacher $route $demo 90000 48
dotnet run --project $project -c Release -- teach-nn $teacher $route $validation 91000 6
python "$project/train-neural.py" $first $demo --validation $validation
dotnet run --project $project -c Release -- teach-nn $teacher $route $corrections 90048 48 $first
python "$project/train-neural.py" $second $demo $corrections --validation $validation
dotnet run --project $project -c Release -- teach-nn $teacher $route $more 90096 48 $second
python "$project/train-neural.py" $third $demo $corrections $more --validation $validation
```

During correction runs the student plays for 300 ticks and the teacher takes the next 180. Only the teacher supplies training labels. During evaluation the network runs alone and its weights stay fixed. Use the Python environment described under the imitation experiment.

The three models reached Stages 3, 5 and 9 respectively on development seeds 92000–92015. The final model won two of those 16 campaigns and was selected for evaluation on fresh seeds. It trained on 1,192,312 labeled ticks. C# and Python agreed on every predicted button combination for the 47,635 validation examples. To replay a verified neural win with sound:

```sh
dotnet run --project GoldenAxe.Training -c Release -- watch-nn GoldenAxe.Training/Baselines/tyris-neural.nn 94021
```

On evaluation seeds 94000–94099, the frozen network cleared Stage 1 on 83 runs, reached Stage 5 on 36 and reached Stage 9 on 13. Six won the campaign. The route teacher won all 100 on these same seeds. Stage 3 accounted for 45 timeouts, including 29 at scroll position 4684. Seed 94021 won with one reserve life. [Per-seed neural scores](Baselines/tyris-neural.csv)

## Stage 3 recovery and neural reward training

On seed 94008 the original network kept jumping left near world x=4969, with full health and three potions. The route teacher steered in depth as well. To collect examples of this kind of mistake, the teacher plays the first two stages on separate training seeds. In Stage 3 the student takes 1,200 ticks (20 seconds), then the teacher gets 360 ticks to recover. Both phases record teacher labels. Collection stops at the Stage 3 outcome.

A full refit reduced forest clears from 12/16 to 1/16 on development seeds. The retained correction instead learns an adjustment to the original logits from 251,037 Stage 3 examples, including 108,979 new labels. It adds 48 ReLU units and uses the existing area and camp observations to silence them outside Stage 3. The export folds this into one 254 → 144 → 112 → 43 network. All 12 development runs reaching Stage 3 cleared it.

The commands below use the sample paths from the neural imitation experiment.

```powershell
$long = "$env:TEMP/ga-stage3-neural-long.bin"
$stage3 = "$models/tyris-neural-stage3.nn"
$reward = "$models/tyris-neural-reward.nn"
dotnet run --project $project -c Release -- recover-stage3 $teacher $route $long 100000 96 "$models/tyris-neural.nn"
python "$project/train-neural.py" $stage3 $demo $corrections $more $long --validation $validation --stage3-parent "$models/tyris-neural.nn"
dotnet run --project $project -c Release -- reward-nn $stage3 $reward
dotnet run --project $project -c Release -- evaluate-nn $reward 120000 100 scores.csv
```

Reward training starts with the corrected network. It perturbs weights and biases at the output layer and plays from the forest without teacher input. Each generation ranks candidates on the same campaigns, first by wins and then by reward for stage clears, battle progress and lives preserved. The two hidden layers stay fixed. Five generations of 24 candidates use twelve new seeds each, starting at 110000. Search trials can end a stalled stage after 20 seconds without a change in scroll, kills or enemy health. Finalist selection uses seeds 111000–111031 and the normal ten-minute stage limit, including the original unperturbed candidate. Independent evaluation uses that same normal limit.

All three checkpoints played the same 100 fresh seeds (120000–120099). These seeds were held out from both training and checkpoint selection. The [per-stage results](Baselines/tyris-neural-reward-comparison.csv) include health, lives and final scroll position.

| Tyris policy | Stage 3 clears / entries | Stage 3 timeouts | Reached Death Adder's stage | Campaign wins |
| --- | ---: | ---: | ---: | ---: |
| Original neural network | 42 / 79 | 34 | 18 | 8 |
| After Stage 3 recovery training | 75 / 79 | 2 | 25 | 10 |
| After campaign reward training | 82 / 84 | 0 | 35 | 24 |

Stage 5 ended 39 of the reward-trained network's runs, with 24 game overs and 15 timeouts. On seed 120070 Tyris completed all nine stages without losing a life. Replay that campaign from the repository root with this command.

```powershell
dotnet run --project GoldenAxe.Training -c Release -- watch-nn GoldenAxe.Training/Baselines/tyris-neural-reward.nn 120070
```

## Stage 5 bridge training

The reward-trained network lost 24 campaigns near the bridge after eight kills on seeds 120000–120099. On seed 120010 she kept walking toward the gap while the teacher lined up across the depth of the bridge. Seed 120007 showed another failure after crossing on a dragon. With the camera free to advance, Tyris kept walking up against the scenery until timeout.

The `recover-stage5` command collects teacher labels only in Stage 5. On even seeds the teacher plays the approach. On odd seeds the current student plays it, so its usual health, mounts and remaining lives carry into the examples. Inside the stage the student drives for 20 seconds and the teacher gets six seconds to recover. The exported correction uses the existing terrain and movement observations and stays inside one neural network.

Run these commands after the Stage 3 and reward-training steps above. The Python trainer filters the three earlier demonstration files to Stage 5 before fitting the correction on 378,561 examples, including 159,426 newly collected labels.

```powershell
$stage5a = "$env:TEMP/ga-stage5-first.nn"
$labels = "$env:TEMP/ga-stage5-first.bin"
dotnet run --project $project -c Release -- recover-stage5 $teacher $route $labels 130000 160 $reward
python "$project/train-neural.py" $stage5a $demo $corrections $more $labels --stage5-parent $reward --validation $validation
dotnet run --project $project -c Release -- reward-stage5 $stage5a "$models/tyris-neural-stage5.nn"
```

The stage-specific reward search varies only output weights from the 48 Stage 5 units. Eight generations play from the start of Stage 5 on seeds 132000–132095. Starting health varies from one-quarter to full. Finalists play from the forest on seeds 133000–133031 with normal carry-over and stage time limits. Stage 5 clears rank first, followed by progress and surviving health and lives. Development seeds 140000–140031 measure both Stage 5 clears and full campaign wins.

Of the 28 development runs that reached Stage 5, the parent cleared 18, the imitation correction cleared 22, and reward tuning raised that to 26. Full campaign wins rose from 10 to 11 to 13 on those same 32 seeds. A second round of teacher examples and a correction restricted to unlocked scrolling were also tried. Neither improved both metrics over the selected checkpoint.

| 100-seed cohort | Network | Stage 5 clears / entries | Stage 5 timeouts | Lives lost in Stage 5 | Campaign wins |
| --- | --- | ---: | ---: | ---: | ---: |
| Fresh, 150000–150099 | Previous | 31 / 69 | 12 | 66 | 18 |
| Fresh, 150000–150099 | Stage 5 trained | 59 / 69 | 3 | 23 | 37 |
| Earlier, 120000–120099 | Previous | 43 / 82 | 15 | 59 | 24 |
| Earlier, 120000–120099 | Stage 5 trained | 78 / 82 | 2 | 17 | 36 |

Every Stage 1–4 score row matched the parent on both cohorts. Seeds 120007 and 120010 now clear Stage 5 without a death and go on to win the campaign. [Fresh paired scores](Baselines/tyris-neural-stage5-comparison.csv)

```powershell
dotnet run --project GoldenAxe.Training -c Release -- watch-nn GoldenAxe.Training/Baselines/tyris-neural-stage5.nn 120010
```

## Recovering from repeated moves

On forest seed 150002 Tyris walked back and forth in an empty lane, ending the stage with 60 health and both reserves. On eagle seed 150007 she kept swinging left from the same spot while a Heninger survived. Timeouts on both stages could cost an otherwise healthy campaign.

The optional sampling settings travel inside the neural checkpoint. During normal play the highest-scoring button combination wins. If scrolling, kills and living enemy health all stop changing, Tyris can sample from the network's other button scores. The temperature rises gradually after the delay, and preferences stay stable for eight ticks so Tyris can follow through on a movement. Progress returns her to her first choice. Sampling uses the stage and simulation tick for repeatable replays and leaves the game's random stream alone.

For example, to try a four-second stall delay and a maximum temperature of two on the Stage 5 checkpoint:

```powershell
dotnet run --project $project -c Release -- explore-nn "$models/tyris-neural-stage5.nn" "$env:TEMP/tyris-explore.nn" 240 2
```

The forest, eagle and castle experiments also used independent 48-unit corrections to the Stage 5 parent. Each used the three original demonstration files and 128 new campaigns starting at seed 160000 + 300 × stage. The correction and reward commands accept each odd-numbered stage. To fold selected stage corrections into one neural checkpoint, run `combine-stages.py parent.nn output.nn` with one or more `--stageN child.nn` options. The exporter checks that each correction is silent outside its stage and that the shared parent weights match.

On selection seeds 191000–191047, the Stage 5 weights with sampling won 34 campaigns. Adding the forest and eagle corrections raised that to 42. Adding the castle correction as well yielded 40. The forest/eagle model matched all 47,635 independent greedy validation predictions. On a separate 100 seeds, sampling alone won 70 campaigns and the forest/eagle candidate won 66. Both eliminated timeouts. This prompted a second reward search with sampling enabled throughout training.

```powershell
$parent = "$models/tyris-neural-stage5.nn"
$prefix = "$env:TEMP/tyris-forest"
dotnet run --project $project -c Release -- recover-stage1 $teacher $route "$prefix.bin" 160300 128 $parent
python "$project/train-neural.py" "$prefix-fit.nn" $demo $corrections $more "$prefix.bin" --stage1-parent $parent --validation $validation
dotnet run --project $project -c Release -- explore-nn "$prefix-fit.nn" "$prefix-explore.nn" 240 2
dotnet run --project $project -c Release -- reward-stage1 "$prefix-explore.nn" "$models/tyris-neural-campaign.nn"
```

With sampling active during reward training, the forest correction reduced forest deaths from 57 to 32 on the 96 selection seeds (192000–192095). Full wins rose from 71 to 87. Adding the castle correction yielded 82, and adding the eagle correction yielded 79. The commands above reproduce the selected forest-only correction on top of the Stage 5 parent.

| Policy on seeds 210000–210199 | Reached Stage 9 | Campaign wins | Timeouts across all stages |
| --- | ---: | ---: | ---: |
| Previous Stage 5 network | 115 | 86 | 74 |
| Stage 5 weights with sampling | 195 | 149 | 0 |
| Sampling and forest reward training | 199 | 160 | 1 |
| Coded controller | 200 | 180 | 3 |
| Route teacher | 200 | 200 | 0 |

All 200 campaigns used normal inventory, lives and stage limits. The selected network cleared Stage 5 on all 200 runs. Stage 9 ended 39 runs, including 28 with Death Adder present at the end. Seed 210132 previously timed out in the forest with both reserves. The new network completed it without a death. [Per-stage scores for all five policies](Baselines/tyris-neural-campaign-comparison.csv)

```powershell
dotnet run --project GoldenAxe.Training -c Release -- watch-nn GoldenAxe.Training/Baselines/tyris-neural-campaign.nn 210132
```

## Castle combat and the last reserve life

On the 210000–210199 benchmark, the campaign network lost 24 of its 28 castle entries with no reserve lives. With one reserve it lost 14 of 95, and with both reserves it lost one of 76. On seed 210002 Tyris finished the approach on her last life and died during the boss fight with 30 health still on Death Adder.

The v2 observation keeps the original 254 inputs and adds 48 castle measurements. A nearby opponent, Death Adder, a lightning charge and a travelling bolt have separate positions. Other measurements include reserve lives, whether the hero can act, and floor height on either side of her lane. The additional inputs are zero in earlier stages.

The route teacher labelled castle play on 192 seeds starting at 220000. Training retained 546,497 decisions, sampling responsive states more heavily than frames where an action was already playing. A 128-unit and a 48-unit hidden layer learned castle button scores. The exporter folds the correction into the campaign's dense network. At replay time the C# runner chooses every input from that single checkpoint. The optional castle reward search draws starting health, reserves and potions together from recorded camp exits. Half the search trials draw specifically from last-life entries, and finalist ranking uses a separate part of the recorded inventory pool. Full-campaign scoring always starts in the forest.

Adding the learned castle scores to the original button scores worked better than replacing them. On development seeds 240000–240095, the parent won 78 campaigns. The combined scores after 24 imitation epochs won 86, and tuning the final weights on castle rewards raised this to 87. That checkpoint was selected before the following 200 full campaigns.

| Policy on seeds 250000–250199 | Campaign wins | Lives lost in the castle | Won after entering the castle on the last life |
| --- | ---: | ---: | ---: |
| Previous campaign network | 160 / 200 | 202 | 4 / 22 |
| Castle-trained network | 179 / 200 | 128 | 7 / 22 |
| Coded controller | 184 / 200 | 282 | 0 / 1 |
| Route teacher | 199 / 200 | 97 | 0 / 1 |

Both networks reached Stage 9 on 196 seeds. With one reserve, the castle-trained network won 105 of 107 entries, up from 90. With both reserves it won all 67. Across the paired campaigns it rescued 25 former losses and lost six former wins. Stages 1–8 had identical score rows on 199 seeds. Seed 250135 diverged in Stage 1 in the batch run. Replaying it individually gave identical scores through Stage 8 for both networks. [Full per-stage comparison](Baselines/tyris-neural-castle-comparison.csv)

To repeat the training from the repository root:

```powershell
$project = 'GoldenAxe.Training'
$models = "$project/Baselines"
$parent = "$models/tyris-neural-campaign.nn"
$prefix = "$env:TEMP/tyris-castle"
dotnet run --project $project -c Release -- recover-castle-nn "$models/tyris-recovery.json" "$models/route" "$prefix.bin" 220000 192 $parent
python "$project/train-castle-neural.py" $parent "$prefix-fit.nn" "$prefix.bin" --epochs 24
python "$project/blend-castle.py" $parent "$prefix-fit.nn" "$prefix-blended.nn" --strength 1
dotnet run --project $project -c Release -- evaluate-nn $parent 222000 160 "$prefix-entries.csv"
dotnet run --project $project -c Release -- reward-castle-nn "$prefix-blended.nn" "$prefix-reward.nn" "$prefix-entries.csv"
```

On seed 250003, both networks entered Stage 9 with full health, three potions and no reserves. The previous network died on the approach. The castle-trained network killed Death Adder and finished with 16 health and one potion. To watch the saved checkpoint:

```powershell
dotnet run --project GoldenAxe.Training -c Release -- watch-nn GoldenAxe.Training/Baselines/tyris-neural-castle.nn 250003
```

## Spending the last potion

Tyris's first four potion counts all cast the same four-damage spell. One bottle can finish Death Adder at four health. The castle-magic checkpoint adds a hand-designed preference to the network's magic button score when Tyris can act, holds a bottle and can hit a nearly defeated Death Adder. All other buttons retain their scores. Castle rollouts were used to compare the timing.

On seed 250003 the earlier network spent four potions against six enemies, collected another and finished with 16 health. With the finishing preference she spent that last bottle against Death Adder at four health and finished with 36. The two bottles on the results screen were both collected after he died.

In seven earlier castle losses Tyris died with two or three bottles. A more aggressive low-health version spent the stock in all seven replays and still lost every one. On 48 difficult castle starts, favouring magic as soon as the boss became targetable won 30, compared with 37 for both the original and finishing versions.

On fresh campaign seeds 270000–270199 the original won 183 games and the finishing version won 184. Seed 270181 accounts for the extra win. Tyris previously died with one bottle, but spent it to kill Death Adder and finished with 12 health. [Paired campaign results](Baselines/tyris-neural-castle-magic-comparison.csv)

```powershell
$models = 'GoldenAxe.Training/Baselines'
python GoldenAxe.Training/castle-magic.py "$models/tyris-neural-castle.nn" "$models/tyris-neural-castle-magic.nn"
dotnet run --project GoldenAxe.Training -c Release -- trace-magic-nn "$models/tyris-neural-castle-magic.nn" 270181
dotnet run --project GoldenAxe.Training -c Release -- watch-nn "$models/tyris-neural-castle-magic.nn" 270181
```

## Saving a large spell for the next wave

A cast spends the hero's entire potion stock. The coded controller treats five or more bottles as a large spell. In routine combat it waits for three hittable targets or a Knight, Bad Brother or Death Adder. An emergency can still trigger a cast.

The optional `--conserve` setting on `castle-magic.py` lowers the neural network's magic score when Tyris is safe, has at least five bottles and can hit at most two ordinary enemies. Two additional observations tell her whether a heavy is hittable and whether a nearby enemy is about to strike or enemies flank her. The other buttons still compete normally. On seed 280028, she carried five bottles past a lone Longmoan and used them seven seconds later on a group of four including both Bad Brothers.

On 144 paired campaigns (280000–280047 and 284000–284095), the finishing network made 33 large casts with zero to two ordinary targets and won 131 campaigns. With a 12-point conservation preference above half health, it made 17 such casts and won 128. The more conservative checkpoint is available separately:

```powershell
$models = 'GoldenAxe.Training/Baselines'
python GoldenAxe.Training/castle-magic.py "$models/tyris-neural-castle.nn" "$models/tyris-neural-conserve.nn" --conserve 12
dotnet run --project GoldenAxe.Training -c Release -- watch-nn "$models/tyris-neural-conserve.nn" 280028
```

## Reading the scores

- **Outcome** is `cleared`, `game_over` or `timeout`. Clearing Stage 9 wins the campaign. A timeout means the stage consumed 36,000 simulation ticks (ten in-game minutes).
- **Ticks** count 60 Hz gameplay updates through the stage outcome, including the forest dialogue and camp gameplay. End-of-stage presentation delays are excluded.
- **Kills** and **deaths** are counts for that stage. Deaths include the final life on game over.
- **Reserves**, **health** and **potions** are Tyris's values at the stage outcome. **Scroll** is the world scroll position in arcade units. **Adder health** is populated when Death Adder is in the actor list at the outcome.
