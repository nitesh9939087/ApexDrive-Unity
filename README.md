# Apex Drive

A Grand Prix racing game for Android, made with Unity 6.3 LTS and the Universal Render Pipeline: two cars with open wheels and seventeen closed ones, eleven rivals, two tracks (a 4.8 km street circuit between the sea and the town, and a 3.4 km road circuit in a green valley), five skies, race, time attack, an endless highway with traffic, and races against other people online.

## Get the APK

GitHub builds it, no Unity on your own computer is needed.

1. Open **Actions**, choose the newest green run of "Apex Drive APK".
2. Below **Artifacts** download `ApexDrive-APK`, unpack it, copy `ApexDrive.apk` to the phone and open it. Android asks once whether it may install apps from this source.

Every push to `main` makes a new one. It is signed with the open test key `ci/test.keystore`, so a new APK goes over the old one and the records stay. For a store, take a key of your own and keep it secret. The run needs two secrets of a free Unity account (**Settings > Secrets and variables > Actions**): `UNITY_USERNAME` and `UNITY_PASSWORD`. What a run does stands in `ci/steps.env`: `apk`, `phone` (tries the game on an emulator), `pictures` (the game drives by itself and takes the pictures listed in `ci/pictures.txt`) and `report` (sends pictures and logs to the branch `ci-out`).

## Open it in Unity

Unity **6000.3.31f1** with Android Build Support. Open the folder, wait for the import, then choose **Apex Drive > Build the scene** in the menu and press Play in `Assets/ApexDrive/ApexDrive.unity`.

## Play

| | Phone | Keyboard | Gamepad |
|---|---|---|---|
| Steer | two arrow buttons at the lower left; the thumb may land beside them and slide from one to the other (SETTINGS has a round wheel and tilting the phone too) | A D or arrows | left stick |
| Gas | GAS: the higher the thumb on the pedal, the more | W or up | right trigger |
| Brake | BRAKE, or slide over from GAS | S or down | left trigger |
| Backwards | hold BRAKE in a standing car | S or down | left trigger |
| Hand brake | HAND BRAKE above the gas: hold it and turn | Space | B |
| Drift | DRIFT: one tap on, one tap off | Left Ctrl or X | X |
| Boost | tap BOOST | hold Shift | hold A |
| Look around | a finger on the free part of the screen: all the way round the car, and from below to nearly straight above | | |
| Horn, on the endless road | HORN above the arrows | | |
| Camera, five views | CAM | C | View |
| Back on the road | RESET | R | |
| Pause | II | P or Esc | Menu |

