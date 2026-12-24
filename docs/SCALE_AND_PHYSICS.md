# Scale and physics (third round)

Decisions that hold for the whole project. Change numbers here first, then in the data files.

## Scale
* 1 cell = 8 m (paths, fog, footprints). The ground is measured every 4 m (`GameMap.Step`).
* Maps: small 448, medium 640, large 896 cells = 3.6 / 5.1 / 7.2 km. Bases are about 3.5 / 5.4 / 8 km apart.
* Level ground of a base: radius 340 m. A city block is 80 m, a street 16 m, a house lot 16 m.
* Ground speeds are real road speeds: tanks 60-70 km/h, wheels 80-100 km/h. Soldiers ride lorries on long marches.
* Ground weapons reach about 2.2 times as far as before, radars and air defence 4-7 times.

## Aircraft (`FlightModel.cs`, data in `units/jets.json` -> `flight`)
* SI units. Air density 1.225 kg/m3 near the ground, sound 340 m/s, g = 9.81.
* Point mass with bank and load factor: lift = n*m*g, drag = q*S*(cd0(Mach) + k*cl^2), thrust dry / with afterburner.
* n is limited by the airframe and by the lift the wing can give at this speed (stall, corner speed).
* Nothing with wings can stop in the air: patrols, waiting and attack runs are circles and straight runs.
* Take-off and landing need the runway: 48 cells = 384 m. Heavy bombers use rocket assistance, landings use a brake parachute.

## Weapons
* Bombs keep the speed of the aircraft and fall with gravity and air drag; they are released by computing the fall.
* Shells and rockets fly real parabolas, guided missiles accelerate, coast and turn with a limited load factor.
