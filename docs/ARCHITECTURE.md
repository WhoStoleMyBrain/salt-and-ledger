# Architecture

Salt & Ledger has one supported player world. Expanding Economy v3 uses Model C with circulation1, pooled company stock2 and cargo itinerary1. `RunScenario` creates Grand Commission or Sandbox runs from immutable `RunIdentity`. There is one Unity scene and host: ArchipelagoLab. Prototype owners, scenes, modes and fixed challenges have been removed.

## Dependency boundaries

`SaltAndLedger.Simulation` targets C#8 / netstandard2.1 and depends only on Newtonsoft.Json. It owns content validation, pure world generation, exact calculations, regional state and portable save serialization. It knows nothing about Unity, paths, screens or documentation generation. The demo and xUnit project target .NET10. Unity consumes its staged DLL and canonical content; Unity's pinned UPM Newtonsoft package is the sole JSON assembly.

Canonical stable IDs live in `data/content.json`; structural validation uses `data/content.schema.json`. Python and C# semantic checks agree. Generated towns use ordinal stable IDs. `WorldIds` retains actor/blueprint IDs and low-level fixture constants. `ExpandingEconomyScenario` owns the current endowments and configurations. The base content scope and `ForExpandingEconomy()` extension remain explicit to keep validation and small recipe fixtures simple; player worlds always select the Full or Core scope.

## One atomic owner

`RegionalWorldState` owns ports, companies, physical stores, ships, policies, construction, households, public development, accounting, objective history, day and revision. Snapshots are immutable. Instant commands change revision but never the day; no-op/rejected commands retain snapshot identity. Snapshot-bound previews reject stale execution. Working copies stage all changes, including FIFO, route cursor/budget and earlier daily attempts, before a single commit. Exceptional failure rolls everything back.

Count company cash once. A ship displays the company balance. Each company has a single physical FIFO store per town. Facilities reference it and retain their own production settings, jobs and per-mode claims. A snapshot exposes the resulting Sites, Towns and Investments. Only the regional owner stages a new state.

Daily order starts with staggered company reviews, then automated ship actions with rotating company and fleet priority, town warehouse buying, due fiscal review, local household income on opening residents, public production by port/priority/ID, private production by port/priority/ordinal ID, town warehouse selling, and consumption by port/kind/rule. Welfare, next-day quotes, voyages, construction and opportunity progression follow. Observation history records executed flows and closing quotes in the staged commit. All-account cash includes the finite external authority and accepted-contract reservations. Every commit reconciles the opening boundary with Mint issuance, local income and the model-specific [market and payroll flows](experiments/task-3.5b/SETTLEMENT.md). Regional cash additionally includes net inflow from the finite outside authority.

## Reused algorithms and bounded state

`SeededArchipelago` creates bounded integer rejection-sampled geography and a minimum spanning tree with configured extra lanes. `ExpandingEconomyGeneration` assigns recipe-derived compatible public/private capabilities and finite economic endowments. `LivingCityGeneration` exposes the same modern configuration for shared callers; there is no separate four-town generator. Canonical JSON configuration and its fingerprint belong to run identity. See [world generation](WORLD_GENERATION.md).

Adaptive company planning uses a shared regional analysis of bounded observation windows, current physical conditions, and credible capacity. Each company's portfolio and asset assignments are mutable through the same staged owner as paid construction and operations. Strategic reviews choose priorities. Business reviews evaluate and assign specific assets, and operation executes through the existing authoritative rules. In particular, NPC market routes reuse two-port `TradeRoutePolicy` and the stateless `RoutePolicyEvaluator` via a detached `MaritimeWorldSnapshot`. `IndustrialRoutePolicy` remains available for controlled economic research, while player automation uses bounded ordered `CargoItineraryPolicy` instructions with authoritative progress and an eight-operation daily limit. See [adaptive companies](NPC_COMPANIES.md).

Small custom test worlds retain unscaled quantities, fixed prices and separate-store configuration where they isolate exact arithmetic or rollback. They are not selectable modes or durable saves. Diagnostic circulation treatments, including economy0 controls, are likewise research configurations and cannot be saved as current runs.

## Identity, objectives and saves

Identity includes seed, generator4/content4, canonical generation configuration, valuation2, pricing, charter, Ascension, commission draft/signature, storage2, itinerary1 and economic rules1. The comparison identity also distinguishes company rules version 3, settlement version, Model C replenishment horizon and versioned daily local income rate. Retry recreates the initial identity, while loading restores the actual portfolios and economic history. The typed Grand Commission evaluator derives current conditions and bounded cumulative visits/net-sale history from committed state. All four goals plus solvency are required. Terminal runs freeze.

`WorldSaveCodec` validates schema 13 for Model C and headless B, and continues schema 12 strictly as A. Strict bounded JSON, checksums, configuration/content fingerprints, ownership, lots, quantities, accounts, routes, company portfolio assignments and history are validated before returning a reconstructed owner. The host installs it only after success. See [save policy](SAVES.md).

## Unity and documentation

`ArchipelagoLabSession` owns presentation selection, playback pacing, bounded observation and safe local slots. `ArchipelagoLabController` and its focused UI partials consume snapshots, previews and command results. The map transform, text scales, navigation, drafts and economic signals are read-only presentation. Opening transactional/reference screens pauses playback; explicit commands alone mutate the economy. There is no UI-side pricing, production or travel model.

Editor and development builds expose a read-only Economic diagnostics screen with an explicit one-day advance and an export of the existing save/report pair. The inspector and headless report evaluate the same committed observations and display the recorded company reviews. Normal company inspection shows visible assets, routes and construction.

`tools/generate_docs.py` validates and generates `docs/reference/` and `generated/encyclopedia.json` from canonical content and shared player help. Unity uses that same format2 encyclopedia offline. CI checks freshness, links and the strict MkDocs build. Current experiment reports contain deterministic values, no machine paths or timestamps. Pages remains manual-only.

The opportunity board is an immutable part of the same snapshot. Its typed contract/project entries share acceptance, delivery, evidence, funding, completion and bounded history; projects install real public schedules or company storage. Ordinary finite Royal export callers delegate to this shared fulfillment path. Save restoration derives project infrastructure from canonical completed-project records, validates reservations and accounting, and never runs lifecycle transitions while loading.
