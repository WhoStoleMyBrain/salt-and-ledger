# Salt & Ledger

A deterministic maritime economic strategy game in Unity 6. Explore a configurable seeded archipelago (8–12 towns by default), draft four mandatory Grand Commission goals, and build a company through physical trade, private production and automated cargo itineraries. Sandbox uses the same economy without a deadline.

The supported game is **Expanding Economy v3, circulation rules1, pooled storage2, itinerary1**. Classic, seeded-v1 and Living Cities-v2 playable modes, fixed challenge prototypes, TradingLab and Bootstrap have been retired. A single version4 procedural generator distributes the existing economy over sparse connected geography; NPC policies use the same physical navigation. Git history preserves the retired prototypes.

## Run locally

Install the .NET10 SDK selected by `global.json`, Python with `requirements.txt`, and the Unity version in `unity/ProjectSettings/ProjectVersion.txt`.

```text
dotnet restore SaltAndLedger.sln --locked-mode
dotnet test SaltAndLedger.sln -c Release
python -m pip install -r requirements.txt
python tools/validate_data.py
python tools/generate_docs.py --check
python -m unittest discover -s tests/python -v
python -m mkdocs build --strict
python tools/prepare_unity.py
```

Open `unity/`, then `Assets/Scenes/ArchipelagoLab.unity` and Play. Start at the main menu, choose New Run, inspect the full map, draft the commission and Begin. The only build scene is ArchipelagoLab. See [Unity setup and verification](docs/UNITY.md).

```text
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --world-generation --check
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --grand-commission --check
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --expanding-economy --check
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --economic-circulation --check
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --npc-companies --check
```

These run real commands and validate current objectives, exact continuation, physical flows and both cash boundaries. The optional `--expanding-economy --reinvestment --check` runs a longer prescribed-policy comparison. Use `--adaptive-report` to inspect the economics and NPC decisions in a generated world or from a current save. [Adaptive companies and diagnostics](docs/NPC_COMPANIES.md)

## Project boundaries

- `src/SaltAndLedger.Simulation/`: authoritative C#8 / `netstandard2.1` simulation, independent of Unity and filesystem policy.
- `data/content.json`: canonical goods, buildings and recipes; `data/player-help.json`: shared mechanics help.
- `data/world-generation.default.json`: canonical distribution settings; see [configuration and algorithms](docs/WORLD_GENERATION.md).
- `unity/Assets/SaltAndLedger/`: UI Toolkit host, Editor build command and integration tests.
- `samples/SaltAndLedger.Demo/`: current commission witnesses and bounded economic experiments.
- `tests/`: deterministic accounting, pricing, generation, production, itinerary, objective, persistence and documentation protection.
- `tools/`: content validation, shared documentation generation and reproducible DLL/content staging.

`prepare_unity.py` stages one simulation DLL and canonical JSON into ignored `Assets/Generated/`. Unity's pinned Newtonsoft package provides JSON; do not duplicate simulation sources or JSON assemblies. Generated reference outputs are committed and must be regenerated, never edited by hand.

## Read next

[Player guide](docs/PLAYER_GUIDE.md) · [Grand Commission](docs/GRAND_COMMISSION.md) · [Architecture](docs/ARCHITECTURE.md) · [Mechanics](docs/MECHANICS.md) · [Save policy](docs/SAVES.md) · [Roadmap](docs/ROADMAP.md) · [Cleanup verification](docs/REPOSITORY-CLEANUP.md).

New Full and Core games use Model C with zero background income (C0). The separate C3 development playtest uses 0.16 coins per resident-day. Launch ArchipelagoLab and choose Grand Commission or Sandbox. New saves use schema 13. The original schema 12 economy resumes under its own rules. See [market and employment rules](docs/MECHANICS.md) and [the verification report](docs/TASK-3.5c-VERIFICATION.md).
