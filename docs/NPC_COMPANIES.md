# Adaptive companies

NPC companies own physical ships, facilities and warehouses. Their commercial activity changes the same market stocks, prices and balances the player trades against. Companies can supply profitable input shortages, compete for the same customers, buy real capacity, and stop committing resources when a business weakens.

## Starting companies

Generated worlds contain small traders, established businesses and cash-heavy investors. Defaults place roughly one company per two towns. The baseline capital draw is 800–1200 coins with a 3–6-unit ship. The established cohort defaults to 45% and has 55% of the baseline cash draw, with eligible extra ships, industry or both according to starting preference. The investor cohort defaults to 15% and begins with 150% of the draw and the baseline fleet. Starting site stock is limited by the canonical recipe, physical capacity and configured number of batches. Its FIFO records identify the starting grant. Counts, caps, cohort proportions and assets can be changed through the same [world-generation configuration](WORLD_GENERATION.md), including worlds without companies.

Merchant, Industrial and Diversified profiles only bias initial specialization and candidate rankings. Each company draws bounded traits from the run seed and owner identity. Risk tolerance changes the evidence threshold, liquidity preference scales the operating reserve, adaptability changes the hurdle for retaining weak shipping operations, and exploration controls the score band for weighted selection. The company can operate industrial and shipping businesses together even when its initial profile favored one activity.

## Economic evidence and opportunities

The regional analysis pairs current market stock and quotes with measured flows over short, medium and long windows. Defaults are 8, 24 and 60 days. Four-day buckets retain totals and closing quote samples, with partial boundary buckets prorated. Purchases, sales, paid needs, actual industrial inputs, completed production and commercial deliveries have separate measures. Moving goods between a company's own stores creates neither new economic demand nor sale revenue. A shortage can remain visible even when production failed and actual allocated inputs were zero.

Potential demand describes modeled needs at feasible schedules. Effective demand considers purchasing power, payroll, operating settings and feasibility of the other inputs. Actual demand reflects observed consumption, including industrial use. Sustainable and pending supply estimates use installed capacity, input constraints, observed distribution and known commitments. Public stock on hand is separate from these flow estimates. Town market and household balances are distinct. Expected shipments, sales and installed or pending production contribute to forecasts through their relevant channels instead of all being treated as additional consumption.

A profitable stock discrepancy can justify a temporary voyage with an existing ship. Recurring commerce requires evidence of a continuing source and still-unserved destinations. A structural industrial candidate must show demand beyond existing and pending supply, executable input procurement, and a paying local market or a feasible shipment to other customers. Discovery follows known goods, canonical recipes, eligible sites and connected sea routes. Forecasts describe current conditions and observed history. Future player plans and random events remain outside the input data.

## Reviews and execution

A strategic checkpoint updates portfolio priorities, such as expanding commerce, strengthening production or preserving cash. A more frequent business review evaluates exact opportunities, using current finances, cash reserves, asset assignments and paid pending capital. The initial reviews are staggered. Default strategy and business intervals are 16 and 6 days respectively, and the initial commitment period is 16 days. Canonical configuration controls these intervals, bounded candidate and diagnostic counts, the investment hurdle, payback horizon, score weights, selection band and switching thresholds.

Shipment forecasts use marginal prices and exact quantity totals. The least-time sea path determines positioning and round-trip time, including an empty return. Market absorption and finite funds constrain traded quantity. Before departure, a ship can reduce a planned shipment to the largest currently profitable whole quantity. Industry forecasts combine a complete basket of replacement inputs, payroll, available demand and net selling proceeds. Both apply price-impact estimates and actual sale fees. Feasible candidates rank by expected incremental profit per day, payback, evidence and strategic preference. Seeded, score-weighted choice operates within a narrow near-best band. The company holds capital when none of the proposals clear its thresholds.

Companies compare expected results with realized business contributions. Ship margins come from executed sales after fees and FIFO cost. Factory contributions include actual wages and tracked sale proceeds from manufactured goods after their material cost and fees. Capital remains a separate account. A company can slow or pause an unproductive site and restart it when conditions improve. It configures procurement and sales through the one actual local warehouse, whose rules reserve inputs for operating sites. An assigned distribution ship can load from the factory's warehouse, sail and sell to a remote market. Its sales contribute to the linked factory's reported margin. A withdrawing ship reaches a real dock and may sell existing cargo to a paying market before it can take another assignment. Pending hulls complete and reposition using the same system as player ships.

The default two-day opportunity reservation applies to the exact route or industrial site and recipe. Reservations expire automatically. They reduce duplicate new commitments during adjacent reviews. Paid construction and estimates of committed shipping capacity provide the longer-lived signal. Observed and arriving shipments offset that capacity estimate before it reduces unmet demand. The player can pursue the same opportunity throughout. Daily automated ship priority rotates deterministically across companies and ships in a fleet. Manual decisions and actual arrivals keep their ordinary timing.

Company portfolios, assignments, bounded evidence and decisions, personality, review dates, reservations and selection state share the atomic regional commit and persist in [schema10 saves](SAVES.md). Current load validates controller identity, actual ownership and compatible assignments. NPCs use ordinary money, materials, FIFO and construction. Player-only Royal privileges and Grand Commission credit remain with the player.

## Inspection and scope

Select an NPC ship on the map or ship picker to inspect the company's visible fleet, routes, facilities, warehouses and pending vessels. The Industry view displays other companies' sites as read-only rows. Ordinary inspection presents observable operations. In the Unity Editor and development builds, open **Pause → Economic diagnostics** or use the button on the results screen. The Company, Regional markets and Opportunity reviews views display quantities, forecasts, observed production, score components, candidate blockers, reservations, current investments and review schedules. The **Advance one day** button invokes the ordinary full-day commit and marks the intervention in the host journal. **Export Run Report** creates the existing exact save/report pair beneath the host's local Exports directory.

The same observations and most recent bounded candidate records appear under `AdaptiveEconomy` in headless diagnostic JSON. From the repository root:

```text
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --adaptive-report --seed 42 --days 90
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --adaptive-report --save /path/to/run.save.json
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --npc-companies --check
```

The first command runs a Sandbox with no player orders and prints one snapshot. Optional `--config` selects a canonical generation configuration. The second inspects a valid current save at its existing day by default. The third checks the reproducible behavioral scenarios. See [Task 3.4 verification](TASK-3.4-VERIFICATION.md) for the measured results and remaining checks.

Secondary asset sales and dismantling remain [future proposals](ROADMAP.md). Autonomous input shipments supply the town market for local procurement, and linked output distributors deliver to paying markets. Broader private warehouse-to-warehouse freight remains outside this milestone. Current developer controls cover read-only inspection, single-day advance and export. Per-company planning overrides are deferred.