The car is yours alone: it does not steer or follow the road by itself, and with gas alone it ends in the first wall. It has weight: who brakes or gives gas has less grip left for the bend, so brake before the bend, turn, then give gas. It steers like Sergey Makeev's Arcade Car Physics, a ready-made control for games like GTA: the car goes where its wheels point. A short tap of an arrow moves it a little, an arrow that is held turns it hard within a quarter to half a second, and as soon as you let go it drives straight on. A bend takes no speed away. The yellow ring around an arrow shows how far the wheel is turned. Without DRIFT the rear stays behind the car: when it steps out, the car catches it by itself. The brakes never lock, so it still turns in while it brakes. Lifting in a bend pulls the nose in. HELP WITH BRAKING stands on LITTLE: it only brakes when the car is much too fast for the bend, and who brakes himself is quicker; OFF takes it away. HELP WITH STEERING turns the car less when an arrow is held for so long that it would throw it into the wall on that side; it never stops the turning altogether, begins later on the wide endless road, and never turns the wheel by itself. A touch of a wall costs little, a hard hit most of the speed. BOOST gives a few seconds of full power for one tap. Overtaking, fast corners, the slipstream and slides fill it. HAND BRAKE locks the rear wheels: with an arrow the car turns up to ninety degrees across its way within a second and loses about a third of its speed, then gas pulls it out in the new direction; a short tap only turns it into a tight bend. DRIFT is a switch: while it is lit, every bend taken with gas becomes a slide of thirty to forty degrees that the wheel leads, from one side to the other, and the car goes straight when the wheel does. Slides count points and fill BOOST. The phone never vibrates. The brake pedal slides too, but softly: a short tap only slows the car, at full grip; held for longer in a fast bend it lets the rear go little by little over about a second, up to thirty degrees or a bit more, the more the wheel is turned and the faster the car is, and none below about 60 km/h. Let the brake or the wheel go and the tyres take hold again as softly. The switch BRAKE HELD IN A BEND DRIFTS on the page SENSITIVITY takes this away. The line on the road is green where full power is fine and red where it is time to brake; the brake pedal lights up as well. A car that stands against a wall comes off it when the wheel is turned; one that points the wrong way is put back on the road after two seconds. Gas in the moment when the red lights go out is a perfect start: a push and a piece of boost. Every race has three goals of its own (a place, something to do on the way, something to avoid). Each one won gives a star and credits, and the stars make the rank on the home screen. Before the lights the camera shows the grid and the goals; a tap skips it. In time attack your best lap drives along as a car of light. DRS opens by itself behind the green lines on the ground when another car is close ahead. SENSITIVITY, in Settings and on the pause page, has a bar from 50 to 200 % each for the steering, how fast the front wheels follow the hand, gas, brake and looking around, with a wheel beside them to try it out; the steering stands on 120 %. Buttons or tilt instead of the wheel, how much the steering helps, gas and brake by themselves, easy or pro handling, graphics, 30, 60 or (where the screen can) 90 and 120 pictures a second, a meter for them (with it on, the result page also says how the race ran on this phone), music and sounds are in Settings. The game finds out how fine a picture the phone can draw at that speed and keeps to it.

The cards under CHOOSE YOUR MAP, on the first page and on the page before the race, choose where to drive; TEST DRIVE has the same card on the CARS page. HARBOUR is the street circuit with walls close to the road. VALLEY goes up and down through hills and woods, with eleven corners; beside its road lie kerbs, grass and gravel before any wall comes: grass holds less than three quarters of what the road holds, and gravel takes the speed out of the car. Each track has its own best laps and ghosts, and the championship visits both.

CARS on the first page shows all nineteen cars, their class (S to D), what each can do, and its paints. They really differ: from 0 to 100 km/h in 2.0 to 5.6 seconds, 231 to 371 km/h at the end of the straight, one to eight gears, and a sound for each kind of engine. TEST DRIVE takes any of them round the track alone, also one that is not bought yet. Five cars are free, the others cost credits from races. Every car has its own upgrades in the GARAGE, its own best laps and its own ghost. Who races a car with open wheels (FORMULA APEX, MERCEDES W17) meets formula cars; who races a closed car meets eleven different ones of the other sixteen, as quick as the own car, so that every car can win.

CHAMPIONSHIP on the first page is five races, each under another sky, against the same eleven drivers. The first ten of each race get 25, 18, 15, 12, 10, 8, 6, 4, 2 and 1 points, the next race starts from the place where the last one ended (4th at best), and the table at the end decides about the title and the prize. It can be left after any race and goes on where it stopped (`Season.cs`).

ENDLESS ROAD on the first page is a highway that never stops, with everyday traffic: saloons, hatchbacks, SUVs, sports cars, pickups, vans, auto rickshaws, trucks, tankers and buses that keep to the right (BOTH WAYS: your side is the right one, on the left they come towards you), follow each other, change lanes and brake. The road is nearly empty at first and fills over the first seven kilometres, the sooner the faster you drive; they come evenly spread over the lanes, neither in heaps nor with long empty stretches, and nobody drives side by side in the same half of the road, so there is always a lane to overtake in, and who creeps along is overtaken. A record counts the metres. Points come from metres, from overtaking, and most from passing closely: each close pass raises the factor up to x10 while the chain lasts, and fills BOOST. On the road with two ways the side of those who come towards you gives more points. A hard crash takes one of three lives, and one comes back every ten kilometres. HORN makes the one in front clear the lane if he can. Coast, fields, forest hills, desert and city follow each other through tunnels, each time in another order; the page before the ride chooses one or two ways, how full it is, the sky, and where it begins (`Race/Endless.cs`, `Core/EndlessRoad.cs`, `Core/Traffic.cs`, notes in `Tools/endless/NOTES.md`).

