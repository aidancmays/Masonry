# Changelog

## [0.18.0] - 2026-12-15
- `Piece.ShapeTurn(a, b)` / `Piece.SameShape(a, b, quarterTurns)`: the same shape once turned about Y.
- `LayoutBuilder.ReplacePiece(placed, prefab, quarterTurns, refresh)`: the new piece turned to fit.

## [0.17.0] - 2026-12-15
- `Piece.Source`: the prefab a built piece came from.
- `Piece.SameShape(a, b)`: same space and the same sockets (type, place, facing), so one can stand in for the other.
- `LayoutBuilder.ReplacePiece(placed, prefab, refresh)` swaps a built piece for one of the same shape, keeping its joins,
  and `RefreshBoundaries()` resolves boundaries and redraws borders after a batch of swaps. For dressing part of a layout
  in its own style without changing the layout.

## [0.16.0] - 2026-12-12
- `BuildOptions.hubTag` (`LayoutGenerator.HubTag`): the piece with this tag nearest the start is put on a loop of at
  least `minLoopSteps` pieces, by a run of up to 7 more where one fits. None set = layouts unchanged.

## [0.15.0] - 2026-12-12
- Piece Set entries: `maxDepth`, most steps from the start piece (0 = no limit), to keep a piece near the entrance.

## [0.14.0] - 2026-12-12
- `LayoutSettings.joinParts`: parts of a level grown from different starts that never met are joined by a short run of
  extra pieces, through one joint, marked `Socket.JoinsParts` (`Layout.PartJoins`). Off = layouts unchanged.
- `LayoutBuilder.TryBuild`: a game can turn a layout down from its plan, before any piece is placed.

## [0.13.1] - 2026-12-11
- Layouts are several times faster to build when a set asks for loops: tries that come out of growth short of pieces or
  of something they owe no longer search for loops. Some seeds give other layouts than in 0.13.0 (0 loops: unchanged).

## [0.13.0] - 2026-12-11
- Loops: `LayoutSettings.loops` (wanted) and `minLoopSteps`. After growth, short runs of normal pieces (up to 4) join an
  open socket to another that is near in space but far along the layout. `Layout.Loops` counts every join that closed a
  loop. `BuildOptions.loops` overrides the first level's (-1 = the set's). 0 loops = layouts unchanged.

## [0.12.0] - 2026-12-11
- `BorderOverrides.extraOpenings`: gaps at world positions where no socket is (a way punched through a wall between
  two pieces).


## [0.11.0] - 2026-12-10
- Generated borders (`PieceSet.GeneratedBorders`, needs Grid Size): every bordered grid edge gets its
  `BoundaryStyle` kit's segments (stretched to fit), gaps where sockets cross (gate posts, door frames), and every grid
  corner the post for its shape (end, straight, corner, tee, cross) from the highest priority style meeting there, or a
  `PieceSet.BorderJoins` post where two particular styles meet. Edges inside a compound piece are never bordered.
  Pieces' own `Boundary` art is hidden unless the edge is marked Hand Art (then it is kept and skipped).
- `BorderPlan` (pure plan, tested), `BorderBuilder`, `BorderOverrides` (game changes a style between two pieces and
  what each socket leaves: gap, door, none), `LayoutBuilder.RebuildBorders`.

## [0.10.0] - 2026-12-05

- `LayoutSettings.tagCapsInGrowth`: caps with a tag a rule still needs may be placed while the layout grows, so
  dead-end objective rooms appear (before, exact tag counts were always met by normal pieces first). Off by default.

## [0.9.0] - 2026-11-24

- `BuildOptions.linkedTagCounts`: tag counts for linked levels built from a given set, so a game can spread a fixed
  number of objectives between a level and the levels below it.
- Tag rules and `BuildOptions.TagCount` take a negative max count for "none at all"; `TagCount.Exactly(tag, n)`.

## [0.8.0] - 2026-11-23

- `LayoutSettings.depthBias`: how often growth continues from the deepest open socket. Deeper layouts fit many
  depth-stepped objectives (e.g. 8 objectives two steps apart build reliably at 0.8).
- `BuildOptions.depthBias` and `BuildOptions.attempts` overrides for the first level.

## [0.7.0] - 2026-11-23

