# Formations

With two or more characters selected, hold the right mouse button on the ground and drag sideways: the line you drag is the front of the
formation, and the squad walks to stand along it. A longer drag spaces them further apart. A plain right click is still the game's move, and Shift
queues the formation after the orders in hand as it queues a move.

The Mods page shows how to use it: the description in the header of `Formations/Formations.mod`, a data mod with no records. The text lives in
`Formations/description.txt`; after changing it run `python tools/write-mod-header.py` (`ManifestTests` fails while the two differ).

## Dragging

- The mod takes a right press on the open ground (not on a character, building, item or furniture) when at least 2 characters are selected
  (`FormationDrag.MinCharacters`). With one, the press stays the game's.
- Released within 12 screen pixels of the press (`FormationDrag.DragPixels`), the press is the game's plain move to the press point, marker
  included. Holding the button still and moving it no further does not steer the move as the game's own held right click does.
- Past 12 pixels it is a drag: the line runs from the ground under the press to the ground under the pointer. Released off the ground, the
  last line seen is ordered.
- A left click while the right button is held cancels the press (`DragCancel`): no move, no formation and no spacing kept, so the squads go on
  as they were. While a press is held an invisible overlay node covers the screen (layer `Popup`), so the left press is the mod's and the
  selection stays; with the interface hidden (F7) the overlay takes no input, so the left press still cancels but the game also sees it.

## Layout

`FormationLayout` (world units, on the ground plane):

- Each character takes the room of its body (Sizes, below): neighbours stand body to body at the least, and the drag's spare length goes into
  equal gaps between them, at most 32. For people (radius 4) that is a spacing of length / (characters - 1), from 8 (`MinSpacing`) to 40
  (`MaxSpacing`); a longer line keeps the widest spacing, centred on the drag's middle.
- A line too short for everyone takes as many as fit at the bodies' mean width; the rest stand in ranks behind it (opposite the way it faces,
  below). Each rank stands behind the one before by the two ranks' largest radii plus the gap, at most 8 (for people a rank gap of 8 to 16).
- The characters nearest the front fill the front rank, and each rank keeps its characters' order along the line, so paths do not cross.

## Shapes

Each squad has a formation shape, chosen on the overview's Squads tab from a drop-down (`SquadShapeButton`, a screen control on
`UiScreens.SquadCells`). Its `FORMATION: <SHAPE>` button sits in each squad box's top strip between the name and the size count, drawn as
the box's DELETE button is (its skin `Kenshi_Button1Skin`, painted font and text colours: a mod node names a skin, not the `Kenshi_Button1`
template, and always sets its text colour). A click opens the list of shapes under it, over the portraits (Line, Box, Circle, Wedge, Column;
the squad's own in the skin's checked colour); a click on one sets it and closes the list, as does a second click on the button or leaving
the Squads tab. A new squad is a Line. A tick box right of the button (skin `Kenshi_TickBoxSkin`, drawn empty: a mod node can't set
the skin's checked state and the skin draws no text, so a ticked box gets the game's tick from `data/gui/gfx/Kenshi_UI.png` laid over it, found
under `KENSHI_PATH`, two folders above the mod or in the Steam game folder, else an X) sets the leader walking ahead when the squad follows ("Following"); the choice is saved with the shape.
`FormationShapes` lays them out:

- **Line**: the layout above.
- **Box**: the drag is the front edge; at most the square root of the count stand in front (fewer when the drag is too short for them), and
  the ranks behind are as far apart as the characters in a rank, so the block is about as deep as it is wide.
- **Circle**: a ring about the drag's middle, the drag its diameter, each character facing out of it. The ring grows past the drag when the
  bodies need more room, and stops growing where the gaps between them would pass a line's widest (32). The characters keep their order
  around the squad, so paths do not cross.
- **Wedge**: the character nearest the front stands at the drag's middle, the point; the rest run back down two arms at 45° on either side,
  each on its own side's arm, nearest the point first, the longer arm ending level with the drag's end (gaps at most 32). All face the front.
- **Column**: two files for up to 6 characters, three for more, centred on the drag's middle and running back. The drag's length spreads the
  files across it, and the ranks behind as far apart, from half a person's width (4) between bodies up to a line's widest (32).

With characters of several squads selected, each squad takes its own shape and the squads stand side by side along the drag, their fronts
on the dragged line in one row (a circle stands behind the line, touching it), in the order they stand along it now so they do not cross
(`FormationShapes.ArrangeSquads`). Each squad's share of the drag is its closest width across the front (a line all in one rank, a box's
square front, a column's files, a wedge or circle as laid on a drag of no length) plus the drag's spare length in proportion, with at least
16 (`SquadGap`) between squads; a drag too short for them all lays them at their closest widths about its middle. Characters not shown in a
squad stand together as a line.

The choice is the world's (`SquadShapesSystem`, a mod system): the button queues `SetSquadShape`, applied at once while paused
(`IPausedCommand`). The save keeps each squad's shape under its members' lasting ids, and a load gives it to the squad most of them are in
now, so it follows a squad across a rename, a reorder and members joining or leaving. The button shows the shape asked for until the world
holds it.

