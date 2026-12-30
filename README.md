# Meadow

**A Palworld companion for Windows x64** · Version 10.2 · Unofficial test build

Before you spend another evening hatching eggs, check your Palbox. You might already have the parents you need. Meadow reads your Palworld save, works out who to breed and helps you find them. You can also put a base crew together, plan a farming run or see what’s missing for your next raid.

> **A huge thank you to [Tyler Camp](https://github.com/tylercamp) and the [PalCalc contributors](https://github.com/tylercamp/palcalc/graphs/contributors).** Meadow is an independent fork of [PalCalc](https://github.com/tylercamp/palcalc). Tyler and the team built the save reader, the breeding solver and the desktop app that made Meadow possible. They figured out how to turn thousands of Pals into a family tree you can actually follow, then shared that work with everyone. If you enjoy Meadow, give PalCalc a star.

**[Get Meadow for Windows](#get-meadow-for-windows)** · [Take a tour](#take-a-tour) · [Get help](#questions-that-come-up) · [See the math](#for-the-technically-minded)

[![Meadow ranks Jellroy tenth alone and first with a partner in this Watering setup. Select the image to see the complete rankings and settings.](docs/meadow/watering.webp)](docs/meadow/workers.webp)

*One spot left at the base. Do you add another worker or give Jellroy a partner? Here, Jelliette takes Jellroy from tenth to first. [See how the numbers work](#for-the-technically-minded).*

**How Meadow was made** · Under human direction, OpenAI’s ChatGPT and Codex wrote all of Meadow’s additions, including the code, tests, documentation and build workflow. No one wrote or edited the new code by hand. [Full credits](CREDITS.txt) · [Component licenses](LICENSE.txt)

## Get Meadow for Windows

You’ll need **64-bit Windows 10 (version 1809 or newer) or Windows 11**. Meadow runs from a folder. There’s no installer.

Already have `PalCalc-Meadow-10.2.zip`? [Start with the ZIP](#open-the-zip).

### Find the download

1. Sign in to GitHub and open **[Meadow Windows builds](https://github.com/Voridy/PalCalc-Meadow/actions/workflows/meadow.yml)**.
2. Pick a successful run on **main** with a green check. Look for **Meadow 10.2** in its summary.
3. Scroll to **Artifacts** near the bottom. Click the file that starts with **Meadow-10.2-**. The letters and numbers at the end are normal.

**Can’t find the file?** Check that you’re signed in. Downloads expire after 14 days. If there’s no recent successful 10.2 build, you’ll need to wait for a fresh one. The green **Code** menu gives you the files developers use to build Meadow.

### Open the ZIP

This test build is unsigned. If Windows warns you, pause and [check the download](#check-your-download) before deciding whether to run it.

1. Open **Downloads**. Right-click the ZIP you downloaded, choose **Extract All…**, then **Extract**. Open the new folder. If you see **Meadow-10.2-Guide.html**, double-click it to keep this guide open offline while you set up.
2. **See another ZIP called `PalCalc-Meadow-10.2.zip`?** Extract that one the same way. You can leave `Meadow-10.2-Source.zip` and `Source.zip` alone.
3. Open the **PalCalc-Meadow-10.2** folder. Look for **Meadow.exe** beside **App**, **Notices** and **Reports**. If Windows hides file extensions, look for **Meadow** with **Application** in the Type column.
4. Keep that whole folder together somewhere you can save files, like **Documents**. Double-click **Meadow.exe** to get to **Choose a world**.

### Pick a world or just look around

| What you want to do | Where to click |
| --- | --- |
| Try Meadow first | Choose **Explore offline**. Try the encyclopedia, the world map or the worker rankings. |
| Use a world on this PC | Under **Sources**, select your save location. Pick the world, check the players on the right, then choose **Open Meadow**. |
| Use a server or a friend’s world | Get a copy of the world folder from the host. Keep **Players** and the storage folders beside **Level.sav**. Choose **Local Files → Add Level.sav**, pick the file, then **Open Meadow**. |

Once your world opens, open the **players** dropdown at the top right. If you share a world, this is how you keep somebody else’s perfect Jetragon out of your breeding plan.

## Take a tour

The short loops below walk through screenshots of Meadow 10.2. Pick the link under any animation to open a still image at full size.

### Who should work at my base?

Open **Base Management → Workers**, choose **Watering** and pick the food you actually put in the feed box. Switch between **All species** and **My Pals as they are**. One shows you what to aim for. The other tells you who can get to work tonight.

In the [example above](docs/meadow/workers.webp), four-star Jellroy gets a **120% Watering bonus** when Jelliette is at the same base. Turn **Base Pal Bonuses** off to see how Jellroy fares alone, or choose **Build a crew** to compare a whole team.

![A closer look at one Workers screen, moving from Jellroy’s score to the Watering rankings and recommended passives.](docs/meadow/workers-tour.gif)

[See the whole Workers screen](docs/meadow/workers.webp) · Choose **Plan upgrades** to improve a Pal you own, or **Set breeding target** to take the build straight to Breeding.

### Can I breed it with the Pals I already have?

Open **Breeding**, pick your target and choose **Find path**. For your first search, leave the passives blank. Once you’ve seen a route, add the skills you care about. **Target options** lets you set inherited attacks, gender and minimum IVs.

While Meadow searches, open **Animation** beside **Auto**. Try **Breeding Tree**, **Orbital** or **Egg Incubation**. You can switch between all six styles mid-search. Feel free to visit another tab. The little progress bar lets you pause the search or jump right back.

If the percentage starts over, Meadow may have moved on to another generation. [Here’s what the counters mean.](Notices/Changes-9.8.txt)

**No path?** Check which passive or attack is missing. Meadow can point you to a carrier, an implant or a Skill Fruit when one applies. Try **Search without these skills** to see what’s possible now. **Restore original** brings your requirements back.

**Looking for Golden Chikipi?** Select it in Breeding to see the **Large Radiant Mutated Egg** guide. It checks same-species pairs, shows which parent you’re missing and lets you compare regular Cake with the optional boosts. **Victor’s quest guide** opens the earlier missions and map stops. Even the right egg can hatch something else.

### Two shortcuts in Tools

With a world open, click **Tools** between **Appearance** and **Help**.

![The top-left toolbar with Language, Appearance, Tools and Help.](docs/meadow/tools.webp)

| If you’re wondering… | Choose |
| --- | --- |
| “What can I breed from what I already own?” | **Find All Breedable** groups species by generation. It ignores passives, IVs and attacks. |
| “I already know the offspring. Who are its parents?” | **Pairs by Offspring** lets you look up the pairings for that species and check which parents you have. |

### Seven bounties, one lap around Feybreak

Open **Exploration → Routes → Browse farming runs** and search for **Feybreak**. Pick **Bounty hunting · Feybreak · all seven** for a run worth up to **29 tokens**. Just need enough for one reward? Enter the price and how many tokens you already have.

Leave **Start** on **Auto** for the best available statue, or pick a statue you’ve unlocked, a base, a pin or coordinates. Choose **Build route**, then **View on map**.

[![The Feybreak bounty list scrolls from the shipwreck to Pinch while the numbered route stays in view.](docs/meadow/feybreak-tour.gif)](docs/meadow/feybreak.webp)

[Open the full Feybreak map](docs/meadow/feybreak.webp)

Start at the orange **S**. In this run, **1** is Cache beside the shipwreck. Defeat Cache, pick up four tokens and click **Done**. Hover over the next number for directions. The extra marker on this seven-bounty run helps you find the mine entrance for Gnaw.

The map follows the stops you check off. It doesn’t track your character in real time. [Read the route guide](Notices/Changes-10.1.txt) or [see how the runs were reviewed](Notices/Route-review-10.1.csv).

### What am I still missing for Bellanoir Libero?

Open **Planning → Goals**. In this plan, eight of ten objectives are done. Jetragon and Frostallion are ready. **Collect** shows what’s left to gather and **Make** shows what still needs crafting.

[![Jetragon and Frostallion are ready. Select the image to see all the planning controls.](docs/meadow/goals.webp)](docs/meadow/planning.webp)

Use **Find Pal** when you’ve forgotten where you left someone. **Save as workspace** keeps the plan handy for your next session.

### Where do I get Beautiful Flowers?

Open **Library → Encyclopedia**, type **Beautiful Flower** and compare drops, shops and farming runs. If you have a save open, look up **Cake** next. You can see how far your current supplies will go before you head out for more.

The field guide works offline. Select **Compare** to read two entries side by side. The gear beside the article tabs lets you change the text size or pick a colorblind preset. [More about the offline wiki](Notices/Changes-10.0.txt)

### Make it yours

The orange theme in these screenshots is **Ember**. Hover over the palette in the top right to try another color. Click the palette or open **Appearance** to adjust the background, accent and transition speed.

[![A scroll through Appearance, from Ember and the accent picker down to the OLED option, smooth 250 millisecond transition and Apply button.](docs/meadow/appearance-tour.gif)](docs/meadow/appearance.webp)

[See all the Appearance settings](docs/meadow/appearance.webp)

**Customize palette** lets you hide or reorder colors and pin the bar open. Hidden themes stay in Appearance. Choose **Done**, then **Apply**. If you keep brushing the palette by accident, turn off **Show quick palette**. You can always get back to it through **Appearance**.

### Lost a tab? Press F1

**Ctrl + K** finds tools, materials and Pals. **Alt + Left** takes you back. Press **F1** for a walkthrough of the screen you’re on, or search **Help** for a task.

![Meadow Help on Find your way around. A numbered arrow points to Home, with steps for switching tools, searching and going back.](docs/meadow/help.webp)

Right-click a tab to pin it. Prefer the old layout? Choose **Settings → Layout and shortcuts → Classic tab bar**. The original PalCalc information is under **Help → Support and legacy help**.

## Questions that come up

<details>
<summary><strong>I hatched a Pal. Why can’t Meadow see it?</strong></summary>

Wait for the world to save, then use **Refresh Level.sav** or press **F5**. Open **Auto** to enable regular checks. A refresh can wait for a search to finish or a menu to close. Run your plan again to include the new Pal.

If you imported a server copy, replace it with a fresh copy first. Auto refresh watches the files on your PC.

</details>

<details>
<summary><strong>My world opens, but I’m missing Pals or supplies.</strong></summary>

Check the player selection, clear filters in **Pal Finder**, then check that the whole world folder came across. A lone `Level.sav` can leave gaps. A Pal away on an expedition may appear in your list but be unavailable for a job.

</details>

<details>
<summary><strong>Can I upgrade without losing my settings?</strong></summary>

Keep your previous folder as a backup. Extract the new version into a fresh folder and close both copies. Copy the old `App\data` folder into the new `App` folder. If you have `App\meadow.defaults` or `App\meadow.order`, copy those too. Leave old program files and caches behind.

</details>

<details>
<summary><strong>What if Meadow won’t open?</strong></summary>

Check that you extracted the whole folder. If the outer launcher reports that .NET Framework 4.8 is missing, try `App\Meadow.exe` directly. The desktop runtime comes with the app. Some saves also need the Microsoft Visual C++ x64 runtime.

For a bug report, include the Meadow version, what you clicked and what you expected. Check screenshots and logs for player names, file paths and world details before sharing. Keep your save files private.

</details>

<details>
<summary><strong>Does planning a change edit my Pals?</strong></summary>

Meadow reads your save to make suggestions. Setting a target, reserving a Pal in Goals or changing the food in Workers changes your plan. You still do the breeding, feeding and base assignments in Palworld. You can try the bundled maps and encyclopedia offline. Online updates and external links need a connection.

</details>

---

## For the technically minded

That Jellroy example is a good place to start. You can reproduce it with a calculator and the **Watering** row for Jellroy in `Reports/Worker-rankings.csv`, included in the Windows download.

<details>
<summary><strong>Workers · Reproduce Jellroy’s jump from tenth to first</strong></summary>

Use **All species**, **Min/Max**, **Base Pal Bonuses** and **Mozzarina Hamburger**. This example uses a four-star worker projected to Watering 10, max work souls, no extra structure multiplier and an awake fraction of one.

| Calculation | What Meadow gets |
| --- | --- |
| Food capacity is 220. At half full, only 110 of the burger’s 162 nutrition fits. Hunger drain is 3% of capacity per working minute. | `110 ÷ (220 × 0.03)` gives **16.67 minutes** between meals. |
| The burger’s speed bonus lasts 10 minutes. | `10 ÷ 16.67` gives **60% coverage**. Averaged over that cycle, +50% speed contributes a **1.30×** multiplier. |
| A working hour needs 3.6 food trips at 12 seconds each. | **43.2 seconds** away from the station. |
| Demon’s Hand increases SAN loss by 15%. The burger reduces it by 25% while active and restores 20 SAN per meal. | `80 × 1.15 × (1 − 0.25 × 0.60) − 3.6 × 20` leaves **6.2 SAN**. At 20 seconds per 40 SAN, that adds **3.1 seconds** of recovery. |
| Convert one working hour plus breaks into a fraction of real time. | `3,600 ÷ (3,600 + 43.2 + 3.1)` gives **98.73% active**, or **59.24 minutes** and **3.55 meals** per clock hour. |

The four passives in this build add 90%, 75%, 50% and 30% work speed. Add those to the base rate, then apply food, stars and souls.

- **Speed factor** = `3.45 × 1.30 × 1.40 × 1.60 = 10.0464`
- **Solo index** = `1,000 × 10.0464 × (3,600 ÷ 3,646.3) ≈ 9,918.83`
- **With Jelliette** = `9,918.83 × 2.20 ≈ 21,821.43`

Jellroy’s own star rank sets the bonus. The other Pal activates it. These are relative output scores for one worker. If that extra slot costs you another productive worker, compare the crews before you commit.

Each job uses its own suitability table. Transport uses load size and round-trip time. Planting and Gathering can include time spent waiting for crops to grow. Turning off Min/Max moves natural suitability ahead of estimated output in the ranking.

[Worker formulas](PalCalc.UI/Meadow/WorkEngine.cs) · [Partner and crew logic](PalCalc.UI/Meadow/Workforce.cs) · [Food assumptions and Kindling comparison](Notices/Changes-9.5.txt)

</details>

<details>
<summary><strong>Breeding · Why the shortest family tree can take longer</strong></summary>

PalCalc starts with the selected Pals and permitted wild catches. It combines compatible parents, tracks useful passives, attacks, gender and IVs, then uses promising offspring as parents in later generations. It prunes competing paths to keep the search manageable. Search limits and exclusions affect which paths survive.

Suppose one step has an 8% chance per egg. At fixed independent odds, the mean is `1 ÷ 0.08 = 12.5` eggs. Even after 13 eggs, the chance of **no success** is `0.92¹³ ≈ 34%`. A longer route with easier inheritance rolls can finish sooner.

Meadow’s no-path report checks each requirement separately. Finding four individual donors still leaves the solver with the job of combining their skills. An implant or a fruit may help you finish the build after hatching.

Golden Chikipi uses a separate estimate. With regular Cake and no Victor, the guide calculates `1% × 60% × (5 ÷ 265) ≈ 0.0113%` per egg, assuming all mutations qualify. This community model is provisional. Each optional boost adds two percentage points to the **mutation** roll.

[Solver walkthrough](PalCalc.Solver/README.md) · [Inheritance estimates](PalCalc.Solver/README-BREED-ESTIMATE.md) · [Limits](LIMITATIONS.md) · [Golden Chikipi sources](Notices/Changes-10.2.txt)

</details>

<details>
<summary><strong>Combat · What changes when you switch ranking modes?</strong></summary>

The planner evaluates three-move combinations against the selected encounter. It adjusts hits for the build and target, accounts for cooldowns, then gives the hardest hits first use of the available casting time. Three attacks share one Pal’s time.

| Mode | Score |
| --- | --- |
| Damage × √durability | Sustained damage × square root of durability |
| Sustained damage | Estimated damage rate |
| Survival first | Durability × sustained damage raised to 0.2 |
| Opening burst | Sum of the three opening hits after damage modifiers |

The durability estimate uses health, defense and resistance to the encounter’s incoming elements. For a timer check, enter how much HP your team actually removed during a timed sample. Movement, misses and boss phases can change the result considerably.

[Move search and scoring](PalCalc.UI/Meadow/BattleSearch.cs) · [Combat timeline](PalCalc.UI/Meadow/BattleTiming.cs) · [Stat inputs](PalCalc.UI/Meadow/BattleStats.cs)

</details>

<details>
<summary><strong>Routes · How Meadow chooses a starting statue</strong></summary>

Meadow filters the candidate starts and stops, then compares routes by how much of your goal they cover. Among equally useful options it favors your selected time or distance metric. For time-based routes, it can compare a direct leg with the trip to a statue, a loading screen and the trip from the arrival statue.

For **up to nine candidate stops**, the planner uses dynamic programming. It tracks the best way to reach each combination of visited stops and last location. It can also price the return leg. Larger searches use a bounded heuristic and can improve the order by reversing portions of a route. They can miss a better order.

The planner counts **seven bounties** on the Feybreak run. Six pay four tokens and Ram pays five. A cave entrance or fast-travel stop adds directions without adding a bounty. Terrain and the time you spend fighting can change an actual lap.

[Route search](PalCalc.UI/Meadow/RunSearch.cs) · [Run catalog](PalCalc.UI/Meadow/RouteGuide.json) · [How to time a lap](Notices/Changes-10.1.txt)

</details>

<details>
<summary><strong>Saves and performance · What gets read, refreshed and cached?</strong></summary>

The PalCalc save reader decodes the world and player data. Meadow uses the selected roster for searches and matches storage records to estimate supplies. If some bags can’t be matched, treat the inventory as incomplete. The offline encyclopedia can use its bundled field guide without your save.

Automatic refresh can reuse unchanged parts. A manual F5 requests a full read. The planner can reuse completed searches in memory or on disk when the relevant inputs match. Its cache key includes the target, roster, search settings and compute mode. An interrupted search doesn’t become a successful cached answer.

Each solver worker uses a CPU thread. **Classic** uses the CPU. In **Auto**, GPU pair filtering must agree with the CPU and pass a speed check. The GPU only assists with filtering. While the solver runs, Meadow keeps one pending progress update and uses animated layers for the loader. A pass reaching 100% can mean another generation is about to begin.

[Save reader](PalCalc.SaveReader/README.md) · [Storage matching](PalCalc.UI/Meadow/StockReader.cs) · [Refresh](PalCalc.UI/Meadow/Refresh.cs) · [Search cache](PalCalc.Solver/MeadowSearchSession.cs) · [Performance settings](PalCalc.UI/Meadow/Performance.cs)

</details>

<details>
<summary><strong>Build and verification · Reproduce the Windows package</strong></summary>

Start in the folder containing `PalCalc.sln`. The Windows workflow uses .NET SDK **10.0.405** and Python **3.12**. The first build needs NuGet access.

~~~powershell
python .\Meadow.Portable\package.py --windows-checks
~~~

The script copies the files named in the source manifest into an isolated directory. It runs tests, builds the app and launcher, audits the packaged data and checks the extracted ZIP. On Windows the flag also runs the WPF tests and launch checks. For another build, use a fresh output folder.

The local 10.2 checks passed **30 model tests and 459 solver tests**. The audits covered 763 worker rows, 125 passive entries, 130 guided runs and 39 combat encounter profiles. The original cross-build compiled the Windows test project. It couldn’t run the Windows interface tests. Check the report for the build you actually downloaded. Automated tests can miss differences between a model and live gameplay.

[Build instructions](Meadow.Portable/README.md) · [Windows workflow](.github/workflows/meadow.yml) · [Audit code](Meadow.Audit) · [Source manifest](Meadow.Portable/SourceFiles.txt)

</details>

<details>
<summary><strong>Architecture and attribution · Where PalCalc ends and Meadow begins</strong></summary>

| Part | Where to look |
| --- | --- |
| Tyler Camp and the PalCalc contributors | [Original project](https://github.com/tylercamp/palcalc) · [Upstream revision](https://github.com/tylercamp/palcalc/tree/04cd12622d9150ab80f1556cafcfdef898ddec17) · [Original README](PALCALC.md) |
| Shared foundation, including later changes in this fork | [Data model](PalCalc.Model) · [Save reader](PalCalc.SaveReader) · [Breeding engine](PalCalc.Solver) · [Windows UI](PalCalc.UI) |
| Meadow additions | [Workspace and planners](PalCalc.UI/Meadow) · [Search sessions](PalCalc.Solver/MeadowSearchSession.cs) · [Launcher](Meadow.Launcher) · [Packaging](Meadow.Portable) |

Palworld and its game artwork belong to Pocketpair. The catalog includes data from [PalSphere](https://palsphere.app), map material from [Pal Atlas](https://github.com/Nifrendil/pal-atlas) and additional community sources. The original PalCalc MIT notice and the separate component terms are included with Meadow.

[People and projects](CREDITS.txt) · [Source references](REFERENCES.txt) · [Licenses](LICENSE.txt) · [Notices](Notices)

</details>

### Check your download

For a GitHub Actions build, open PowerShell in the folder containing the **inner ZIP** and its **.sha256** file. This command reads both files and compares their checksums.

~~~powershell
(Get-FileHash -Algorithm SHA256 .\PalCalc-Meadow-10.2.zip).Hash -eq ((Get-Content .\PalCalc-Meadow-10.2.zip.sha256 -Raw) -split '\s+')[0]
~~~

Expect `True`. Compare the checksum in the file with the one in the successful run’s summary as well. If they differ, stop and get a fresh copy from the intended run. The comparison checks which bytes you received. It can’t guarantee the program is free of defects.

Inside the extracted folder, **Test-results.txt** identifies the source commit and run for Actions builds. **Source.zip** contains the inputs, **SHA256SUMS.txt** lists the packaged files and **Reports** contains the detailed results.

[Back to the top](#meadow) · [What changed in 10.2](Notices/Changes-10.2.txt) · [PalCalc](https://github.com/tylercamp/palcalc)
