# Agent instructions

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod repo in the Meitou-Modding-Ecosystem org. GPL-3.0-or-later.
`CLAUDE.md` is canonical; keep `AGENTS.md` identical. Everything above `## This repo

- Close Ranks (`CloseRanks/`, mod id `close.ranks`, slug `close-ranks`; docs `docs/close-ranks.md`). Pure code, no records. No frameworks:
  `engine` follows the newest upstream tag (`engine-update.yml`). The repo held the Formations mod until Formations moved into the engine.
- It uses `DecisionSystem.JobCheck` and `CharacterCold.SpeedCaps` (MeitouClientSandbox PR 252, not yet upstream), found by reflection in
  `CloseRanks/EngineHooks.cs`; without them it waits only for care under way and leaves leaders at their own pace.