Small missions run along with it, one after the other: five close passes, ten cars overtaken without a crash, a kilometre at 180 or more, 200 metres of clean drift, passes against the oncoming traffic, a chain. The one that runs stands in the upper corner; done, it brings extra points, and each round asks for a little more. The page at the end counts them (`EndlessMissions.cs`).

## Online

ONLINE on the first page races against other people, and against nobody else: as many cars start as there are people, up to twelve. **QUICK RACE** joins whoever is there and starts by itself, 15 seconds after the second one has come or as soon as all are ready; track and sky change from race to race. Who is alone sees whether others are driving just now, and can drive laps until the race calls. Who gives up a quick race loses its points, and the car goes off the road; when all others have given up, the last one has won. **MAKE A ROOM** gives five digits for friends, who type them at **JOIN A ROOM**; the host chooses track, laps and sky. Everybody comes in the own car and paint; online all cars go equally well, without the upgrades of the garage and with ARCADE handling, so that only the driver counts. Quick races count for points and a rank, and the LEADERBOARD shows who has the most of them and the best laps on every track under each sky. When the network breaks off, a computer keeps the car going until its driver is back, for half a minute at most.

It needs one server that everybody meets on. A free machine of Oracle is enough, and one command puts it there: see [Server/README.md](Server/README.md). Its address stands in `Assets/ApexDrive/Resources/server.txt` and comes with the game: players press QUICK RACE or MAKE A ROOM, or type the 5 numbers of a friend's room, and never see an address.

## How the car works

Unity's `Rigidbody` carries the car, and 100 times a second `CarSim` works out what the ground, the engine and the air do to it.

