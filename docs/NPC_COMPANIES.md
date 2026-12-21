# Adaptive companies

NPC companies own physical ships, facilities and warehouses. Their commercial activity changes the same market stocks, prices and balances the player trades against. Companies can supply profitable input shortages, compete for the same customers, buy real capacity, and stop committing resources when a business weakens.

## Starting companies

Generated worlds contain small traders, established businesses and cash-heavy investors. Defaults place roughly one company per two towns. The baseline capital draw is 800–1200 coins with a 3–6-unit ship. The established cohort defaults to 45% and has 55% of the baseline cash draw, with eligible extra ships, industry or both according to starting preference. The investor cohort defaults to 15% and begins with 150% of the draw and the baseline fleet. Starting site stock is limited by the canonical recipe, physical capacity and configured number of batches. Its FIFO records identify the starting grant. Counts, caps, cohort proportions and assets can be changed through the same [world-generation configuration](WORLD_GENERATION.md), including worlds without companies.

Merchant, Industrial and Diversified profiles only bias initial specialization and candidate rankings. Each company draws bounded traits from the run seed and owner identity. Risk tolerance changes the evidence threshold, liquidity preference scales the operating reserve, adaptability changes the hurdle for retaining weak shipping operations, and exploration controls the score band for weighted selection. The company can operate industrial and shipping businesses together even when its initial profile favored one activity.

## Economic evidence and opportunities

New runs use Model C. A visible bid may have no remaining depth. Discovery, current destination repricing, paired purchases, liquidation, production estimates and the dock executor use the ordinary acceptance limit. Commercial plans still estimate travel, repetition, repositioning, other deliveries and feasible returns. A planned voyage can reduce a planner's estimate without reserving any demand. Only the settled cargo changes stocks and cash. Private working capital includes purchases and wages across the company. Construction and public supply estimates can still fail before arrival.


The regional analysis pairs current market stock and quotes with measured flows over short, medium and long windows. Defaults are 8, 24 and 60 days. Four-day buckets retain totals and closing quote samples, with partial boundary buckets prorated. Purchases, sales, paid needs, actual industrial inputs, completed production and commercial deliveries have separate measures. Moving goods between a company's own stores creates neither new economic demand nor sale revenue. A shortage can remain visible even when production failed and actual allocated inputs were zero.

Potential demand describes modeled needs at feasible schedules. Effective demand considers purchasing power, payroll, operating settings and feasibility of the other inputs. Actual demand reflects observed consumption, including industrial use. Sustainable and pending supply estimates use installed capacity, input constraints, observed distribution and known commitments. Public stock on hand is separate from these flow estimates. Town market and household balances are distinct. Expected shipments, sales and installed or pending production contribute to forecasts through their relevant channels instead of all being treated as additional consumption.

A profitable stock discrepancy can justify a temporary voyage with an existing ship. Recurring commerce requires evidence of a continuing source and still-unserved destinations. A structural industrial candidate must show demand beyond existing and pending supply, executable input procurement, and a paying local market or a feasible shipment to other customers. Discovery follows known goods, canonical recipes, eligible sites and connected sea routes. Forecasts describe current conditions and observed history. Future player plans and random events remain outside the input data.

## Reviews and execution

A strategic checkpoint updates portfolio priorities, such as expanding commerce, strengthening production or preserving cash. A more frequent business review evaluates exact opportunities, using current finances, cash reserves, asset assignments and paid pending capital. The initial reviews are staggered. Default strategy and business intervals are 16 and 6 days respectively, and the initial commitment period is 16 days. Canonical configuration controls these intervals, bounded candidate and diagnostic counts, the investment hurdle, payback horizon, score weights, selection band and switching thresholds.

A bounded search extends promising connections with compatible outbound or return cargo. It compares complete cycles of up to four ports, including positioning, ballast legs, market absorption, finite cash at each order and peak cargo. Multiple commodities can travel on one itinerary. Two-port routes remain eligible. Reviews can resize shipments, add compatible stops, shorten a route or queue a replacement. A paired purchase checks the current destination's marginal bid, fees and ability to pay. A sale checks the carried FIFO cost. A company can clear aged cargo when the estimated cost of keeping it exceeds the loss on liquidation or when it withdraws from the business.

