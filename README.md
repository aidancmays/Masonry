# Masonry

Seeded procedural levels built from modular pieces. You make the pieces as prefabs, mark where they connect,
and Masonry snaps them together. The same piece set and seed always give the same layout on every machine,
so a multiplayer game only has to share one integer.

## Install

```json
"com.aidancmays.masonry": "https://github.com/aidancmays/Masonry.git#v0.8.0"
```

No dependencies besides Unity 6.3.

## Concepts

| Thing | What it is |
|---|---|
| `Piece` | Component on the root of a piece prefab. Holds the piece's **bounds** (local box it occupies; pieces never overlap). |
| `Socket` | Component on a child of a piece: a connection point. Sits on a side of the bounds, **blue axis pointing out**, up axis up. |
| `SocketType` | Asset (Create > Masonry > Socket Type). Sockets join when their types match or one lists the other in *Connects To*. |
| `PieceTag` | Asset (Create > Masonry > Piece Tag). A kind of piece (Objective, Puzzle, Combat...). A piece can carry several. |
| `ModuleType` | Asset (Create > Masonry > Module Type). What kind of space a piece is (Graveyard, Mausoleum...), with a priority. |
| `BoundaryStyle` | Asset (Create > Masonry > Boundary Style). A kind of edge: Fence, Wall, Hedge... |
| `Boundary` | Component on one stretch of a piece's edge holding the art for each style; the layout decides which one shows. |
| `LevelLink` | Component on a piece that leads into another level built from another Piece Set (stairs down to a crypt). |
| `LevelPlan` | Builds a set and every level its links reach, as data (`LayoutBuilder` uses it). |
| `PieceSet` | Asset (Create > Masonry > Piece Set). The rules for one kind of level: pieces with role, weight, min/max count and min depth; tag rules; layout size. |
| `LayoutBuilder` | Component in the scene. `Build(seed)` instantiates the layout under its transform. |
| `LayoutGenerator` | The pure algorithm behind it. Works on plain data, so it runs in tests or on a server without instantiating anything. |

## Workbench

**Window > Masonry > Workbench** (or *Open in Workbench* on a Piece Set). Rules on the left, a page of seeds drawn as
top-down maps on the right, redrawn whenever a rule changes. Colours: start, required pieces, each tag, caps, and red
dots for sockets left open. Hover a map for piece names; click to select (counts per piece and tag); double-click or
*Build in Scene* to build that seed in the scene (on the scene's builder for this set, or a temporary preview that is
never saved). *Run N Seeds* gives the share of seeds that meet every rule, piece and tag counts, and timing.

## Making a piece

1. Model the piece upright. Pieces only ever turn about Y. A shared grid (for example 12 m cells) keeps pieces of
   different sizes lining up and lets loops close, but it is not required.
2. Add `Piece` to the prefab root. Use **Fit To Renderers** or **Edit Bounds** to set the box. The box is what
   other pieces may not overlap, so leave out overhangs you are happy to have overlap.
3. On a grid, open *Grid Footprint*: set the cell size, the footprint in cells (1x1, 1x2, 2x2...) and press
   **Set Bounds**, then click the cells around the footprint to add or remove sockets (they face outward, with the
   *New Socket Type*). Off the grid, click **Add Socket** for each opening, move it to the middle of the opening on the edge of the bounds and turn
   it so its blue arrow points out. Give it a Socket Type.
4. Optional: in the socket's *When Joined* / *When Open* lists, add objects to switch on in each case. A gate or
   wall in *When Open* seals openings that ended up with nothing attached.
5. Give it *Tags* if a tag rule should count it (an objective, a shop, a boss room...).
6. The Piece inspector warns about tilted sockets, sockets off the bounds, sockets facing inward and duplicates.

## Making a piece set

Add each prefab to a Piece Set and choose its role:

- **Start**: the first piece, placed at the builder's origin (for example the entrance with spawn points).
- **Normal**: grows the layout until the piece count (*Min/Max Pieces*) is reached.
- **Cap**: used only at the end, to close sockets still open (dead ends, alcoves).
- **Arrival**: placed only where another level links into this one (the foot of a stair). Never the start of the
  level on its own, so a set can be both a level of its own (with a Start piece) and a level reached from above.

*Weight* is the relative chance among the pieces that fit. *Min Count* forces a piece to appear (layouts that miss it
are retried with the next seeded try). *Max Count* limits it (0 = no limit). *Min Depth* keeps it at least that many
steps from the start piece, so an exit can be kept far from the entrance. A required piece may have weight 0: it is
then only placed when the budget runs low, which tends to put it near the end of a branch.

### Spacing, depth steps and dead ends

- **Spacing rules** keep every piece carrying any of a rule's tags a number of steps from every other: e.g.
  Entrance, Objective and Exit at least 3 apart, so key tiles are never stacked together. Loops that would break
  it are left unjoined.
- A tag rule's **Step** makes pieces with that tag sit at least that many steps deeper or shallower than each other,
  so each objective is further into the level than the last.
- The **Dead Ends** rule: any dead end whose corridor (back to the nearest junction or start) is at least *Min
  Length* pieces long must end in a piece with one of the *Must End In* tags (objective, reward, hazard, exit...).
  Caps with those tags are preferred there; layouts that still break it are retried. `Layout.DeadEnds` lists every
  dead end; the Workbench circles empty long ones in red.

### Conditions and build flags