- **Tyres:** Pacejka's Magic Formula for each wheel, with load, slip angle, slip ratio and relaxation, from the library Pacejka Physics. Kerbs, paint and rain have less grip.
- **Suspension:** spring, bump and rebound damping, anti-roll bars and the spring of the tyre itself. In ARCADE the springs are soft: the body leans in a bend, dives on the brakes, squats on the gas, rides over the long waves of the road, gets light over a crest and thuds down behind it, and rocks when it hits something. `arcFloat` says how often it swings in a second, `arcRoll`, `arcNod` and `arcRise` how far it leans, dives and squats, in degrees. The tyres follow the pedals, not the swinging, so a soft car is as easy to drive as a hard one. It leans, but it never falls over. The camera follows the road and not the body, so all of this is seen. A floor that would dip into the road is drawn a little higher (`Low.cs`, made by `Tools/low.py` from the shapes; run it after adding a car). The rivals drive on hard springs; `Sway` lets their bodies move the same way.
- **Drive:** torque curve up to 13,200 rpm, eight gears, clutch, limited slip, electric motor with a battery that fills up under braking.
- **Air:** downforce and drag with speed, slipstream, a flap that opens.
- **ARCADE handling (the default):** `ArcadeCar` holds the driving of Sergey Makeev's Arcade Car Physics with the numbers of his own car: how far and how fast the front wheels turn at each speed, how they come back, and tyres that take away a fixed part of what the car goes to the side in every step. Two things differ: arrows on glass work faster than his keys, and the other arrow brings the wheels back at once. The tyres hold up to about 4 to 5 g (`arcSlow`, `arcFast`); his have no limit. `ArcadeDrive` puts the heavy car around it: weight, springs, brakes, slides, walls. Each tyre holds as much as the weight on it allows, best at a small angle and a little less when it slides; brakes and gas take their part of that. The weight moves to the front under the brakes and to the outer wheels in a bend. Lifting takes hold from the rear tyres (`arcLift`), so the nose tucks in, less at speed. The rear tyres always keep a share of their side grip (`arcGrab`), the turning of the car is damped against the bend that it really drives (`arcCalm`), and without DRIFT the front wheels steer against a slide (`arcCatch`). Brakes leave the front tyres enough to turn (`arcTrail`). DRIFT aims for an angle (`tailOut`) instead of taking grip away. The brake held in a fast bend goes through `Ease`: `eased` grows with speed, wheel and time on the brake (`arcEaseIn`, `arcEaseTap`, `arcEaseGrow` ...) and dies away again, and with it the angle that the rear may take, so there is no edge between grip and slide; the end of every DRIFT slide is handed over to it as well. `Tools/handling` measures all this without Unity (`dotnet run -- sum all`: angles, how fast they come and go). A half turned wheel is half of the hardest bend, at every speed. Nothing follows the road. Cars that touch side by side get one short push apart (`CarSim.Part`), and the computer leaves more room for a moment (`Pilot.Shy`). The rivals brake and bend by the same numbers (`ArcadePace`) then; a weaker one is slower in the bends but brakes as late, and the field stays near the person (`Pilot.Band`). `Rewards` fills the boost. 
- **EASY handling:** `EasyDrive` works out what the tyres do to the side for the player's car. The wheel says how fast the car goes to the side of the road, and the road itself is followed. The nose turns first, the car follows, it never spins, and a wall turns it along instead of stopping it. Gas and brake stay with the player: too fast for a bend means wide.
- **REAL and PRO handling:** all forces from the tyre model. `WheelHelp` turns the wheel on the screen into a way across the road (REAL), or nothing helps (PRO). To choose in SETTINGS.
- **Others:** the rivals sit in the same car with the full tyre model and only have steering, gas and brake. In ARCADE they go by the pace of the person (`Field.cs`): the game learns from every lap of a race how fast that is, and the level says how fast the others are against it. In ROOKIE a clean race wins, RACER takes a good one, EXPERT a very good one, and CHAMPION does not come down to anybody. The three best stay in sight in the first half; then everybody drives an own pace. Who is far ahead waits a little, who is far behind hurries a little.

Weight, springs, grip and power stand in `Assets/ApexDrive/Scripts/Core/CarSpec.cs`. What makes the closed cars different (size, grip in slow and fast bends, push off the line and at speed, gears and how long they take to change, kind of engine, brakes, top speed, how the tail comes round) stands in `Assets/ApexDrive/Scripts/Core/Cars.cs`.

**Fire, lamps and camera:** where the pipes and brake lamps of each car are stands in `Assets/ApexDrive/Scripts/Vehicle/Tail.cs`; `Race/Effects.cs` draws two flames there with BOOST, an orange pop when a gear goes in, and the red light of the brakes on the road. The chase camera (`Race/CameraRig.cs`) hangs on springs behind the way that the car takes, not behind its nose. A new car needs a line in `Tail.cs`.

**Another track:** `Tools/valley` shows the way. `line.py` holds the line, the corners and the heights, `road.py` makes the road and what the cars need to know about it (`circuit.bytes`, `lane.bytes`), `world.py` makes the land, walls, stands, houses and plants. All files of a track lie in one folder below `Assets/ApexDrive/World`, and a line at the end of `Tracks.All` (`Scripts/Core/Tracks.cs`) puts it into the game. The number of a track is its place in that list and is kept in the saved game.

**Another car:** write how its materials look into `Tools/cars.py`, run `python3 Tools/cars.py <folder with the models> Assets/ApexDrive/World/Cars.apx`, and add a line at the end of `Cars.All` and its first paint to `Coats.New`. The number of a car is its place in that list and is kept in the saved game, so the order must stay.

**A car in the colours of its team**, like the MERCEDES W17, wears a picture: `Tools/painted.py` makes a light shape and bakes paint and logos of the full model onto it (`python3 Tools/painted.py <folder with the models> Assets/ApexDrive`). It cannot be painted in the game.

## How it looks

