# Close Ranks

Characters who bodyguard each other keep together on the road. Settings, Mods page: **Bodyguards close ranks** (on by default), **Leaders keep
their guards' pace** (on by default), **Hired guards close ranks** (off by default) and **Guards call out** (on by default), all shown while
the first is on.

## Groups

- A group is every player character joined by Bodyguard jobs, link by link: a guard of a guard belongs too. Squads play no part.
- Its leaders are the player characters who guard nobody. Two characters guarding each other make a group with no leader, which nothing stops.
- **Hired guards close ranks** (off by default): NPCs join too. A member of a squad on a contract for a player character (hired mercenaries,
  base-defence mercenaries, escaping slaves) links to the contract's target, else its employer; any other NPC links while it runs Bodyguard,
  Staying close or Follow on a player character. Off, NPCs follow as in the base game and the group ignores them.
- Giving Bodyguard jobs is how a group opts in, and the leader's speed mode switches it per leader: only a leader set to group speed is stopped
  and paced. Set to walk, jog or run, it keeps its own way (a stopped one walks on at once). Its guards' modes do not matter.
- A Bodyguard job loaded from a save names its charge only by the saved handle until the guard's job pass looks at it; the mod finds the charge
  by that handle meanwhile.

## Stop

- A fight starts for a group when any member is in combat or has a standing threat (`CombatSystem.Threatened`) after a step in which none was.
- Then each leader whose order queue holds only move orders is stopped as the stop key does (`PlayerOrders.Stop`): its queue and goal go, its
  jobs stay, so it fights beside its guards by its own choice. Its move points are kept.
- A load puts a saved order queue in the character's second list (`CharacterCold.SecondList`), not its queue. A leader with an empty queue that
  walks on a second-list move (`Started`) counts that list's entries not yet done (not `Spent`) as its orders, by the same rule; the stop clears
  the list too, and the walk on gives the points back as ordinary queued moves.
- The stop lasts until the fight is over. A fight that never ends is the player's to end.

## Waiting for care

- After the fight the leader waits while any member gives care or would start to: a running Medic (58), Splint Rigging (250), Find and rescue
  (148), First aid order (25) or Splint order (249); or a Medic, Splint Rigging or Find and rescue job that the member's job pass would pick now
  (`DecisionSystem.JobCheck`). Robotics repair does not hold the group. A downed member no one can treat is left.
- The job pass takes the first job in the list that can run, and Staying close always can: a medic must list Medic above Bodyguard and Staying
  close, or it never treats and holds no one.
- Once neither fight nor care has held the group for one AI think (15 ticks; 30 on a game without the job check), the leader gets its move
  orders back in order and walks on.

## Call-outs

- With **Guards call out** on, the leader says a line naming the member under attack as it stops (the first in slot order other than itself).
  When only the leader is attacked, its first guard that is up names the leader instead.
- While the group waits for care, a member running Medic or First aid says a bandage line naming its patient (the one it treats, else its task's
  target), Splint Rigging or a splint order a splint line, Find and rescue a rescue line. Once per patient per stop, only when the carer is free
  (no line on show, no conversation): a busy carer tries again next step. Treating itself names no one.
- On the road, a moving leader names the guard who has become its pacer with a pace line (`Pace.txt`), when free. It names that guard once,
  and again only after another guard or nobody has set the pace.
- 340 lines in `CloseRanks/Barks/*.txt` (translated in `CloseRanks/Locale`), one per row, `{name}` for the member. Hivers (race name with "Hive") use the `*Hive.txt` lists. The
  line is picked from the tick and the speaker. Lines go to a speech bubble and the dialogue log (`DialogueSystem.Say`); speech is not saved or
  hashed.

## Orders during a stop

- An order the player gives a stopped leader ends the stop. Its orders are exempt: no fight stops the leader again until they are done or
  replaced by a new order.
- The setting turned off sends every stopped leader on.

## Pace

- Whenever a leader is not stopped, whatever moves it (an order, a job, a goal), its walking speed is capped at the lowest top speed of its
  group's other members who are up and not carried (`CharacterCold.SpeedCaps`, key `close.ranks.pace`). A member more than 30 m (300) from
  the leader counts at less than its top speed, down evenly to 75% of it at 100 m (1000) and beyond, so the leader slows and the member catches
  up. The engine lifts the cap while the leader is in combat.
- A member the player set to walk or jog (`CharacterCold.RunSpeed` Walk or Run) counts at that mode's cap (`SpeedMode.Cap`: its race walk speed,
  or 55) when that is below its top speed, so the group keeps its pace. Run and group speed count at the top speed, and so does an NPC
  (a hired guard), whose mode its AI writes at each move start.
- Another mod's speed cap on a member (any `SpeedCaps` key but the mod's own, e.g. Repopulate The Wasteland's postpartum) counts too: the
  engine holds the member's walk to it while its top speed stays. The member whose walk, jog or cap sets the leader's cap is its pacer
  (`LeaderPace.Pacers`), whom the leader names.

## Save

- Stops (with their move points) and exempt orders are saved by the leader's lasting id, given when the stop or exemption starts (a save may not
  give ids); exempt orders are matched again by their move point.

## Engine

- `DecisionSystem.JobCheck` and `CharacterCold.SpeedCaps` are upstream from Meitou 0.28.0; the floor is 0.27.0, so they are found
  by reflection (`CloseRanks/EngineHooks.cs`). Without the job check the group waits only for care under way, for two AI thinks; without speed caps leaders keep
  their own pace. The mod logs which is missing.

## Languages

The mod's text is in every language Kenshi ships (GutenStructure docs/translations.md): `CloseRanks/Locale/<code>.json` holds one catalogue per
language, embedded in the assembly. `ModText.Register` gives it to the engine for the settings and other engine-drawn texts; other texts go
through `ModText.Get`/`Format` where the mod makes them. The call-outs are looked up line by line in the catalogue, in the
player's language, with `{name}` kept in each translation (`BarksTests`). A new or changed text needs its line in all nine catalogues (the shared tests check).

