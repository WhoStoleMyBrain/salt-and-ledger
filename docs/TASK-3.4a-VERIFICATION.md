# Task 3.4a verification

The work continues the adaptive company portfolio on PR #4. The verification records the conditions companies observed, their selected assignments and the resulting paid transactions, freight transfers and production.

## Reproduce

```text
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --adaptive-logistics --check
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --npc-companies --check
dotnet test SaltAndLedger.sln -c Release --no-build
dotnet run --project tests/SaltAndLedger.UnityHost.Checks -c Release --no-build
```

## Behavioral coverage

The earlier production review used the prospective input remainder after the existing site had consumed its allocation. In the exact-flow fixture that remainder is zero even when the existing Mill can run at full rate. The earlier shipping review could update the expected margin while leaving the initial sale floor on the executing route. The lower-price witness records the new paid sale below that original floor and the treatment of the older cargo.

| Case | Evidence recorded |
| --- | --- |
| Exact Mill input flow | One feasible batch per day for the existing Mill and zero extra capacity at opening. After 24 days the Mill was still operating and had completed 22 batches. Enabling additional real Grain production raised the extra forecast to one batch per day. |
| Lower prices | The initial cargo cost 80.5 coins per unit. After the stock shock, the company kept that FIFO basis and later bought replacement cargo at 33.5 coins per unit. A profitable later sale cleared at a 79-coin marginal bid below the old 83-coin threshold. |
| Multi-stop trade | The three-town, six-day Grain and Logs cycle forecast 51.78 coins per day against 36.63 for the best shorter connection considered in that cycle. Both commodities earned paid sales. The Grain route continued after the Logs source closed. |
| Integrated freight | A paid upstream facility supplied the Mill through warehouse-to-warehouse sailing. The hull's direct trading revenue was zero while its estimated contribution was 41.32 coins per day. The company protected the assignment against an alternative forecast at 9.17 coins per day. After the disruption, a purchase from another port reached the Mill through physical freight and retained its input cost basis. |
| Fleet allocation | The company reassigned an already profitable hull with an incumbent comparison baseline of 24.42 coins per day. The stronger alternative forecast 86.96 before transition and risk adjustments. A separate 27.38-coin alternative was rejected after accounting for those adjustments. |

Focused regression tests additionally restore an exact operating world at the stored checkpoints and compare the next five commits with the uninterrupted run. They cover a loaded multi-stop voyage, mixed cargo, a pending reassignment, older FIFO cargo, paid construction and active internal freight. The original Task 3.4 A–H scenarios remain a separate regression gate. [Structured logistics results](experiments/adaptive-logistics-results.json) · [Task 3.4 A–H results](experiments/adaptive-companies-results.json)

## Automated verification

The locked .NET restore and Release build completed without warnings. The full .NET regression suite passed all 936 cases. Python passed 69 tests, canonical content validation passed, all 60 generated reference files were current, and MkDocs built in strict mode. Unity staging passed its freshness check. The portable host parsed 67 Unity C# files and exercised 8-, 10- and 12-town configurations, contract actions, real voyages, save and continuation, Retry and developer stepping. Grand Commission completed the controlled winning journeys and the idle control reached the normal deadline.

The world-generation report verified five default seeds and three custom 365-day runs. The expanding-economy report checked 29 runs totaling 5,220 primary world-days with per-commit money, material and FIFO audits. The reinvestment report was regenerated over 12 comparisons and 4,380 primary world-days. The circulation report passed its freshness check across 64 version1 comparisons and 16 version0 controls totaling 29,200 primary world-days. It covered world and regional cash, company cash, physical goods, FIFO, replay under reordered or different-culture input, and exact save continuation.

## 720-day comparison

The same Sandbox seeds and town counts ran on Task 3.4 commit `0e79a12` and the logistics implementation. Each benchmark warmed up for eight days in a separate world, then measured 720 daily commits without commands, save/load or diagnostic generation. The 24-town case used an 1800 × 1400 generation area. CPU time includes runtime work on the Cloud host. Allocation is the total on the simulation thread.

| Seed | Towns | Companies | Task 3.4 CPU | Task 3.4a CPU | Task 3.4 allocation | Task 3.4a allocation |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 42 | 8 | 4 | 8.41 s | 8.88 s | 742 MiB | 802 MiB |
| −42 | 12 | 6 | 6.91 s | 6.92 s | 1,205 MiB | 1,316 MiB |
| −734282136 | 24 | 12 | 20.17 s | 17.94 s | 6,088 MiB | 6,314 MiB |

The 8-town case used about 6% more CPU. Allocation increased by 4–9% across these runs. The planning changes evaluate alternatives for in-use ships and retain bounded route and dependency forecasts for diagnostics. Shared observations, bounded search and reuse of the authoritative itinerary executor keep the extra work within the existing daily simulation.

## Design bounds

The search extends a shortlist of contiguous, compatible payload legs and retains shorter alternatives. Each NPC plan carries at most one commodity per planned leg and uses the existing four-port itinerary limit. An integrated capital proposal can pair one new upstream facility with transport for an existing downstream site. For a multi-output upstream recipe, the forecast charges the whole batch against the linked supply and checks that other output can fit in storage or reach a paying market. Fleet comparisons evaluate local improvements to current assignments within the company budget. Prices, supply and travel fit current observations and actual ownership. An earlier market quote or unexecuted alternative is an estimate. Manufacturing sales stay in the facility ledger, and the associated route's industrial contribution estimates the incremental value of that service.

## Editor checks

The Unity Editor and Windows Mono player are unavailable in Codex Cloud. These checks remain for the pinned local Editor and Windows Mono build.

1. Run the current EditMode and PlayMode assemblies. At 1366×768 and 1920×1080, inspect an NPC multi-stop ship in the ordinary view and confirm that the ordered ports and current voyage are readable and company controls are read-only.
2. In the Editor or development player, open **Pause → Economic diagnostics**. Verify current and queued itineraries, direct margin, the downstream contribution, FIFO cargo and facility dependencies. Change views and export a report. The committed day and revision should stay unchanged until **Advance one day** is pressed.
3. Save during a loaded NPC voyage with a pending reassignment, reload it through the host, and advance to a real dock. Verify visible progress, cargo and downstream deliveries during the transition.
4. Draft and run a mixed-cargo route for the player. Check the editor, stop commands, manual pause and the ordinary warehouse transfer controls. Verify that the development-only controls are hidden in the release player.

[Unity host verification instructions](UNITY.md)
