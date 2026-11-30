# Task 3.4 verification

Adaptive companies run on the ordinary regional trades, warehouse policies, voyages, construction and production. The [company mechanics](NPC_COMPANIES.md) explain the forecast and planning rules. The [save policy](SAVES.md) describes the schema change.

## Autonomous behavior

The deterministic [witness report](experiments/adaptive-companies-results.json) records actual transactions, market stocks, marginal quotes, candidate evaluations and verified account balances. Cases A–G use controlled economies with ordinary operations. Case H uses generated Sandbox runs.

| Case | Measured outcome |
| --- | --- |
| A · Competition | After the player established a profitable route, an NPC sold 28 Bread to the same market. The first sale increased public stock by four Bread and lowered the bid from 87 to 77 coins per whole good. Over the matched 48 days, the player's gross sales receipts fell from 1,723.076 to 861.538 coins. |
| B · Input supply | NPC deliveries brought 36 Flour to the player Bakery's market. The Bakery completed eight batches after starting with input shortages. It completed zero in the matched control. The shipments earned positive realized margin. |
| C · Structural investment | The NPC paid 34 coins for a Bakery on day 8, finished construction on day 10, then acquired and consumed 27 Flour and 27 Logs. It made and sold 54 Bread and paid 54 coins in wages. Actual household food purchases were recorded at that market. |
| D · Reservations and capacity | A rival saw the day-8 reservation. After expiry, the pending Bakery contributed an estimated 1.25 Bread per day. The rival's expected profit fell from 119.5302 to 21.73 coins per day. After completion, the review found demand covered and the rival did not build in the observed window. |
| E · Withdrawal and reassignment | The same company delivered Bread and Flour through concurrent profitable routes. The player closed the Bakery on day 16 and sold its 62 Flour reserve. The company withdrew the weakening Flour route on day 24, continued delivering Bread, and later redeployed the freed hull. |
| F · Temporary opportunity | An NPC redistributed 16 Bread from finite surplus stock using an existing hull. It committed no fixed investment. |
| G · Financial distress | The company started and ended with zero cash. It rejected the investment opportunities and made no purchases or construction payments. |
| H · Continuation | Checkpoints covered planning, voyages, reassignment, construction, actual production and reservations. Each save restored byte-for-byte and matched three further days. Seeds 42, −42 and 99 were exercised. |

The tests also cover suspended production resuming after households absorb excess stock, shipments from a factory to a different town, risk-sensitive selection, rotating merchant priority, hostile save edits and rollback of a staged day.

## Reproduce the checks

Run the repository verification commands in `AGENTS.md`, including the adaptive company witness. The `--adaptive-report` command can also inspect a generated world or a current local save without the Unity Editor.

## Executed checks

- .NET 10 locked restore and Release build completed with zero warnings and errors. The full solution run passed 926 of 927 cases. The remaining new test compared a factory's operating contribution to the whole company's margin. The corrected assertion reconciles the factory's own sales and wages and passed in a focused run against the same simulation code.
- All eight adaptive witnesses passed the committed report freshness check.
- Manual and itinerary Grand Commission runs succeeded with exact save/load. The idle control reached the day-720 deadline.
- The five-seed world-generation check covered reversed input enumeration and exact continuation. The ordinary expanding-economy report passed its freshness check over 29 comparisons and 5,220 primary world-days. The optional reinvestment report was regenerated with 12 comparisons and 4,380 primary world-days.
- The circulation report passed its freshness check across 80 worlds and 29,200 primary world-days. Its audits checked conservation, FIFO, reversed and culture-independent replay, and exact continuation for ordinary saves.
- All 69 Python tests, canonical content validation, 60 generated reference checks and the strict MkDocs build passed.
- Unity staging and staging freshness passed. The portable host exercised exact save, continuation and Retry for 8, 10 and 12 towns. It also compared developer stepping with the ordinary next-day command and parsed 67 Unity C# files.

## Performance

The comparison ran identical seeds and town counts in Sandbox against the Task 3.3 merge commit `325b27c` and Task 3.4. Each row covers 720 daily commits after eight warm-up days. Process CPU time excludes diagnostic generation and save/load. The baseline and adaptive worlds use the starting assets and behavior of their respective revisions.

| Seed | Towns | Task 3.3 CPU seconds | Task 3.4 CPU seconds | Allocated MiB, 3.3 → 3.4 |
| --- | ---: | ---: | ---: | ---: |
| 42 | 8 | 5.00 | 7.33 | 702 → 745 |
| −42 | 12 | 4.68 | 6.17 | 1,330 → 1,207 |
| −734282136 | 24 | 17.49 | 20.65 | 6,537 → 6,496 |

CPU time rose by about 18–47% in the sampled runs. The 24-town adaptive run ended with 19 ships and 19 private sites. Allocation figures are cumulative over the run. The regression suite separately covers 720-day runs with exact save/load checkpoints.

## Scope limits

- Support for a company's other factories uses local procurement and market-mediated supply. Linked production distributors can load owned output and sell it in a different town. Broader direct private freight and joint optimization of avoided input costs and recovered downstream output remain follow-up work.
- The company planner evaluates bounded one-commodity round trips and physical distributors. It estimates empty return costs in travel days and can reassign those hulls. General multi-stop NPC route optimization remains a future extension.
- Daily dockside ship actions rotate by company and hull. Local pooled warehouse actions retain the established port, owner and commodity order.
- Developer controls cover inspection, a deliberate day advance and export. Individual planner pause and forced company reviews remain deferred.
- Secondary asset sales, dismantling and salvage are deferred. [Roadmap](ROADMAP.md)

## Remaining Unity verification

Unity Editor and Windows Mono interaction are unavailable in this Cloud environment. Run the following locally in addition to the automated checks.

1. Start seed 42 Sandbox and inspect an established company's ships and factories from the map and Industry view. Confirm NPC assets remain read-only.
2. In an Editor or development build, open Pause → Economic diagnostics. Switch between company, market and opportunity views. Inspect a reservation and compare predicted returns with actual transactions. Confirm inspection leaves the day and revision unchanged.
3. Advance one day and export. Compare the diagnostic with the corresponding save. Reload during a voyage and during construction, then advance both copies and compare. Confirm the diagnostics controls are absent from a release player.
4. Repeat inspection at 1366×768 and 1920×1080 using all four text scales. Check the ordinary route planner and Grand Commission flow.
