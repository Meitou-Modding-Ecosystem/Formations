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

- The characters share the line's length: spacing = length / (characters - 1), at least 8 (`MinSpacing`) and at most 40 (`MaxSpacing`). A line
  longer than that keeps 40 between neighbours, centred on the drag's middle.
- A line too short for everyone at 8 takes as many as fit; the rest stand in ranks behind it, on the side away from the way it faces (Facing
  below), one rank gap behind the other (the spacing, between 8 and 16).
- The characters nearest the front fill the front rank, and each rank keeps its characters' order along the line, so paths do not cross.

## Facing

The front faces by the way the drag crosses the screen, not by where the squad stands (`FormationDrag.FacingOf`): dragged left to right it faces
away from the camera, right to left toward it. A drag up or down the screen faces a quarter turn from it the same way (up: left; down: right).
So a squad steps forward with a left-to-right drag in front of it and turns round with a right-to-left one.

## Preview

While the drag is held, each character's place is marked in the world (`FormationMarkers`) by the green standing figure Build mode shows at a
building's usage nodes (`nodemarker.mesh`), turned the way the character will face (Facing above). After the order the figures shrink away over a second. A figure stands at the dragged line's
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