Light works on every surface as in nature (PBR): how rough it is, whether it is metal, and how its small bumps lean decide how sun, sky and floodlights come back from it.

- **Road:** the stones are the asphalt `asphalt_02` of Poly Haven at 1K, with its roughness map; `Tools/pbr.py` takes them from `Tools/photos` and adds the wide stains, seams of tar and rubber. Dry asphalt is dark and matt by day and by night (no metal, smoothness 0.15 at most); only rain makes a mirror of the low places first.
- **Neon:** `Shaders/Neon.shader` draws every tube of the endless road (gates, signs on houses, frames of the boards, roof edges) with one material and two triangles for a tube; the shapes come from `Core/EndlessNeon.cs`. By night the player's car has a faint light below it.
- **Reflections:** paint, glass, chrome and the wet road mirror what really stands beside the road at that place. `Tools/view/around.py` draws it once for the whole lap (`Textures/around_0.png`, `around_1.png`). Run it again when much of a track's scenery changes.
- **Walls, rails, boards, grass, gravel and rock** have maps for bumps, roughness and metal (`trackside_n.png`, `ground_n.jpg`). The picture quality LOW leaves these out for weak phones.
- **Grass:** beside the road of VALLEY stand real blades (`Grass.apx`, `Blades.shader`, made by `Tools/valley/world.py` and `Tools/pbr.py blades`), 60 m around the viewer, 45 m with MEDIUM, none with LOW.
- **Lamps:** the front lamps of closed cars are always on. In the dark, in the rain and in the tunnel they glow, and those of the own car light up the road.
- **How sharp:** the game draws as many lines as the phone can manage (`Quality.cs`): MEDIUM 560 to 810, HIGH from 660, ULTRA from 820. It draws fewer when pictures come late, and more again when the phone has time. If fewer lines do not help, it goes back and leaves out small things instead. With FPS METER on, the result page tells how many lines it was.

**See it without Unity:** `python3 Tools/view/view.py` draws the game's own shaders on this computer in seconds; `view.py check` compiles all of them and prints what each costs per pixel. `HALF=1` draws with the short numbers that phones use, and `cost.py` counts the steps of each shader for a pixel. Phones work twice as fast with `half`, but keep places, directions and highlights in `float`.

## What is where

| Folder | |
|---|---|
| `Assets/ApexDrive/Scripts/Core` | circuit, car physics, computer drivers; plain C# without Unity |
| `Assets/ApexDrive/Scripts` | the game: world, cars, race, sounds, screens |
| `Assets/ApexDrive/Scripts/Net` | what phones and server say to each other; plain C#, the same files in both |
| `Server` | the race server, its tests, and how to put it on a machine |
| `Assets/ApexDrive/Shaders` | light, paint, road, sea, sky, film look |
| `Assets/ApexDrive/World`, `Textures`, `Audio` | shapes, pictures, sounds |
| `Assets/ApexDrive/Editor` | import rules, builder of the scene, what GitHub runs |
| `Packages/com.parozudev.pacejkaphysics`, `Packages/com.atgsimulator.vehiclenoisesynthesizer` | the two libraries, with their licences |
| `Tools` | Python scripts that made the circuit, the world, the materials and the music (`Tools/audio/music.py menu out.wav`) and the engines of the closed cars (`Tools/audio/engines.py Assets/ApexDrive/Audio`) |

The game that was here before is on the branch `backup-shatter-pulse`.

## Credits

Libraries:

