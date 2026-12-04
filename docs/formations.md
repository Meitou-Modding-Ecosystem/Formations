# Formations

With two or more characters selected, hold the right mouse button on the ground and drag sideways: the line you drag is the front of the
formation, and the squad walks to stand along it. A longer drag spaces them further apart. A plain right click is still the game's move, and Shift
queues the formation after the orders in hand as it queues a move.

A short form of this is the description of `Formations.mod` (no records), which the game's Mods page shows for the selected mod; change both
together (`DataModTests`).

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
- A line too short for everyone at 8 takes as many as fit; the rest stand in ranks behind it, on the side the squad comes from (the side of the
  line its centre is on), one rank gap behind the other (the spacing, between 8 and 16).
- The characters nearest the front fill the front rank, and each rank keeps its characters' order along the line, so paths do not cross.

## Preview

While the drag is held, each character's place is marked in the world (`FormationMarkers`): the game's movement marker, smaller and gold,
stands on the place, and a gold arrow lies on the ground from it toward the way the formation faces. The formation faces away from the ranks
behind the front, so away from the side the squad comes from. After the order the markers shrink away over a second. A marker stands at the
dragged line's height, lifted onto the terrain where the line runs under it; the order itself takes the ground's.

The arrow shows the formation's front only: characters do not turn to it when they arrive, and stand facing the way they walked in, as
after any move.

## Orders

One move order holds every character with its own point (`MoveOrder.Points`), so the group keeps one speed group as after a right click.
On a game without `MoveOrder.Points` each character gets an order of its own and walks at its own pace.

## Engine hooks

The mod needs three engine calls, found by reflection (`EngineHooks`), so it loads on any Meitou from its floor:

| Hook | Use | Without it |
| --- | --- | --- |
| `ModFrame.Held(MouseButton)` | sees the right button come up | formations are off; the right click is the game's |
| `ModFrame.MovePoint(Vector2)` | the ground under the press and the pointer | formations are off; the right click is the game's |
| `MoveOrder.Points` | one order for the whole formation | one order per character |

They came in with upstream PR 1965 and are in Meitou from v0.26.3-nightly.20261204. In those builds `Held` reads the right button as up
during a drag (the interface took the press), so every drag ends at once as the plain move to the press point. MeitouClientSandbox PR 188
fixes it; until a Meitou with that fix runs, the drag does nothing visible. The log says
`no right-drag hooks` when the running game lacks them.
