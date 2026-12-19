# Snowflake Studio

Snowflake Studio designs a symmetrical snowflake and writes it out as a binary STL you can 3D print. The plan view on the left fills the window with the pattern and updates as you change the shape. Major diameter and thickness are export settings in millimeters. They set the printed size and do not resize the preview. The other controls describe the shape as fractions of the radius, so the exported part scales without a redesign.

The flake is a solid extrusion of the white region in the preview. It lies flat on the build plate: centered on X and Y, with its base on Z = 0.

## Requirements

- Windows 10 or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

The app is WPF, so it is Windows-only. Check the SDK with:

```bash
dotnet --version
```

You want a `10.x` SDK. No other libraries have to be installed by hand; `dotnet restore` pulls in [Clipper2](https://www.nuget.org/packages/Clipper2) for the outline and mesh.

## Run it

From the repository root:

```bash
dotnet run --project src/SnowflakeStudio
```

That restores packages, builds, and opens the window. To build without launching:

```bash
dotnet build SnowflakeStudio.slnx
```

Open `SnowflakeStudio.slnx` in Visual Studio, Rider, or VS Code with the C# Dev Kit, and run the **SnowflakeStudio** project, if you would rather use an IDE. The solution uses the XML solution format (`slnx`) that ships with the .NET 10 SDK.

A framework-dependent publish, for a machine that already has the .NET 10 desktop runtime:

```bash
dotnet publish src/SnowflakeStudio -c Release -o dist
dist\SnowflakeStudio.exe
```

## Use the window

The left side is the plan view. The flake is fitted to the pane, so you can see the pattern clearly. Changing major diameter or thickness does not resize it. Those two values are applied only when you export.

The right side is the control panel.

- Drag a slider. The preview updates while the thumb is moving.
- Type a number in the box beside a slider, then press Enter or click elsewhere to apply it. Escape puts the previous value back. Values are clamped to the slider's range. Use a decimal point (`.`), not a comma.
- Point at a slider and scroll to nudge it. Hold Shift to take a larger step.
- **Randomize** picks a new seed and a new shape. Ctrl+R does the same thing. The lock at the end of a row keeps that value. Diameter and thickness start locked. Unlock one if Randomize should change it. A lock does not stop you from editing the value yourself. Symmetry stays at 6 and every branch leaves its parent at 60°.
- **Shuffle**, next to the seed, changes only the seed. It does nothing while the seed is locked. The pattern changes when **Variation** is above zero.
- **Reset** restores every value, including the seed, to its default. Locks stay as you set them.
- **Export STL…** (Ctrl+E) asks for a file name and writes a binary STL using the diameter and thickness currently on the sliders.

If the window is short, the control list scrolls. Export stays pinned at the bottom.

### What each control does

| Control | Meaning |
| --- | --- |
| Major diameter | Export only. Printed tip-to-tip size in millimeters. Side branches stay inside that circle, so they cannot make the part larger. The preview does not resize. |
| Thickness | Export only. Printed height in millimeters, the Z size of the STL. The preview stays a flat plan view. |
| Hub size | Center plate, as a fraction of the radius. Its points lie on the six arm centerlines. |
| Arm width | Nominal width of a main-arm segment, as a fraction of the radius. |
| Arm taper | Biases later arm segments narrower. Each segment still picks its own width. |
| Detail | 1 is side branches only. 2 sprouts twigs from the joints on those branches. 3 sprouts another row from the twig joints. |
| Branches per side | How many side branches grow from each side of an arm, one pair per joint. 0 leaves bare arms. |
| Branch length | How far those branches reach before they are trimmed to the major diameter. The reach is split into segments whose lengths are chosen separately. |
| Branch width | Nominal width of a branch segment, as a fraction of the radius. The next segment does not inherit it. |
| Branch taper | Biases later segments of a branch narrower. |
| Twig scale | Length of a twig relative to the branch it grows from. Used at detail 2 and 3. |
| Crystals | Hexagonal plates on the center and along the arms. The center plate is turned so a point sits on each arm. 0 turns the plates off. |
| Variation | How far the seed may nudge each segment's length and width on its own. 0 makes every arm a clean copy and ignores the seed. |
| Seed | The random stream for that nudge. The same seed and the same slider values rebuild the same flake. |

The line under the buttons estimates the narrowest bar in millimeters. Each bar is an elongated hexagonal bar, and a branch is several of those bars joined end to end. Twigs leave from the joints, at 60°. Under about 0.6 mm, a 0.4 mm nozzle will struggle. Thickness under 0.8 mm is easy to snap.

There are always six arms. Branch angle is always 60°. Neither one is a slider.

Branch controls dim when they would have no effect (no branches, or twigs while detail is 1).

## Export and print

The STL is binary, in millimeters. The 80-byte header records the diameter, thickness, and seed, and it does not start with the word `solid` (that prefix makes some tools misread a binary file as ASCII).

Suggested file names look like `snowflake_80mm_3mm_seed48291.stl`.

In PrusaSlicer, Cura, OrcaSlicer, or Bambu Studio:

1. Import the STL.
2. Confirm the unit is millimeters. If the slicer assumes inches, the part will look tiny.
3. Lay it flat if it did not import that way. The flake is modeled in the XY plane.
4. A brim helps when the arms are thin. The shape does not need support; it is a solid plate, not a hollow shell.

The mesh is a closed solid. `dotnet test` checks that the default flake, the extreme slider combinations, and a set of randomized patterns are watertight and match the requested diameter and thickness.

## How the shape is built

One arm is drawn, mirrored across its spine, then rotated around the center. Variation is applied before that copy, so the flake stays symmetrical even when the seed is busy. Arm tips define the major diameter: the pattern is scaled so the farthest point sits on the unit circle, which export maps to that diameter.

Every bar and plate is then merged into one outline with Clipper2, which works on an exact integer grid. The preview draws that outline, and export triangulates and extrudes the same outline, so the STL matches the preview exactly. (Tessellating the overlapping bars directly in floating point dropped and duplicated slivers where bars met.)

## Project layout

```
SnowflakeStudio.slnx
src/Snowflake.Geometry/     Pattern, mesh, and STL writer. No UI.
src/SnowflakeStudio/        WPF window, sliders, and plan view.
tests/Snowflake.Geometry.Tests/
```

## Tests

```bash
dotnet test
```

The tests cover closed meshes, the printed diameter and thickness, rotational symmetry, seed stability, the STL header, and that the exported top face covers exactly the shapes the preview draws.
