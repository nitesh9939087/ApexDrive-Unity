# Endless road

A mode next to RACE and TIME ATTACK: a highway that never ends, with everyday traffic. Points for metres, for overtaking and for passing closely,
three lives, a record distance.

## Where things are
- `Core/EndlessRoad.cs` lays the line of the road ahead of the car into a ring `Circuit` of 1600 rows (3200 m), so car, camera and traffic drive on it
  as on any circuit. `EndlessLand.cs`, `EndlessSide.cs` and `EndlessShapes.cs` make the shapes of 128 m (`Stretch`) on another thread, `EndlessLane.cs` the map of the lanes
  for the shaders. `World/EndlessWorld.cs` hands them to the graphics chip a little in each picture.
- `Core/Traffic.cs`: vehicles, lanes, knocks, close passes, the horn. The rule that keeps the road open: each half of the road (two lanes) has at most one vehicle in any stretch of `Apart` metres; of two that come side by side the one behind waits. `much` (0 to 1, with the metres and the pace of the player) makes `Gap` and `Apart` smaller. New ones come over all lanes of a side in turn (`Spawn(side, ...)`), `Fill` puts somebody into a long empty stretch beyond `Far`, and `even` lets heaps come apart. After a crash `Clear` takes wrecks away. `World/TrafficView.cs` shows them: 60 bodies that are dressed again and again.
- `Core/EndlessNeon.cs` + `Shaders/Neon.shader`: all neon. A tube is two triangles that turn to the eye; gates (`Arches`), names and upright signs on houses, roof edges, frames of the boards. One material, the tenth kind of shape of a `Stretch`.
- `Core/RoadArchitect.cs`: lamps, signs and cross sections of Road Architect, written by `roadarchitect.py` (reads the FBX with `fbx.py`; its pictures are in `roadarchitect/`). `pictures.py` puts the pictures into `highway.jpg`.
- Boards: `EndlessSide.BoardRow` says where, so that no lamp, gate, bridge, tree or sign hides one; the posts stand behind the board.
- Everyday vehicles: `carstudio/` runs Car Studio without Unity (`Shim.cs`) and writes `cars.bin.gz`; `vehicles.py everyday` makes three shapes of each (near, middle, far) and puts them into `Traffic.apx`. Needs the package `fast-simplification`.
- `Core/EndlessMissions.cs`: the missions; `drive/Tasks.cs` tests them.
- `Core/EndlessScore.cs`: points, chain, lives, credits. `Race/Endless.cs`: the ride itself. `UI/RideHud.cs` and `UI/RidePages.cs`: screen and pages.
- `World/Traffic.apx`, `Textures/traffic.jpg`, `Textures/highway*`: made by `vehicles.py` and `pictures.py` (`vehicles.py` needs the font package `fonts-noto-core`
  for the Hindi letters). `Audio/*horn*`: made by `Tools/audio/horns.py`. `Textures/map_endless.jpg`: a picture of `see.py`.

## Look at it without Unity
- `see.py` draws a place of the road (first line of the file), `drive/` drives without pictures: `dotnet build -c Release drive -o /tmp/er`, then
  `dotnet /tmp/er/er.dll Line Map Far Knocks Traf Held Tasks`. `Held` measures how long one sits behind others, how often the whole own side is closed (all lanes taken within one car's length and 7 m) and how full the road is early and late: with new numbers in `Traffic.Gap`, `Spawn` or `Drive` look there first. `PACE=11` (m/s) drives slowly.
- In Unity: `ride ...` in `ci/pictures.txt`, see `Editor/EndlessTest.cs`.

Endless must not go into `Tracks.All`: its order is the number in saves and online races.