- [Pacejka Physics](https://github.com/parozu/Pacejka-Physics) by Pablo Rodríguez Zuriaga (parozu), MIT licence
- [Arcade Car Physics](https://github.com/SergeyMakeev/ArcadeCarPhysics) by Sergey Makeev, MIT licence (`Licences/ArcadeCarPhysics.txt`): the driving of the player's car, ported in `ArcadeCar.cs` and `ArcadeDrive.cs`
- [Vehicle Noise Synthesizer](https://github.com/ATG-Simulator/VehicleNoiseSynthesizer) by ATG Simulator, MIT licence
- [Jrs Follow Camera](https://github.com/Jermesa-Studio/Jrs_Follow_Camera_with_smooth_feature_for_Unity) and [Jrs Orbit Camera](https://github.com/Jermesa-Studio/smooth-third-person-vehicle-orbit-camera-script-for-unity) by Jermesa Studio, MIT licence (`Licences/Jermesa-cameras.txt`): how the chase camera follows and how a finger turns it, changed in `ChaseSprings.cs`
- [Road Architect](https://github.com/FritzsHero/RoadArchitect) by its authors, MIT licence (`Licences/RoadArchitect.txt`): lamps, road signs, rail, barrier and kerb of the endless road, changed by `Tools/endless/roadarchitect.py`
- [Car Studio](https://github.com/unitycoder/com.unitycoder.carstudio) by unitycoder, VibeLicense 1.0 (`Licences/CarStudio.txt`): the shapes of seven vehicles in the traffic, made with it and changed by `Tools/endless/vehicles.py`
- [LiteNetLib](https://github.com/RevenantX/LiteNetLib) by Ruslan Pyrch, MIT licence (`Licences/LiteNetLib.txt`): carries the news of the online races

These have to be named wherever the game is published:

- "2021 Redbull RB16B" by [Dave Love SketchFab](https://sketchfab.com/Tyler_Dave), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: fewer triangles, own liveries without the original names and logos, parts that nobody sees left out, a driver added.
- The rivals: "F1 2022 concept car" by [The 3D Dude](https://sketchfab.com/The_3D_Dude), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: three light models, wheels, driver and lamps added, own paint with invented team names.
- The closed cars, all changed: fewer triangles, inside and unseen parts left out, own paint, lamps and wheels that turn, three light models for the rivals:
  - HALCYON GT: ["Generic Sport Coupé Car"](https://sketchfab.com/3d-models/generic-sport-coupe-car-820a13c4831c41959ce75e6c2014e882) by MMC Works (Márcio Meireles), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - VANGUARD 67: ["Vanguard - Fictional Muscle Car"](https://sketchfab.com/3d-models/vanguard-fictional-muscle-car-194ab4697e7a46be8ffb5103f877cd59) by SimonStrikesBack, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - CHEETAH V12: ["Generic Supercar "Cheetah""](https://sketchfab.com/3d-models/generic-supercar-cheetah-f5420af7b30c4e8c874be33cc58724f2) by mk2design, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - NOVA CONCEPT: ["Car Concept"](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept) by Eric Chadwick, © 2024 Darmstadt Graphics Group GmbH, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), made from "Free Concept Car 004" by Unity Fan (CC0); logos taken off
  - GOBLIN V12: ["Fictional supercar - V12 Goblin"](https://sketchfab.com/3d-models/fictional-supercar-v12-goblin-0a20e49ad5774d778567cb5c3f345786) by ollitei (Olli Teittinen), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - ABYSS GT: ["Tokii Abyss GT.7 V12"](https://sketchfab.com/3d-models/tokii-abyss-gt7-v12-c399568541104e0e903cf138b1e24908) by Glas'kavin, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - KA01 PROTOTYPE: "KatAttak KA01 LMP2 Prototype Full" by mosigana, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), from [pocket-endurance](https://github.com/guillemgonzalo/pocket-endurance)
  - AZURA TUNER: ["Generic Coupe "Azura""](https://sketchfab.com/3d-models/generic-coupe-azura-2e1a3699de7e4f688d328dc005ef1aac) by mk2design, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - KIRI DRIFT 94: ["Kiri '94 Racemod - Low Poly model"](https://sketchfab.com/3d-models/kiri-94-racemod-low-poly-model-64d5d6f074a84717ac6d764f35c95285) by Daniel Zhabotinsky, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/); plates and stickers taken off
  - HAMMER V8, KESTREL RS, TALON V10: "Muscle Coupe", "Rear-Engine Sports Coupe" and "Mid-Engine Supercar" from ["Realistic Cars"](https://vinish.dev/free-3d-models/realistic-cars/) by vinish.dev, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - VOLTA HYBRID, REGENT V12: "Electric Luxury Fastback" and "V12 Grand Tourer" from ["Premium Vehicles"](https://vinish.dev/free-3d-models/premium-vehicles) by vinish.dev, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - COMET LM: ["Generic Sport Car Low Poly"](https://sketchfab.com/3d-models/generic-sport-car-low-poly-7ad3bfb2bd7449c19698fc7d0592a601) by Han66st, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
  - ZERO 50: ["FREE AI based ConceptCar 050"](https://sketchfab.com/3d-models/free-ai-based-conceptcar-050-public-domain-cc0-3f7a98a53efe48068adddf0c0f3ddbae) by Unity Fan, [CC0](https://creativecommons.org/publicdomain/zero/1.0/)
  - LAMBORGHINI AVENTADOR: ["Lamborghini Aventador Roadster (www.vecarz.com)"](https://sketchfab.com/3d-models/lamborghini-aventador-roadster-wwwvecarzcom-f2d7da886a6840b6a1e9ccc6e09675f4) by [vecarz](https://sketchfab.com/heynic), [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/). **NC: this car has to go before the game earns any money**, also with advertisements.
- MERCEDES W17: ["2026 Mercedes W17"](https://sketchfab.com/3d-models/2026-mercedes-w17-b806f1e70aa343219e7158169549b97b) by Dave Love SketchFab, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), changed: fewer triangles, paint and logos baked into one picture, driver and hands of the formula car, light models for the others
- The line of the track VALLEY, for games that earn no money only: ["Race Track - C .001 - 3.3km"](https://sketchfab.com/3d-models/race-track-c-001-33km-ae5378bd1cde4f13830eec4bf71eb3bd) by Kristo.V, [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/). Changed: its middle line and widths taken over, heights, kerbs, run-off and everything beside the road made new. Before this game is ever sold, shows advertisements or asks for money, this track has to go or its author has to agree.
- Names, logos and colours of Mercedes, Lamborghini and the sponsors belong to their owners. This is a hobby project; none of them has anything to do with it.
- Stacks of tyres: "Race Track Assets Pack" by [Cherk](https://sketchfab.com/alex20010804), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: rendered into the trackside picture.
- Leaves of trees, bushes and grass by [LOLIPOP](https://sketchfab.com/lolipop_1707), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: single twigs put together to new plants and rendered into one picture.
- The rival that goes by, and the colour of the engine: "Formula 1 Whoosh Zip Flyby 6" by [Geoff-Bremner-Audio](https://freesound.org/s/745819/), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: cut, filtered, played at three speeds.
- The engine is sent through exhaust recordings from [engine-sim](https://github.com/ange-yaghi/engine-sim), copyright 2022 AngeTheGreat (Ange Yaghi), MIT licence.
- The engines of the closed cars (V8, V10, V12, flat six, turbo, electric): made for this game, worked out from the firing order and the pipes by `Tools/audio/engines.py`. No samples of anybody.
- Music: made for this game, worked out note by note by `Tools/audio/music.py`. No samples of anybody.
- Letters: Barlow Condensed by Jeremy Tribby, SIL Open Font License 1.1 (`Assets/ApexDrive/Fonts/OFL.txt`). The Hindi words on the trucks: Noto Sans Devanagari by the Noto Project, SIL Open Font License 1.1; the font itself is not in the game.

Free to use without a credit (CC0), with thanks: photo textures (the asphalt `asphalt_02` among them) and sky colours by [Poly Haven](https://polyhaven.com), [ambientCG](https://ambientcg.com) and rubberduck (OpenGameArt), height maps by ambientCG and Chris J. Mitchell, sounds by authors of Freesound and OpenGameArt and by [Kenney](https://kenney.nl).

All names on boards, cars and buildings are invented. The game has no connection with Formula 1, its teams or its sponsors.