- `BuildOptions`: build flags, `maxLinkDepth`, and first-level overrides for piece count and tag counts.
  `LayoutBuilder.Build(seed, options)`, `BuildPreview(seed, options)`, `LevelPlan.Generate(set, seed, options)`,
  `PieceSet.CreateGenerator(..., flags, overrides)`.
- `links` flag on levels that may still link further, so link pieces only appear when there is a level below.
- `WorkbenchWindow` is public, with `Open(set, options, label)` to preview a game's level settings.

## [0.6.0] - 2026-11-23

- Spacing rules: pieces with any of a set of tags (e.g. Entrance, Objective, Exit) keep a minimum number of steps
  from each other, including across loops. Tag rules' spacing uses the same machinery.
- Tag rule *Step* (`TagRule.depthStep`): tagged pieces sit at least that many steps deeper or shallower than each
  other, so objectives lead further in.
- Dead-end rule: long dead ends must end in a piece with one of the given tags. Caps with those tags are preferred
  at the end of long corridors; layouts that still break the rule are retried. `Layout.DeadEnds`,
  `Layout.DeadEndViolations`, `PieceDefinition.HasAnyTag`.
- Workbench: empty long dead ends circled in red; Piece Set inspector shows spacing and dead-end rules.

## [0.5.0] - 2026-11-23

- Build flags and entry conditions: `PieceSet.Entry.condition` ("exit-gate", "!night", "main, floor-3"...) picks
  which entries take part; `LayoutBuilder.Build(seed, flags)`, `LevelPlan.Generate(set, seed, flags)`,
  `PieceSet.CreateGenerator(..., flags)`. Levels get `main` or `linked` automatically. `Flags` helper.
- Piece Set table: *Only If* column. Workbench: *Flags* box in the toolbar.

## [0.4.0] - 2026-11-23

- Levels: `LevelLink` on a piece leads into a level built from another Piece Set (e.g. crypt stairs down to the
  crypts). `LevelPlan` builds a set and every level its links reach; `LayoutBuilder` builds them all, exposes
  `Levels`, and tags pieces with `Piece.Level`. Boundaries are resolved per level.
- `LayoutGenerator.Generate(seed, starts)`: grow one layout from several start points (`LayoutStart`).
- New role `Arrival`: placed only where a link enters the level, never as its standalone start.
- Workbench: level picker and *Edit Its Rules* for linked levels; captions and *Build in Scene* use the main seed.

## [0.3.0] - 2026-11-23

- Module types (`ModuleType`), boundary styles (`BoundaryStyle`) and per-edge `Boundary` components. A Piece Set's
  boundary rules pick the style between two module types or at the edge of the layout, and each shared edge is drawn
  by one side only, so walls are no longer doubled. `BoundaryResolver` runs after every build.
- Boundaries close an unjoined socket's opening with an optional *Closed Opening* object per style.
- Piece inspector: module type, and **Add Boundaries** on every edge cell of the grid footprint.
- Piece Set inspector and Workbench: boundary rules table; maps show module colours and boundary lines.

## [0.2.0] - 2026-11-22

- Piece tags (`PieceTag`) and tag rules on a Piece Set: min/max count (exact numbers), min depth and min spacing
  between pieces with the tag, for things like "exactly 3 objectives, 3 steps apart". Loops that would break the
  spacing are left unjoined.
- Workbench window (Window > Masonry > Workbench): edit a set's rules and see a page of seeds as live top-down maps,
  hover for piece names, build any seed in the scene, and run batch statistics.
- Piece Set inspector as compact tables; optional grid size on the set.
- Piece inspector: grid footprint (cell size, width x depth) and click-to-add sockets around the footprint, for
  pieces of different sizes on one grid.
- `Layout.Pieces`, `Layout.CountWithTag`, `LayoutGenerator.Deficit`. Seeds may build differently from 0.1.0.

## [0.1.0] - 2026-11-22

First release, built for Non Plus Ultra.

- `Piece`, `Socket` and `SocketType` for authoring modular pieces, with Scene view gizmos, a bounds handle and
  inspector checks for badly placed sockets.
- `PieceSet`: start / normal / cap roles, weights, min and max counts, min depth from the start, layout size.
- `LayoutGenerator`: seeded, deterministic growth from a start piece with overlap tests, loop closing, capping and
  seeded retries until minimum counts are met.
- `LayoutBuilder`: instantiates a layout, tells each socket whether it was joined (with objects to switch on for
  joined / open), and previews layouts in edit mode without saving them.