## Sizes

A character's body radius (`CharacterSize`) is its race's `pathfind footprint radius` (a Greenlander's 4, what the engine's paths and bodies keep
clear) times the size it is drawn at (`CharacterSnapshot.Scale`: an animal's grows with age), as the engine's own body radius is; a character
whose race is not shown counts as a person. So a Garru, a bull or a crab takes more of the line than a person, and a young one less than a grown
one.

## Facing

The way the formation faces (a circle's front; its characters face out) follows the drag across the screen, not where the squad stands, so the same drag turns them around: dragged left to
right it faces away from the camera, right to left toward it. In general it faces the drag's screen direction turned a quarter
counterclockwise (dragged up the screen it faces left), taken as the dragged line's normal whose screen image points that way
(`FormationDrag.Facing`).

## Preview

While the drag is held, each character's place is marked in the world (`FormationMarkers`) by the green standing figure Build mode shows at a
building's usage nodes (`nodemarker.mesh`), turned the way the character will face (out of a circle) and scaled by its body radius over a person's 4. After the order the figures shrink away over a second. A figure stands at the dragged line's
height, lifted onto the terrain where the line runs under it; the order itself takes the ground's.

## Orders

One move order holds every character with its own point (`MoveOrder.Points`), so the group keeps one speed group as after a right click.
On a game without `MoveOrder.Points` each character gets an order of its own and walks at its own pace. Each character turns to its place's facing
when it arrives (`MoveOrder.Facings`: the front, out of a circle); on a game without it, it keeps the way it walked in, as after any move.

## Following

A squad whose shape is not a line also keeps it while its members follow its leader (a Follow order on the leader, or the squad's own follow):
the shapes system (`FollowShapes`) gives the engine each follower's station (`SquadFormationSlots`) in the engine's formation frame (X behind
the leader, Y across), turned with the leader's heading as the game's own formation is. `FollowSlots` lays the shape compactly, bodies 4 apart
(`FollowSlots.Gap`), with the leader at the front's middle (a circle's leader on the ring). The stations are sent again whenever the shape,
the leader, the living members or their sizes change, and cleared when the shape goes back to a line, so a line squad follows as the game's
Formation setting has it. Not saved: they are sent again after a load.

The stations are measured from the squad mate the members follow (`FollowShapes.Head`): the one most of them are told to follow (the
leader's choice, then squad order, on a tie), else the leader. The engine aims each follower at the character it follows plus its station, so a
layout measured from the leader while everyone follows another mate left that mate's place empty and the leader outside the shape (it kept a
station of the game's own formation). Whoever is followed stands at the origin and the leader takes a place like any member.

With the squad's leader-ahead box ticked (`SetSquadLeaderAhead`), whoever is followed walks alone in front: the shape is laid of the others only
and set behind it, its foremost body's edge one gap behind the followed one's back (`FollowSlots.Of(..., ahead: true)`), so a circle follows as
a ring behind one person. A line squad with the box ticked gets stations too: the line marches abreast behind its leader.

A formation drag also sets the spacing each squad keeps while it follows (`SquadSpacing`, `SetSquadSpacing`): the gap between neighbouring
bodies in the squad's dragged places (the median of each body's gap to its nearest neighbour, 0 to a line's widest 32). Followers then stand
that far apart in the squad's shape instead of `FollowSlots.Gap`, a line squad too (it marches abreast behind its leader). A squad no drag
has spaced keeps the game's formation (a line) or the gap of 4. The spacing is saved with the shape and kept until the next drag of the squad.

## Engine hooks

The mod uses four engine calls, found by reflection (`EngineHooks`), so it loads on any Meitou from its floor:

| Hook | Use | Without it |
| --- | --- | --- |
| `ModFrame.Held(MouseButton)` | sees the right button come up | formations are off; the right click is the game's |
| `ModFrame.MovePoint(Vector2)` | the ground under the press and the pointer | formations are off; the right click is the game's |
| `MoveOrder.Points` | one order for the whole formation | one order per character |
| `MoveOrder.Facings` | the characters face the front on arrival | they keep the way they walked in |
| `SquadFormationSlots` (MeitouClientSandbox fork) | followers keep the squad's shape around the leader | they follow in the game's formation |

The first three came in with upstream PR 1965 and are in Meitou from v0.26.3-nightly.20261204; `MoveOrder.Facings` is in MeitouClientSandbox
(fork) and reaches players once upstream Meitou releases it. The log says
`no right-drag hooks` when the running game lacks them.

## What's new

Once a world runs, when the mod is newer than the version the player last saw, the shared What's new window (GutenStructure
docs/whats-new.md) lists each release since from `Formations/changes.json` (newest first). Its X, Esc or a click outside it closes it and keeps
the version in the hidden setting `SeenVersion`. Each player-facing version bump adds an entry at the top.
