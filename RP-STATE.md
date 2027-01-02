# ApexDrive 3.0 (role-play open world): saved state of 2 January 2027

Work was stopped in the middle at the owner's wish and is only saved here. Do not go on before he says so. Nothing is merged, no APK was made, no pull request was opened.
What is said below comes from commit messages and file lists of the parts. The lead has reviewed none of it. Last checked state: the base commit 7f7aee8 (type check clean) and its parent without the last small change (Life and Street tests green).

Base of all parts: 7f7aee8 on `claude/apexdrive-rp-game-oxq6f5`, which itself stands on 5441b80 of `claude/jolly-ritchie-somhbb` (pull request #8, open then, belongs to another session).
New in the base: `Tools/check/check.sh` (type check without Unity, seconds) and `Tools/check/tests.sh [names]`, `Core/Places.cs`, `Race/Hooks.cs`, more jobs in the enum of `Core/Life.cs`. `ci/steps.env` now stands on pictures=yes, apk=no, phone=no: set apk and phone to yes for the APK. A picture run of the unchanged game went well (run 53273941597).

## Parts: each on branch `claude/apexdrive-rp-game-oxq6f5-<part>`, the last commit of five of them is unfinished work
| Part | Done (by its commits) | Half done or missing | Untested |
|---|---|---|---|
| handling | open-world bench and own numbers for cars, collisions by weight, damage (`Core/Harm.cs`), condition bar | falling lamp posts (`PostShape.cs`, `Felled.cs`) and dents (`Dents.cs`) were being changed; no commit for camera distance, smoothness/allocations, sounds; no Editor/HarmTest.cs | Unity; the last commit |
| jobs | bus, truck, paramedic, better taxi/courier/service, driving theory, fuel, bank, cafe, starter and daily tasks, MY LIFE pages, cards, bot tests, picture commands | last change in `LifeJobs.cs`/`JobTests.cs`; `Life.Body` has to be joined with Harm | Unity; the last commit |
| online | one town traffic for all from the server, near/world talk with filter and mute, roles and stars, arrests, street races, lifts, tests for old games and servers | nothing was open when it was stopped; no final report | Unity; two real phones; bandwidth and load only as far as its tests go |
| police | `Wheelman.cs` (AI driver), `Ways.cs`; `Law.cs` and `Patrol.cs` written | Patrol was still being worked on. Missing: Race/Police.cs, World/PatrolView.cs, UI/PoliceHud.cs, LifePolice.cs, siren, LawTests, pictures: nothing of the police can be seen in the game yet | everything |
| vehicles | its run came to its end: taxi, patrol car, ambulance, bus, truck, liveries, `Race/Work.cs` (lends the car of a job), 16 more paints, more traffic, tests, picture commands | final report was not read by the lead | Unity |
| world | fronts and signs of the places, four fuel stations, dealer, depot, parked cars, bus stops, market, traffic lights with tests | day clock and soft change of the sky (`DayClock.cs`, `Race/World.cs`, `WorldLight.cs`, `Sky.shader`), `ParkedView.cs`, `SignalView.cs`; no Editor/WorldTest.cs | Unity; the last commit |

`...-try-online-world` holds a trial merge of world into online (before the last commit of world) with the conflict in `Streets.cs` solved. Only a help, not a base.
Left out on purpose: `Server/Tests/TmpTests.cs` of handling (scratch).

## Next steps
1. Finish police, handling, world and the last changes of jobs in their own branches; check.sh and tests.sh in each.
2. Merge into the main branch of this work in this order: world, online, vehicles, jobs, handling, police. After each: check.sh, tests.sh, then a picture run now and then.
3. Join: `Life.Body` with Harm, `openOnline.Duty` with Law, `Signals` with Law, `Livery` with PatrolView, the `...Step` picture commands of each part into the dispatch in Editor/CI.cs and lines into ci/pictures.txt.
4. Then: story missions with rivals and chases (uses Wheelman), phone menu, tutorial, movable buttons.
5. APK run with the emulator, look at the pictures, README, version 3.0, pull request. Merging and updating the server are for the owner.

Conflicts between two parts (git merge-tree, last commits):
- handling + jobs: Assets/ApexDrive/Scripts/Vehicle/Garage.cs 
- handling + online: Assets/ApexDrive/Scripts/World/TownView.cs 
- handling + vehicles: Assets/ApexDrive/Scripts/Core/CarWalls.cs Assets/ApexDrive/Scripts/Core/OpenDrive.cs Assets/ApexDrive/Shaders/Racer.shader 
- handling + world: Assets/ApexDrive/Scripts/Vehicle/Garage.cs 
- jobs + online: Assets/ApexDrive/Scripts/UI/RoamPages.cs 
- jobs + police: Assets/ApexDrive/Scripts/Core/Life.cs 
- jobs + world: Assets/ApexDrive/Scripts/Core/Life.cs 
- online + vehicles: Assets/ApexDrive/Scripts/Race/Foot.cs Assets/ApexDrive/Scripts/Race/Open.cs Server/Stage.cs 
- online + world: Assets/ApexDrive/Scripts/Core/Streets.cs 
- police + vehicles: Assets/ApexDrive/Scripts/Core/Streets.cs 
- police + world: Assets/ApexDrive/Scripts/Core/Streets.cs 
- vehicles + world: Assets/ApexDrive/Scripts/Core/Streets.cs Assets/ApexDrive/Scripts/Race/Open.cs 


---

# Plan: ApexDrive 3.0: a full role-play open world. Rules and contracts for everybody who works on it

Research: see the last part of this file.

### How the code is built (read the README.md of the repository too)
- Unity 6000.3, URP, C# 9, Android. Everything is made by code: no prefabs, one scene built by Editor/Builder.cs, UI by UI/Ui.cs, shapes from .apx/.bytes files.
- Scripts/Core and Scripts/Net are plain C# (System.Numerics, no UnityEngine): tests and the server compile the same files. Put ALL rules and movement there, so they can be tested without Unity. The rest only shows it.
- No Unity on this machine. `bash Tools/check/check.sh` type-checks everything against hand-written stubs in seconds (a missing Unity member may be a gap of the stub: add it to Tools/check/stubs only if you are sure it exists in Unity 6000.3 with the packages of Packages/manifest.json). `bash Tools/check/tests.sh [name]` runs the tests of Server/Tests. Write tests for what you build (bot plays through it), in the style of Server/Tests/LifeTests.cs. Tests that run long: keep each below about 10 s.
- Pictures come from a GitHub run that only the lead starts. Editor/OpenTest.cs holds the `world ...` commands for ci/pictures.txt. Each part adds its own commands in its OWN file: `static partial class CI` in Editor/<Part>Test.cs with a method `static IEnumerator <Part>Step(Game g, string[] w, string name, Camera cam, Camera eye)`; tell the lead which lines to put in ci/pictures.txt (he wires the dispatch). Shoot(eye, name, false) takes a picture from a free camera, Shoot(cam, name, true) the screen with HUD.
- Performance is a feature (smooth on a middle phone): no garbage per frame, no LINQ/closures/strings in per-frame code unless the text has changed, pool everything, few draw calls, materials shared, no new real-time lights, colliders only near the player. Budget for each new part: below .3 ms per frame on a phone.
- UI: reference 1280x720, landscape, class Ui (Ui.Box/Panel/Label/Button/Ring, Tap, Shape, colours Ui.Accent etc.). Words on the screen: English, short, capitals for titles as everywhere. Parts that change often get Ui.Alone. Nothing may cover the controls (arrows lower left about 0-400 x 0-260 from the lower left corner, pedals lower right 0-400 x 0-330, boost/drift above them).
- Style: match the names and the tone of the code (short names, summaries in plain English), but write NORMAL line lengths (below about 180) in new files, one statement per line where it helps. Comments say why, in simple English. Never write a model or tool name into code or comments.
- Saves: fields may only be ADDED (JsonUtility). Everything that somebody has reached must survive: coins (save.credits), cars, licence, houses. Add to LifeSave with Mend/Join/Copy kept right (Join: of two saves the better one).
- New files need no .meta (Unity makes them).
- Nobody is hurt or killed in this game: people jump aside, crashes stun, no blood, no weapons. No gambling, no real money.

### Shared pieces already there
- `Core/Places.cs`, `map.Places`: all places (fuel x4, garage, dealer, police, hospital, bank, cafes, clothes, bus depot, cargo yard). Nobody writes coordinates of such a place anywhere else. Owner: WORLD (may move a place to where it looks right, and adds signs and buildings).
- `Core/Life.cs`: partial class. Job enum has Bus, Truck, Medic, Police. `partial void PoliceWork` (LifePolice.cs, owner POLICE), `JobWork` (LifeJobs.cs, owner JOBS), `DayStep` (LifeDay.cs, owner JOBS).
- `Race/Hooks.cs`: partial methods of Game and RoamHud for each part: Police*, Harm*, Work*, World*, Story*, Talk*. Implement yours in your own files; do not change the calls.
- Money only through `life.Paid?.Invoke(+-coins)` (adds to save.credits); news to the screen through `life.Said(big, small, good)`.

### Economy (coins; the cars cost 500 to 12000 today, houses 2500 to 30000; the level pays +4 % each, up to +50 %)
Per active minute: courier ~70, taxi/bus ~90, road service/medic/police ~120, truck ~150. Fines: 60 to 600, at most 10 % of the coins. Full tank 120 coins, lasts ~40 min of mixed driving (100 % = ~50 km). Repair 20 to 250. Bail 50 to 300. Cafe 25. Nothing may ever block somebody without coins: with none, fuel is a trickle, repair is basic, a fine waits as a debt paid from the next job (at most 30 % of each pay).

### Screen of the open world (1280x720)
- top left: box with place, coins; below it round buttons CARS, SHOW, LIFE, CHAT (x 60, y -132 ... -390).
- top right: pause II and CAM; small map 196x196 at (-16,-82) from the top right; task box to the left of the map (262x92).
- top middle: signs of speed traps (0,-16), toasts (0,-88), points (0,-140). Message (big words) in the middle, 150 above the centre.
- bottom middle: speed, gear, fuel; above it the large yellow action button (only while there is something to do).
- POLICE: stars, 5 in a row, right-aligned directly BELOW the small map (y -82-196-10); the busted bar and the search state as a thin line in the same box. HARM: condition of the car as a small bar beside the fuel bar at the bottom. TALK: chat lines left middle (x 118, y -104 downwards, four lines, as `Feed` does now). STORY: dialogue box bottom middle above the speed (0,92) 620 wide, only while somebody talks.

### Work rules
- You work in your own git worktree on your own local branch. Commit there often with clear messages (end each commit message with the line `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`). Never push, never touch another worktree, never call mcp__hearthbot__ tools, install nothing, download nothing into the repository.
- Touch only the files you own plus your hooks. If you need a small change in a file of somebody else, make it as small as possible (one line) and say so in your report: the lead merges.
- Before you end: check.sh clean, all tests of Server/Tests green (run in groups), everything committed. Report: what works, what you could not test, public names others may use, picture commands, known limits.

### Who owns what (phase 1)
- POLICE: Core/Wheelman.cs (an AI driver for the open world that everybody may use), Core/Law.cs, Core/Patrol.cs, Core/LifePolice.cs, Race/Police.cs, World/PatrolView.cs, UI/PoliceHud.cs, Editor/PoliceTest.cs, Server/Tests/LawTests.cs, its sounds.
- HANDLING: Core/ArcadeDrive.cs, CarSim.cs, OpenDrive.cs, CarSpec.cs, Core/Harm.cs (new), Race/CameraRig.cs, Race/Harm.cs (new), Vehicle/F1Car.cs (collisions), Vehicle/Dents.cs (new), UI/HarmHud.cs, Race/Effects.cs, World/Quality.cs, the HUD box with the speed in UI/Hud.cs, Tools/handling, tests.
- VEHICLES: Core/Cars.cs, Core/Traffic.cs (only the list Rides), Vehicle/WorkLook.cs, Vehicle/Livery.cs, Vehicle/RacerLook.cs (Coats), World/TrafficView.cs, Race/Work.cs (Work* hooks of Game), F1Car.Make (only which look is built), tests.
- JOBS: Core/Life.cs, Core/LifeJobs.cs, Core/LifeDay.cs, UI/LifeHud.cs, UI/WorkHud.cs, tests.
- WORLD: Core/Places.cs, Core/Streets.cs (traffic lights), Core/TownShapes.cs (new), Core/EndlessSide.cs, Core/OpenRoads.cs, World/OpenWorld.cs, World/TownView.cs, World/WorldLight.cs, Race/World.cs (new, World* hooks), Tools/open, tests.
- ONLINE: Net/*, Server/*, Race/OpenOnline.cs, Race/Online.cs, UI/TalkHud.cs, tests.
Shared contract for liveries: `Livery.Dress(Transform hull, string kind, float wide, float half, float high, float frontZ, GameAssets a)` returns a `Livery` object (kind "police", "medic", "cab", "bus") with `void Step(float time, bool lights)` for blinking lights; owner VEHICLES. Work cars, ids in Cars.All from number 21 on: "cab", "patrol", "medic", "citybus", "hauler".

---

# Research: driving + role-play on a phone (2 Jan 2027)

Marks: **[R]** = read on the named page. **[I]** = my own inference or proposal. Pages were read through a summarising tool; check a number at its source before quoting it. Ideas only: copy no names, art, maps or text.

### (a) Facts per game

**Drive Zone Online**
- 20x20 km coast, up to 32 players, 50+ cars, 30+ body parts each, vinyl editor, suspension/camber, engine and gearbox upgrades [R S1].
- Modes: free roam, drift, race, skill test (ramps), driving school (prizes at 7/14/21/30 stars). Later: player car market, day/night, Police vs Racers teams [R S1, S2].
- Drift is a toggle; with it off the tyres grip. Passive mode (no player collisions) in the phone menu. Cockpit camera; presets Very Low to High plus Custom [R S2].
- Loved: graphics, engine sound, tuning, drift mode. Hated: crashes, touchy steering, brakes too strong, cars stopping dead on impact, overpowered AI, slow car levelling, paid cars, 3.5 h ad waits, fixed buttons [R S1-S3].
- Not found: clubs, traffic, police-mode rules, driving assists.

**Grand Mobile**
- Seven starter quests: rent scooter 2,000; passport 5,000; mine work 5,000; medical card 5,000; **driving licence 20,000**; buy phone 3,500; eat 7,000. About 47,000 and 19 EXP [R S4].
- Truck: navigator > company > rent truck > warehouse > pick a business > unload. State company takes 15%, private 3-7% [R S5]. Taxi: rent a class, take orders in a tablet app; pay = distance x class; NPC and player customers [R S6].
- PayDay hourly. Sources conflict on hunger: the official FAQ calls food decorative, a BlueStacks guide says manage it [R S7, S8].
- Homes with unpaid tax are auctioned [R S7]. Radars fine automatically [R S9]. Jobs pay x3 17:00-20:00, capped at 100,000/h [R S10].
- Hated: crashes, slow loading, thin map content, confusion after the tutorial [R S11, S12].
- Not found: star levels, jail times, police pay.

**Black Russia**
- Level N needs 4N EXP (level 5 = 56 total). Jobs open by level: 1 farm/mine/factory, 3 taxi, 4 traffic police, 10 truck, 15 cash van, 18 diver [R S13]. PayDay EXP needs 20 active minutes in the hour [R S14].
- Income per hour: levels 1-3 2-10k; 3-9 20-80k; truck up to 250k; cash van 180-360k [R S15]. Truck trip about 10 min; **over 90% truck health = full rating** [R S16]. Taxi: late -10%; rating 4.9+ gives +10% [R S17].
- Licence: 15 questions (13 right) plus timed practical; car 2,500; lasts 30 days. Red light 400; 3 unpaid fines in 24 h = licence lost [R S18]. Causing a crash 30,000. Police earn 4,500-22,000 per PayDay by rank [R S19].
- Paid test drives at dealers [R S20]; homes sell back at 70% [R S21]; daily reward after 20 min play [R S22].
- Quitting during arrest = 30 min jail or warning [R S23]. Top complaint: **scams**; then login trouble, unfair bans, paid pass [R S24].

**SA-MP / FiveM servers**
- B-Zone: one star drops per 15 min played; for 1-6 stars, jail 4-18 min and fine $800-$7,000; a "clear" tool undoes stars given by abusive officers [R S25, S26].
- Local chat around 20 m [R S27]. /me, /do, /try, shout, whisper [R S28].
- FiveM guide: entry $2-3k/h, skilled $4-6k, professional $6-10k; used car 5-15 h, sports car 80-200 h [R S29].

**Others**
- Car Parking Multiplayer: players like role-play jobs; hate fuel gone "in 5 minutes", speed hacks, prices [R S30]. Grand Criminal Online: bots too accurate, crashes [R S31].
- Team chases: CarX Street 8 v 8 with spikes and EMP [R S32]; NFS Unbound 4 v 4, sides swap [R S33].

**Chases**
- GTA V: out of sight for 30/45/60/75/90 s at 1-5 stars; 3 stars adds helicopter and roadblocks; being seen resets the timer [R S34, S35]. GTA IV: search circle grows per star, re-centres when you are seen [R S36].
- NFS Most Wanted 2005: level 1 never rams; roadblocks come if you drive straight for seconds; spikes from level 4; busted only when stopped for a couple of seconds [R S37]. 2012: bust meter about 12 s [R S38].
- Fun came from breaking sight, cooldown tension, shortcuts and "bank it or push on" [R S39]. NFS Heat players hated a bust meter that kept running while they drove away [R S40].

### (b) Must-haves, ranked [I]

1. Stable 30 fps, no crashes, fast rejoin. Crashes are a main complaint in both reference games.
2. Good touch steering; movable, resizable buttons.
3. Guided first 30 minutes, ending in an owned car.
4. Jobs with a clear loop and instant pay.
5. Police: fair stars, readable search circle, short penalty.
6. Navigator with route line; phone menu as hub.
7. Licence, fuel, repair: light, never blocking.
8. Player interaction: local chat, emotes, passengers, safe trade.
9. Police as a playable job; then ambulance and tow.
10. Garage, house, daily tasks; later businesses, clans, auction.

### (c) Recommendations [all I; scale money to the game's current values]

**First session**: driving by minute 2, first job paid by 5, licence by 12, fuel and food by 20, own car by 30. Start $1,000 + seven quests $4,000 (licence pays most) + two jobs = first car $7,500.

**Pay per active minute**: courier $300, taxi/bus $450, tow/police/ambulance $700, truck/cash van $1,000. Top is 3.3x the start, not 50x. Trips 2-5 min, truck 4-6.
Pay = (base + distance) x condition (100% above 90% health, minimum 60%) + up to 20% on-time or smooth-ride bonus.

**21 cars**: 5 budget $7.5-35k; 6 comfort $60-120k; 5 sport $250-450k; 3 luxury $600-900k; 2 super $1.2-1.5M. That is 0.5-3 h, 3-5 h, 8-13 h, 18-27 h and 36-45 h of saving at the matching job (70% of time earning, 20% lost to sinks). Free 60 s test drive; dealer buys back at 65%.

**Levels**: level N needs 4N EXP; 1 EXP per job, 1 per 20 active min, 20 from starter quests (= level 3). About 16 EXP/h, so level 8 after some 8 h. Unlock: 1 courier, 2 taxi, 3 bus/tow, 4 police, 5 truck, 7 ambulance, 8 cash van.

**Stars for a 2x2 km map** (120 km/h crosses it in 60 s, so GTA's times are too long):

| Star | AI cars | Search radius | Hide time | New | Fine |
|---|---|---|---|---|---|
| 1 | 2 | 120 m | 15 s | follow, siren | $800 |
| 2 | 3 | 170 m | 22 s | ramming, boxing | $1,800 |
| 3 | 4 | 230 m | 30 s | roadblock | $3,000 |
| 4 | 5 | 300 m | 40 s | spikes, helicopter | $4,500 |
| 5 | 6 | 380 m | 50 s | heavy SUV | $6,000 |

- Fine capped at 10% of cash plus bank. Speeding and red light $300, no star on first offence. 1 star: hit a police car, flee a stop, hit-and-run.
- Police see 100 m in a 120-degree cone, 25 m all round. Sight lost after 3 s. Seen again = timer resets, circle re-centres.
- **Busted**: under 8 km/h with police within 10 m for 4 s. Meter empties twice as fast once you exceed 15 km/h or they fall back 15 m.
- Roadblock: 200+ m ahead, always one 4 m gap, 3 s warning, one per 40 s at most. Spikes slow you (60 km/h for 20 s), never end the chase.
- Escapes: 6-8 hideouts (car parks, tunnels, alleys), respray ($500, only unseen), car swap.
- After arrest: 20-60 s at the station or bail; keep the car. Aim for chases of 90-180 s.
- Escape pays less than one job minute, or crime replaces work.

**Player police** (50 online): 10 officers at most, 4 per suspect. Stars come from the game, never typed by an officer. Push-to-spin help only below 110 km/h; spikes once per 45 s. Patrol, stops and arrests pay like tow; the same pair within 10 min pays nothing. A suspect who disconnects gets 60 s to return, then the fine.

**Sinks (20-25% of income)**: fuel 5%, repair 5-8%, fines, rent, tuning, plates, 5% trade fee. Full tank 40 min; 3-4 stations; empty = limp at 30 km/h; work vehicles fuel free. Hunger optional, never deadly. Hospital: back in 10 s, $300.

**Homes**: instanced so nobody misses out; $40-400k; 2/4/8 garage slots; late rent locks perks, never takes the house.

**Talk**: whisper 4 m, talk 20 m, shout 45 m; 8-12 emotes; quick phrases in Hindi and English. Trade: both lock, 3 s wait, both confirm, server checks.

**HUD**: map top left; money and stars top right; steering left, pedals right; speed/fuel/health bottom centre; one context button.

**Handling**: arcade-real. Less steering angle at speed, traction and stability help on by default, drift button, glancing hits slide instead of stopping.

**Smoothness**
- Use only 65% of frame time: 22 ms at 30 fps, 11 ms at 60 [R S41]. Google Play calls a session slow when over 25% of frames miss 20 fps [R S42].
- Rigidbody Interpolate on the player car; never move its transform directly [R S43]. Camera in LateUpdate [I]. Unity suggests a 0.03 fixed step at 30 fps [R S44]; I would keep 0.02 for cars, maximum step near 0.07 [I].
- LOD groups, baked occlusion, SRP Batcher, ASTC, few real-time shadows [R S45]. GPU Resident Drawer costs GPU time on weak phones; measure first [R S46].
- Render scale 0.7-1.0 by temperature (Adaptive Performance 5.0+, Android provider) [R S47; range I]. Frame pacing helped one game, but Unity's option stuttered on some weak phones: test both [R S48, S49].
- Pool cars, effects and text; incremental GC; split canvases [R S41, S44]. Traffic 12-18 cars within 180 m; full physics only within 60 m; other players drawn 150 ms in the past [I].

### (d) Avoid [I unless marked]

- Paid-only fast cars, paid star removal, loot boxes (Google Play requires odds shown before any paid random item [R S50]).
- Income growing 50x by level; early work feels worthless.
- Long jail, 15-min stars, lost houses, licence expiry: wrong for short phone sessions.
- Officers handing out stars; unprotected trades; money decided on the phone instead of the server.
- Blocking play: fuel every 5 min, hunger death, long ads.
- Rubber-band or perfect-aim AI; bust meters that ignore escape.
- A bigger map before the 2x2 km is full of things to do.

### Sources
S1 apps.apple.com/app/id6458189799 · S2 m-s-y.com/en/app/review/drive-zone/ · S3 justuseapp.com (Drive Zone reviews) · S4 intercom.help/grand-mobile 12398007 · S5 same, 11978794 · S6 same, 11978773 · S7 same, 12398016 · S8 bluestacks.com gm-tips-tricks-ru · S9 bluestacks.com gm-beginners-guide-ru · S10 bluestacks.com gm-best-works-ru · S11 rustore.ru com.grand.cr/reviews · S12 rustore.ru/prostore/grandmobile-obzor · S13 wotpack.ru uroven-v-blek-rasha · S14 blackhubgames.helpshift.com faq/14 · S15 esports.ru kak-zarabotat-v-black-russia · S16 wotpack.ru dalnoboyschik · S17 wotpack.ru taksi · S18 helpshift faq/22 · S19 wotpack.ru otvety-gibdd · S20 helpshift faq/28 · S21 helpshift faq/41 · S22 helpshift faq/49 · S23 helpshift faq/203 · S24 rustore.ru com.launcher.brgame/reviews · S25 rules.b-zone.ro wanted-clear · S26 rules.b-zone.ro jail · S27 forum.cfx.re/t/10239 · S28 wotpack.ru vse-komandy · S29 space-node.net fivem-rp-economy · S30 justuseapp.com (Car Parking) · S31 apps.apple.com/app/id6468962485 · S32 traxion.gg carx-streets-showdown · S33 ea.com vol8-cops-vs-racers · S34 grandtheftwiki.com Wanted_Level_in_GTA_V · S35 gta.wiki Wanted_Level_in_GTA_V · S36 gta.wiki Wanted_Level_in_GTA_IV · S37 gamepressure.com needforspeedmostwanted/zc1fe · S38 gamepressure.com needforspeedmostwanted2012/z14481 · S39 operationsports.com escaping-the-cops · S40 forums.ea.com busting-timer 9369708 · S41 unity.com profiling-memory tips · S42 developer.android.com vitals/slow-session · S43 docs.unity.com rigidbody-interpolation · S44 unity.com physics-ui-audio tips · S45 unity.com graphics-and-assets tips · S46 docs.unity.com gpu-resident-drawer-performance · S47 developer.android.com unity-adpf · S48 developer.android.com/stories/games/swappy · S49 discussions.unity.com/t/803605 · S50 support.google.com answer/9858738
