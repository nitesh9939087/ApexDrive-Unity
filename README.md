# Apex Drive

A Grand Prix racing game for Android, made with Unity 6.3 LTS and the Universal Render Pipeline: one formula car, eleven rivals, a 4.8 km street circuit between the sea and the town, five skies, race and time attack. And a free city: an island of 2.3 x 2.6 km with hills, 5,600 houses, traffic and a road car.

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
| Steer | round wheel at the lower left: pull the thumb to the side | A D or arrows | left stick |
| Gas | GAS: the higher the thumb on the pedal, the more | W or up | right trigger |
| Brake | BRAKE, or slide over from GAS | S or down | left trigger |
| Backwards | hold BRAKE in a standing car | S or down | left trigger |
| Slide | hold DRIFT (handbrake) and turn | Space | B |
| ERS, electric power | hold ERS | Shift | A |
| Look around | a finger on the free part of the screen | | |
| Camera, five views | CAM | C | View |
| Back on the road | RESET | R | |
| Pause | II | P or Esc | Menu |

The speed is yours: the car never brakes by itself, and with gas a bend takes no speed away. Too fast, and it runs wide. The line on the road is green where full power is fine and red where it is time to brake; the brake pedal lights up as well. The car never turns round by itself, and one that is stuck or points the wrong way is back on the road after two seconds. In time attack your best lap drives along as a car of light. DRS opens by itself behind the green lines on the ground when another car is close ahead. Buttons or tilt instead of the wheel, how much the steering helps, gas and brake by themselves, easy or pro handling, graphics, 30 or 60 pictures a second, a meter for them and sounds are in Settings. The game finds out how fine a picture the phone can draw at that speed and keeps to it.

## Free drive

The city has no race and no rules. Take the sports car or the formula car, choose the sky and how much traffic there is. The other cars keep their lane, stop at red lights and stop signs, and slide away when they are hit. People walk on the pavements and step aside in time. Slides give points, points give credits. RESET puts the car back into the nearest lane.

Only what is near is drawn in full: the city consists of 77 pieces, houses further away become plain boxes with the same pictures, and lamps, trees, standing cars and traffic are drawn many at once. The city is worked out by `Tools/plan.py` and `Tools/city.py`; change the numbers there for another one.

## How the car works

Nothing is faked with animation: Unity's `Rigidbody` carries the car, and 100 times a second `CarSim` works out what the ground, the engine and the air do to it.

- **Tyres:** Pacejka's Magic Formula for each wheel, with load, slip angle, slip ratio and relaxation, from the library Pacejka Physics. Kerbs, paint and rain have less grip.
- **Suspension:** spring, bump and rebound damping, anti-roll bars and the spring of the tyre itself.
- **Drive:** torque curve up to 13,200 rpm, eight gears, clutch, limited slip, electric motor with a battery that fills up under braking.
- **Air:** downforce and drag with speed, slipstream, a flap that opens.
- **EASY handling (the default):** `EasyDrive` works out what the tyres do to the side for the player's car. On the circuit the wheel says how fast the car goes to the side of the road, and the road itself is followed; in the city it says how fast the car turns. The nose turns first, the car follows, it never spins, and a wall turns it along instead of stopping it. Gas and brake stay with the player: too fast for a bend means wide.
- **REAL and PRO handling:** all forces from the tyre model. `WheelHelp` turns the wheel on the screen into a way across the road (REAL), or nothing helps (PRO). To choose in SETTINGS.
- **Others:** the rivals sit in the same car with the full tyre model and only have steering, gas and brake.

Weight, springs, grip and power stand in `Assets/ApexDrive/Scripts/Core/CarSpec.cs`.

## What is where

| Folder | |
|---|---|
| `Assets/ApexDrive/Scripts/Core` | circuit, car physics, computer drivers; plain C# without Unity |
| `Assets/ApexDrive/Scripts` | the game: world, cars, race, sounds, screens |
| `Assets/ApexDrive/Shaders` | light, paint, road, sea, sky, film look |
| `Assets/ApexDrive/World`, `Textures`, `Audio` | shapes, pictures, sounds |
| `Assets/ApexDrive/Editor` | import rules, builder of the scene, what GitHub runs |
| `Packages/com.parozudev.pacejkaphysics`, `Packages/com.atgsimulator.vehiclenoisesynthesizer` | the two libraries, with their licences |
| `Tools` | Python scripts that made the circuit and the world |

The game that was here before is on the branch `backup-shatter-pulse`.

## Credits

Libraries:

- [Pacejka Physics](https://github.com/parozu/Pacejka-Physics) by Pablo Rodríguez Zuriaga (parozu), MIT licence
- [Vehicle Noise Synthesizer](https://github.com/ATG-Simulator/VehicleNoiseSynthesizer) by ATG Simulator, MIT licence

These have to be named wherever the game is published:

- "2021 Redbull RB16B" by [Dave Love SketchFab](https://sketchfab.com/Tyler_Dave), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: fewer triangles, own liveries without the original names and logos, parts that nobody sees left out, a driver added.
- The road car: "Car Concept" by Eric Chadwick, copyright 2024 Darmstadt Graphics Group GmbH, from the [glTF sample assets](https://github.com/KhronosGroup/glTF-Sample-Assets), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: far fewer triangles, no interior, no logos, own colours, shade worked into its corners.
- The traffic: "Rally Cars Low Poly" by [Kayque Rotondo (kayquer)](https://github.com/kayquer), CC0. Changed: one picture for all cars, own paints, light versions for far away.
- People: the mannequins and their steps of the "Universal Animation Library" 1 and 2 by [Quaternius](https://quaternius.com), CC0. Changed: far fewer triangles, clothes, hair, frozen in steps.
- House fronts of the city: rendered from pieces of the "Downtown City MegaKit" by [Quaternius](https://quaternius.com/packs/downtowncitymegakit.html), CC0.
- The rivals: "F1 2022 concept car" by [The 3D Dude](https://sketchfab.com/The_3D_Dude), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: three light models, wheels, driver and lamps added, own paint with invented team names.
- Stacks of tyres: "Race Track Assets Pack" by [Cherk](https://sketchfab.com/alex20010804), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: rendered into the trackside picture.
- Leaves of trees, bushes and grass by [LOLIPOP](https://sketchfab.com/lolipop_1707), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: single twigs put together to new plants and rendered into one picture.
- The rival that goes by, and the colour of the engine: "Formula 1 Whoosh Zip Flyby 6" by [Geoff-Bremner-Audio](https://freesound.org/s/745819/), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: cut, filtered, played at three speeds.
- The engine is sent through exhaust recordings from [engine-sim](https://github.com/ange-yaghi/engine-sim), copyright 2022 AngeTheGreat (Ange Yaghi), MIT licence.
- Letters: Barlow Condensed by Jeremy Tribby, SIL Open Font License 1.1 (`Assets/ApexDrive/Fonts/OFL.txt`).

Free to use without a credit (CC0), with thanks: photo textures and sky colours by [Poly Haven](https://polyhaven.com), [ambientCG](https://ambientcg.com) and rubberduck (OpenGameArt), height maps by ambientCG and Chris J. Mitchell, sounds by authors of Freesound and OpenGameArt and by [Kenney](https://kenney.nl).

All names on boards, cars and buildings are invented. The game has no connection with Formula 1, its teams or its sponsors.
