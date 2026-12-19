# Snowflake Studio

Snowflake Studio designs a symmetrical snowflake and writes it out as a binary STL you can 3D print. The plan view on the left fills the window with the pattern and updates as you change the shape. Major diameter and thickness are export settings in millimeters. They set the printed size and do not resize the preview. The other controls describe the shape as fractions of the radius, so the exported part scales without a redesign. The one exception is **Smallest feature**: it is in millimeters, so a flake printed very small keeps fewer, sturdier branches, and the preview shows exactly that.

There are two ways to make a flake, one per tab at the top of the control panel:

- **Construct** lays the flake out from arms, branches, twigs, and plates. It is quick to steer and always tidy.
- **Grow** simulates water vapor freezing onto a seed crystal in a cloud, cell by cell, and prints whatever grows. You set the air the crystal falls through rather than its shape, so the results are more varied and look like flakes photographed in nature: plates, sectored plates, ferns, and plates that sprouted arms when the air turned wetter. See [Growing a crystal](#growing-a-crystal).

Each tab keeps its own design. Randomize, Reset, Save, and Export act on the tab in front.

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
- **Save design…** (Ctrl+S) writes every value of the tab in front, including diameter, thickness, and seed, to a `.snowflake` file. **Load design…** (Ctrl+O) restores them and switches to the tab that made the file. Locks are not part of a design and stay as they are. The file is small, readable JSON; values it leaves out keep their defaults and out-of-range values are clamped. Constructed designs are written as version 1, exactly as before, so older copies of the app still open them. Grown designs are version 2, carry `"method": "grow"`, and store each of the three airs.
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

## Growing a crystal

The Grow tab runs the snow crystal model of Gravner and Griffeath (*Modeling snow crystal growth II*, Physical Review E 79, 2009) on a hexagonal grid. Each cell holds water vapor, a thin quasi-liquid surface layer, and ice. Every step, vapor diffuses between neighbors, some of it settles on the crystal's surface, and a surface cell freezes onto the crystal once it has gathered enough. Tips poke out into fresher air and gather vapor faster than faces do, which is what makes arms branch; a high freezing threshold at tips holds them back and grows flat plates instead. The crystal grows until it reaches 90% of the grid, in anything from a few hundred steps for wet branching air to tens of thousands for slow plate air, and the preview shows it spreading as it grows.

Only one twelfth of the grid is simulated and the rest is mirrored, so the crystal is always symmetrical, just as Construct's flakes are.

The grown cells are traced into an exact outline and made printable at the export size: parts thinner than **Smallest feature** are thickened, gaps narrower than it are closed, holes narrower than twice it are filled, and any loose fragment is dropped. The preview shows the printable outline, and export extrudes that same outline.

| Control | What it does |
| --- | --- |
| Major diameter, Thickness, Smallest feature | Print size and printer limits, as in Construct. Changing them does not regrow the crystal. |
| Humidity (ρ) | Vapor in the first air. Wetter air grows faster and branches more. |
| Faceting (β) | How much vapor a tip needs before it freezes. Above the *plate line* the crystal grows as a flat hexagonal plate; below it, the corners race ahead as arms, broad just under the line and fine ferns well under it. The line rises with humidity and falls as surface melting rises: at surface melting 0.05 it is about 0.68 + 1.73 × humidity. |
| Air changes | 0, 1, or 2. A real flake falls through layers of different air, and each leaves its mark. The crystal starts in the first air and may move into a second, then a third. |
| Change span | How gradually each change happens. Small values leave a crisp boundary between two forms. |
| Second air, Third air: Arrives at, Humidity, Faceting | When each air arrives (0 = at once, 1 = at the end) and what it is like. A plate air late in growth puts plate tips on the arms; a branching air after a plate center sprouts arms. Rows of an air the crystal never reaches dim. |
| Notch fill (α), Notch dryness (θ) | How readily a notch between two frozen sides fills in. They decide whether arms grow solid or ridged. |
| Freezing (κ) | Share of arriving vapor that turns straight to ice. High values slow and can stall growth, especially with strong surface melting. |
| Surface melting (μ), Ice melting (γ) | Evaporation back into the air. Higher surface melting gives crisper, finer arms and slows growth; under about 0.04 most crystals grow as fat stars or plain plates. |
| Detail | Grid radius in cells. More cells grow a finer, more intricate crystal and take longer; fewer grow a bolder, simpler one. |
| Noise (σ), Seed | Random flicker in the vapor, which makes side branches irregular. The seed matters only while noise is above zero. |

The surface rates span orders of magnitude, so their sliders are logarithmic.

**Randomize** composes a history rather than drawing each value on its own. It picks how many times the air changes (none for one in five crystals, once or twice otherwise), then whether each air grows a plate or branches, mostly alternating the way real flakes do: plate centers that sprout arms, arms that end in plate tips, arms with a plate band partway out, stellar plates whose arms turn to ferns. Each air's faceting is then placed relative to the plate line for its own humidity and the drawn surface melting, so each air grows the form it was picked for. A plate air comes first only briefly and last only near the end, because a long plate air fills everything in to a plain hexagon. Detail varies too, from bold 60-cell crystals to intricate 130-cell ones; lock it to keep one level of detail.

These rules were tuned by mapping the model over humidity and faceting at several surface rates, then growing and measuring several hundred random crystals: none stall, about 1–2% fill in to a plain hexagon, and the printed fill spreads from lace-like ferns to solid stellar plates. A typical crystal grows in under a second.

If the caption says the crystal stopped early, the air was too dry or the melting too strong for it to reach the edge. Raise humidity or lower freezing and melting.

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

## Project layout

```
SnowflakeStudio.slnx
src/Snowflake.Geometry/     Pattern, mesh, and STL writer. No UI.
src/Snowflake.Geometry/Growth/   Crystal growth simulation and its printable outline.
src/SnowflakeStudio/        WPF window, sliders, and plan view.
tests/Snowflake.Geometry.Tests/
```

## Tests

```bash
dotnet test
```

The tests cover closed meshes, the printed diameter and thickness, rotational and mirror symmetry, seed stability, the STL header, saved designs, and that the exported top face covers exactly the shapes the preview draws. Randomized flakes at 40, 80, and 150 mm are checked to be one connected piece with no bar thinner than the smallest feature and no hole too small to print. Grown crystals are checked for lattice bookkeeping, repeatable growth, exact mirror symmetry, the order of the air changes, a spread of random forms with no stalls, printable random crystals, a watertight STL at the requested size, and saving and opening in the Grow tab.
