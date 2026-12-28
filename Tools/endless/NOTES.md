# Endless road: where the work stands (28 December 2026)

A third mode next to RACE and TIME ATTACK: a highway that never ends, with everyday traffic to overtake. Near misses give points and
fill BOOST, three lives, record distance. This reading of "endless road" was chosen by Claude; Nitesh has not confirmed it.

**The game cannot start this mode yet, and the branch does not compile in Unity as it is:** `World/EndlessWorld.cs` uses materials that
`GameAssets.cs` does not have yet (`marks, ground, highway, plants, sea, tunnel`).

## Done
- `Core/EndlessRoad.cs` (line of the road, laid into a ring `Circuit` of 1600 rows), `EndlessLand.cs` + `EndlessSide.cs` (`Stretch`: 128 m with
  land, walls, signs, houses, plants, tunnel), `EndlessShapes.cs`, `EndlessLane.cs` (map of the lanes for the shaders).
- `Core/Traffic.cs` (vehicles, lanes, knocks, near misses), `Core/EndlessScore.cs` (points, chain, lives, credits).
- `World/Traffic.apx`, `Textures/traffic.jpg`, `Textures/highway*.{jpg,png}`, made by `vehicles.py` and `pictures.py`
  (`vehicles.py` needs the font package `fonts-noto-core` for the Hindi letters; Noto Sans Devanagari, OFL, not credited in the README yet).
- Changed: `Circuit.cs` (ring, `Put`, `Pace`, `Age`), `ArcadeDrive.cs` (pace worked out anew when `Age` changes).

## Checked, before the last commit
- `drive/` (`dotnet build -c Release -o out`, then `dotnet out/er.dll Line Map Far Knocks Traf`): 60 roads of 60 km each, knocks, and about three
  hours of simulated driving in traffic passed.
- Offline pictures with `see.py` of the land and all vehicles by day, at sunset and at night.

## Written last, never compiled or run
- `World/EndlessWorld.cs`, `WorldLight.Own` / `Show(track, own)`, palms with real leaves (`Stretch.palms`), lamp places and `born` in `Traffic.cs`.
- `drive/er.csproj` has new relative paths since it was copied here.

## Not tested at all
- `dotnet test Server/Tests` after the changes to `Circuit.cs` and `ArcadeDrive.cs`; any Unity build; a phone.
- In the pictures, after the last fixes: sign at the tunnel, foot of the tunnel arch, grass on the ridge.

## Still to write
1. `GameAssets.cs`, `Editor/Builder.cs`, `Editor/ImportRules.cs`: the materials above (Highway = shader Side with `highway`, `highway_n`), Traffic
   (shader Racer, `_Skin` = `traffic`, keyword `APEX_SKIN`), the meshes of `Traffic.apx`, a photo `map_endless`.
2. `World/TrafficView.cs`: 40 objects used again and again, interpolated between fixed steps, brake lamps, wheels, shadows, light of the lamps at night.
3. `Race/Endless.cs` and small hooks in `Game.cs`: `Mode.Endless`, rolling start near row 230 (`EndlessWorld.Begin`, `Fill`, `Follow`, `Try`), distance as a
   double, `Traffic.Step` in `FixedUpdate`, crash, ghost while `safe`, putting back, end at 0 lives, sky that changes in tunnels. `Show(track)` must bring
   the circuit back. The start gantry is at row 40 (`EndlessSide.cs`) and has to move to the start.
4. `Quality.Reach` has to set `EndlessWorld.reach` too.
5. Home: a card ENDLESS ROAD with a NEW badge (free place at the lower left: x 390, y 112, 214 x 136), its own set-up page, HUD and result page;
   new fields in `Save` for records and choices.
6. Horns, a command for `Editor/CI.cs`, a run in Unity with pictures and an APK, README, pull request.

Endless must not go into `Tracks.All`: its order is the number in saves and online races.