A build can be given flags: plain words such as `exit-gate` or `floor-3` (`builder.Build(seed, flags)`). An entry's
*Only If* condition lists the flags it needs, comma separated, with `!flag` for "only without". So one Piece Set
can carry several exits and let the game pick one per floor. Every build also has `main` (the level the build
starts from) or `linked` (a level reached through a Level Link): a crypt's exit can say `main` so it only appears
when the crypt is the floor itself, not when it sits under a graveyard. All machines must pass the same flags.
The Workbench has a *Flags* box to preview them.

### Tag rules

Tag rules count every piece with a tag, whichever piece it is. *Min* and *Max* equal give an exact number: "3
Objectives" can be any mix of puzzle rooms and combat arenas tagged Objective. *Depth* keeps them away from the
start; *Spacing* is the fewest steps between two of them (also checked when a loop closes). Owed pieces are placed
as the piece budget runs out, so give tagged pieces some weight if they should also appear earlier in a branch.
Tagged caps count too, as dead-end rooms.

Select a `LayoutBuilder` to preview: set a seed and press **Build**, **Next Seed** or **Random Seed**. Previews are
never saved with the scene and are cleared before Play mode.

## Boundaries between modules

Pieces that sit side by side would each draw their own fence, so walls doubled up. Instead, give each piece a
*Module Type* and put a `Boundary` on every edge cell (the Piece inspector's grid has **Add Boundaries**), with the
art for each style under it: e.g. a Fence child and a Wall child. On an edge with a socket, leave the opening clear
in the art and put the filler in *Closed Opening*; it shows only if the socket ends up unjoined.

The Piece Set's *Boundaries* table says which style goes where two module types meet (either way round), or where a
module meets the edge of the layout (*Meets* left empty). An empty style means nothing: the two run into each other.
Anything not listed uses *Default*. After every build, boundaries that face each other are paired and the style is
drawn by one side only: the side that has art for it, then the module with the higher priority, then the piece
placed first. Example: Graveyard + Graveyard = nothing, Mausoleum + Graveyard = Fence, Mausoleum + edge = Wall.

The Workbench maps draw the chosen boundaries in each style's colour. `Boundary.Style`, `Drawn` and `Neighbour`
tell game code what was picked; `BoundaryResolver.Resolve` runs it on pieces placed some other way.

## Levels

A level can lead into another: put a `LevelLink` on a child of a piece (a crypt entrance), where the other level's
arrival piece should stand, and point it at that level's Piece Set. After a build, every link to the same set
feeds one shared level grown from all of them at once, with its own rules and piece budget and a seed derived from
the main seed. Links can chain further down (up to 4 deep, and a set is never built twice).

`LayoutBuilder` builds every level; `Levels` lists them, `Piece.Level` says which one a piece belongs to. Boundaries
are resolved per level. In the Workbench, the level picker in the toolbar shows any level of each seed, and *Edit
Its Rules* opens that level's set. The same Piece Set can also be used on its own (its Start piece) for floors that
begin in it.

## Depth bias

*Depth Bias* (Piece Set layout settings, or `BuildOptions.depthBias` per build) is how often growth continues
from the deepest open socket instead of a random one: 0 gives bushy layouts, higher values long winding ones.
Deeper layouts leave room for many tagged pieces that each have to sit further in (tag rule *Step*).

## Tagged caps in growth

Caps normally only close the sockets left open once the layout has grown. By then tag rules with an exact count
(three objectives) are usually met by normal pieces, so a tagged cap (a dead-end objective room) almost never gets
placed. Turn on *Tag Caps In Growth* (Piece Set layout settings) and caps with a tag that a rule still needs compete
with normal pieces by weight while the layout grows, so a dead-end objective is as likely as one you walk through.

## Build options

Games that reuse one set across many levels pass `BuildOptions` (`builder.Build(seed, options)`,
`LevelPlan.Generate(set, seed, options)`): build flags, `maxLinkDepth` (how many linked levels deep to build; 0 =
none), and overrides for the first level's piece count and tag counts (e.g. exactly 4 objectives on this level).
Levels that may still link further get the `links` flag, so link pieces (a crypt entrance) can require it and
disappear when there is nothing below. `WorkbenchWindow.Open(set, options, label)` previews a set with options.

## Building at runtime

```csharp
var layout = builder.Build(seed);      // clears the previous build first
foreach (var piece in builder.Pieces)  // instantiated pieces, in placement order
    Debug.Log($"{piece.name} at depth {piece.Depth}");
```

`Built` fires once every piece is placed and every `Socket` knows whether it was joined (`Socket.IsJoined`,
`Socket.JoinedTo`). `Layout.Valid` is false when no try met the minimum counts; the closest layout is still built
and a warning is logged.

### Multiplayer

Build the layout locally on every machine from a seed the host picks and shares (for Netcode for GameObjects, a
`NetworkVariable<int>` on an in-scene NetworkObject next to the builder works well). Don't network the pieces.
The generator uses its own random number generator (`Rng`, SplitMix64), never `UnityEngine.Random`, so results
don't depend on the platform or on anything else drawing random numbers. Changing `Rng` or the generator changes
what an old seed builds.

## How it works

Start piece at the origin; then, until the piece budget is spent, pick a random open socket and try candidate
pieces (weighted, without repeats) through each of their compatible sockets (shuffled). A candidate fits if its
bounds, shrunk by *Overlap Tolerance*, overlap nothing. Other sockets of a new piece that land on an open socket,
facing it, are joined too, which closes loops. Sockets nothing fits are skipped. Then caps are tried on what is
left, and whatever remains open is reported in `Layout.OpenSockets`.