Factory estimates distinguish each facility's allocated input supply and spending from the residual capacity available to an additional plant. An operating-rate increase can use spare resources after the other facilities' allocations. Reduced production preserves the existing priority and supply allocation.

A company can load material from an owned warehouse or buy it at a market, carry it by sea and unload it at an owned downstream warehouse. Warehouse policies reserve operating inputs and freight loads, and take physically loaded inbound freight into account when ordering buffers. Warehouse-to-warehouse transfers keep the original FIFO slices and carry zero cash. An upstream construction proposal can bundle a paid facility with a ship assignment when a downstream site can turn the delivered material into paid sales or save genuine procurement costs. Forecasts track the downstream contribution separately from direct market-to-market margins. Manufacturing sales and expenses reconcile with the producing facilities and company accounts.

Fleet reviews compare a route's estimated contribution and observed trade margin with the alternatives for its hull. Minimum commitments, delayed revenue from positioning, risk and cargo obligations set the improvement required to switch. A queued assignment preserves existing voyages and deliveries until it can take effect at an actual dock. A company can also commission a ship where the expected return warrants the payment. Companies can slow or pause production, then recover after sustained positive evidence.

The default two-day opportunity reservation applies to the exact route or industrial site and recipe. Reservations expire automatically. They reduce duplicate new commitments during adjacent reviews. Paid construction and estimates of committed shipping capacity provide the longer-lived signal. Observed and arriving shipments offset that capacity estimate before it reduces unmet demand. The player can pursue the same opportunity throughout. Daily automated ship priority rotates deterministically across companies and ships in a fleet. Manual decisions and actual arrivals keep their ordinary timing.

Company portfolios, assignments, bounded evidence and decisions, personality, review dates, reservations and selection state share the atomic regional commit and persist in [current saves](SAVES.md). Current load validates controller identity, actual ownership and compatible assignments. NPCs use ordinary money, materials, FIFO and construction. Player-only Royal privileges and Grand Commission credit remain with the player.

## Inspection and scope

Select an NPC ship on the map or ship picker to inspect the company's visible fleet, routes, facilities, warehouses and pending vessels. The Industry view displays other companies' sites as read-only rows. Ordinary inspection presents observable operations. In the Unity Editor and development builds, open **Pause → Economic diagnostics** or use the button on the results screen. The Company, Regional markets and Opportunity reviews views display quantities, forecasts, observed production, score components, candidate blockers, reservations, current investments and review schedules. The **Advance one day** button invokes the ordinary full-day commit and marks the intervention in the host journal. **Export Run Report** creates the existing exact save/report pair beneath the host's local Exports directory.

The same observations and most recent bounded candidate records appear under `AdaptiveEconomy` in headless diagnostic JSON. From the repository root:

```text
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --adaptive-report --seed 42 --days 90
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --adaptive-report --save /path/to/run.save.json
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --npc-companies --check
dotnet run --project samples/SaltAndLedger.Demo -c Release -- data/content.json --adaptive-logistics --check
```

The first command runs a Sandbox with no player orders and prints one snapshot. Optional `--config` selects a canonical generation configuration. The second inspects a valid current save at its existing day by default. The last two check the reproducible company and logistics scenarios. [Task 3.4 verification](TASK-3.4-VERIFICATION.md) · [Task 3.4a verification](TASK-3.4a-VERIFICATION.md)

Developer controls cover read-only inspection, single-day advance and export. Per-company planning overrides, secondary asset sales and dismantling remain deferred. [Roadmap](ROADMAP.md)

## Paid procurement and private modes

A company can compare a missing construction line with an ordinary trading opportunity. The bounded search inspects paid stock and enabled public processors, including the inputs that would make production possible. A quote allows four dependency edges, up to 24 transport legs and 64 supply requests. A final availability check considers all bill lines together. It reserves no output and applies no proceeds from hoped-for sales to working capital.

Only a commercially acceptable first leg can enter the normal route system. The ship still has to make each purchase and find a paying market on arrival. Later reviews can revise the plan and the sale of an input gives no right to the resulting product. A paid voyage can still settle after a project loses its appeal. Search uses a bounded supplier choice and a short, conditional estimate of staffed production, so rejection does not establish impossibility.

Private companies may choose one compatible mode for an owned facility at review. Changes take effect at the next production boundary. Opening mode order and the controls on player and public sites are unchanged.
