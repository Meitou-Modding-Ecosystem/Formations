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

## Layout

`FormationLayout` (world units, on the ground plane):

- Each character's place is as wide as its body (Sizes, below): 8 for a person (`MinSpacing`), more for a big creature. Neighbours stand half
  their widths apart plus an even share of the line left over, that share at most 32 (people at most 40 apart, `MaxSpacing`). A line longer
  than that is shortened about the drag's middle. For people alone: spacing = length / (characters - 1), between 8 and 40.
- A line too short for everyone takes as many as fit (the nearest the front first); the rest stand in ranks behind it (opposite the way it
  faces, below). Each rank stands behind the last by half the widest body of each plus the front's share, that share at most 8 (people 8 to
  16 apart).
- The characters nearest the front fill the front rank, and each rank keeps its characters' order along the line, so paths do not cross.

## Sizes

A character's body radius is its race's `pathfind footprint radius` times the size its body is drawn at (an animal's age scale), the radius the
game's own paths keep bodies apart by (`FormationSize`): 4 for the human races, 7 for a bull or a garru, 10 for a crab, 40 for a leviathan
(**Verified** against the base game's RACE records). Its place is twice that wide, and its marker is drawn that many times a person's
(radius / 4, between 0.5 and 16).

## Facing

The way the formation faces follows the drag across the screen, not where the squad stands, so the same drag turns them around: dragged left to
right it faces away from the camera, right to left toward it. In general it faces the drag's screen direction turned a quarter
counterclockwise (dragged up the screen it faces left), taken as the dragged line's normal whose screen image points that way
(`FormationDrag.Facing`).

## Preview

While the drag is held, each character's place is marked in the world (`FormationMarkers`) by the green standing figure Build mode shows at a
building's usage nodes (`nodemarker.mesh`), turned the way the character will face and drawn at its size (Sizes). After the order the figures shrink away over a second. A figure stands at the dragged line's
height, lifted onto the terrain where the line runs under it; the order itself takes the ground's.

## Orders

One move order holds every character with its own point (`MoveOrder.Points`), so the group keeps one speed group as after a right click.
On a game without `MoveOrder.Points` each character gets an order of its own and walks at its own pace. Each character turns to face the front
when it arrives (`MoveOrder.Facings`); on a game without it, it keeps the way it walked in, as after any move.

## Engine hooks

The mod uses four engine calls, found by reflection (`EngineHooks`), so it loads on any Meitou from its floor:

| Hook | Use | Without it |
| --- | --- | --- |
| `ModFrame.Held(MouseButton)` | sees the right button come up | formations are off; the right click is the game's |
| `ModFrame.MovePoint(Vector2)` | the ground under the press and the pointer | formations are off; the right click is the game's |
| `MoveOrder.Points` | one order for the whole formation | one order per character |
| `MoveOrder.Facings` | the characters face the front on arrival | they keep the way they walked in |

The first three came in with upstream PR 1965 and are in Meitou from v0.26.3-nightly.20261204; `MoveOrder.Facings` is in MeitouClientSandbox
(fork) and reaches players once upstream Meitou releases it. The log says
`no right-drag hooks` when the running game lacks them.
