# Snowflake Studio

Snowflake Studio designs a symmetrical snowflake and writes it out as a binary STL you can 3D print. The plan view on the left fills the window with the pattern and updates as you change the shape. Major diameter and thickness are export settings in millimeters. They set the printed size and do not resize the preview. The other controls describe the shape as fractions of the radius, so the exported part scales without a redesign. The one exception is **Smallest feature**: it is in millimeters, so a flake printed very small keeps fewer, sturdier branches, and the preview shows exactly that.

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
- **Randomize** picks a new seed and a new shape. Ctrl+R does the same thing. The lock at the end of a row keeps that value. Diameter, thickness, and smallest feature start locked, because they describe your print and your printer rather than the pattern. Unlock one if Randomize should change it. A lock does not stop you from editing the value yourself.
- **Shuffle**, next to the seed, changes only the seed. It does nothing while the seed is locked. The pattern changes when **Variation** is above zero.
- **Reset** restores every value, including the seed, to its default. Locks stay as you set them.
- **Save design…** (Ctrl+S) writes every value, including diameter, thickness, and seed, to a `.snowflake` file. **Load design…** (Ctrl+O) restores them. Locks are not part of a design and stay as they are. The file is small, readable JSON; values it leaves out keep their defaults and out-of-range values are clamped.
- **Export STL…** (Ctrl+E) asks for a file name and writes a binary STL using the diameter and thickness currently on the sliders.

If the window is short, the control list scrolls. Export stays pinned at the bottom.

### What each control does

| Control | Meaning |
| --- | --- |
| Major diameter | Export only. Printed tip-to-tip size in millimeters. Side branches stay inside that circle, so they cannot make the part larger. The preview does not resize. |
| Thickness | Export only. Printed height in millimeters, the Z size of the STL. The preview stays a flat plan view. |
| Smallest feature | The narrowest bar and the narrowest gap your printer makes cleanly, in millimeters; about twice the nozzle width works well. No bar is thinner and no gap is narrower at the export diameter, and enclosed holes too small to print are filled. Because it is measured in millimeters, a small diameter or a large value gives a simpler flake, and the preview shows that. |
| Hub size | The hexagonal plate at the center, as a fraction of the radius. |
| Arm width | Width of the arm where it leaves the hub, as a fraction of the radius. |
| Arm taper | How much the arm narrows toward its tip. Segments never get wider going outward. |
| Detail | 1 is side branches only. 2 sprouts twigs from the joints on those branches. 3 sprouts another row from the twig joints. |
| Branches per side | How many side branches grow from each side of an arm, one pair per joint. 0 leaves bare arms. |
| Branch length | How far the longest branches reach, as a fraction of the radius. Branches are longest a little inside the middle of the arm and shorter near the hub and the tip, as on real stellar crystals. A branch stops early when it would crowd another one or leave the circle. |
| Branch width | Width of a branch where it leaves the arm, as a fraction of the radius. |
| Branch taper | How much a branch narrows toward its tip. |
| Twig scale | Length of a twig relative to the branch it grows from. Used at detail 2 and 3. |
| Center plate | A second hexagonal plate over the hub, turned 30° so a point sits on each arm. 0 turns it off. |
| Lace | How often a branch that reaches halfway to the next arm fuses with its mirror image there instead of stopping short. Fused branches form chevrons and rings and make the print sturdier; 0 leaves every branch free. |
| Variation | How far the seed may nudge each segment's length and width on its own. 0 makes every arm a clean copy and ignores the seed. |
| Seed | The random stream for that nudge. The same seed and the same slider values rebuild the same flake. |

The line under the buttons gives the narrowest bar in millimeters and the smallest gap. Each bar is an elongated hexagon, and a branch is a few of those bars joined end to end. Twigs leave from the joints, at 60°. Under about 0.6 mm, a 0.4 mm nozzle will struggle. Thickness under 0.8 mm is easy to snap.

There are always six arms and every branch leaves its parent at 60°, as in real snow crystals. Neither one is a slider.

Branch controls dim when they would have no effect (no branches, or twigs while detail is 1).

## Export and print

The STL is binary, in millimeters. The 80-byte header records the diameter, thickness, and seed, and it does not start with the word `solid` (that prefix makes some tools misread a binary file as ASCII).

Suggested file names look like `snowflake_80mm_3mm_seed428071.stl`.

In PrusaSlicer, Cura, OrcaSlicer, or Bambu Studio:

1. Import the STL.
2. Confirm the unit is millimeters. If the slicer assumes inches, the part will look tiny.
3. Lay it flat if it did not import that way. The flake is modeled in the XY plane.
4. A brim helps when the arms are thin. The shape does not need support; it is a solid plate, not a hollow shell.

The mesh is a closed solid. `dotnet test` checks that the default flake, the extreme slider combinations, and a set of randomized patterns are watertight and match the requested diameter and thickness.

## How the shape is built

The generator follows how a stellar dendrite snow crystal grows, and Randomize ranges were tuned by generating several hundred flakes and measuring them (fill, smallest bar, gaps, holes, connected pieces) as well as looking at them.

- **One twelfth is grown, the rest is copied.** Only the 30° wedge between an arm and the midline to the next arm is grown. It is mirrored across the arm and rotated six times, so the flake is always perfectly symmetrical, even when Variation is high.
- **Branches leave at 60°**, so each one runs parallel to the neighboring arm, and twigs leave branches at 60° the same way. A branch that starts a distance *d* out along the arm meets the midline after exactly *d*; that is why the outer branches can be long and the inner ones stay short.
- **Big pieces claim room first.** The arm and hub go down first, then every branch, then twigs, then twigs of twigs. Each new bar grows only until it would come within one gap of something already placed, or of that thing's mirror image across the arm or the midline. The gap is at least the smallest feature and grows with bar width, so wide bars get proportionally wide spaces.
- **No near misses.** A bar heading for the midline either reaches it exactly and fuses with its mirror twin (Lace decides how often), or stops at least two gaps short. Two tips almost touching looks like a mistake and prints as a blob, so it never happens.
- **Widths only go down**: hub, then arm, then branch, then twig, and each bar is no wider than the one feeding it. Any enclosed hole too narrow to print is filled.
- **Arm tips define the major diameter.** The arm is sized so its tip touches the unit circle, which export maps to that diameter; nothing else may leave the circle.

Every bar and plate is then merged into one outline with Clipper2, which works on an exact integer grid. The preview draws that outline, and export triangulates and extrudes the same outline, so the STL matches the preview exactly. (Tessellating the overlapping bars directly in floating point dropped and duplicated slivers where bars met.)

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

The tests cover closed meshes, the printed diameter and thickness, rotational and mirror symmetry, seed stability, the STL header, saved designs, and that the exported top face covers exactly the shapes the preview draws. Randomized flakes at 40, 80, and 150 mm are checked to be one connected piece with no bar thinner than the smallest feature and no hole too small to print.
