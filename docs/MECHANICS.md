# Exact mechanics contracts

These contracts describe the supported current v3 economy. Prototype worlds and old save schemas are retired. Canonical recipe definitions come from the generated reference; mutable-world rules remain explicit below and in the focused subsystem documents.

## Current markets and labour

New Sandbox and Grand Commission worlds use **Model C**, settlement version 1. Run identity records the ten-day replenishment horizon and local income policy. Model A is the closed 3.5a market wallet. B tests removal of the ordinary gross cash veto in isolation, issuing only the uncovered amount at settlement. The [cash flow map](experiments/task-3.5b/SETTLEMENT.md) defines each payer and the [demand calculation](experiments/task-3.5b/DEMAND.md) describes the limits and examples.

For each current C offer, allocate affordable household uses across substitutes, feasible industrial uses and eligible one-off material needs. Count stock and binding deliveries once. A positive bid can coexist with zero remaining demand. Local sales cannot round up. A ship may deliver the final whole crate into a positive supported fraction. It must fit in the market. That excess covers future needs, including competing substitutes. No speculative route reserves a buyer. Acceptance is recomputed against the actual snapshot, including earlier dock actions in the same day.

Before allocating workers, cap each public request at useful work with mandatory material, joint headroom and reachable local or export demand. Public industrial pay enters household cash directly. Public and private jobs compete in one labour market. Private sites still bid from a finite employer budget across towns. Actual assignments earn the whole scheduled wage even on a later blockage. Next-day wage pressure uses these funded requests.

Model C separates prospective orders from work the town can do today. A missing input still attracts deliveries. Before hiring, the town checks which public producers can actually supply their share of each household basket, including projected imports. If a site is physically blocked or can work only part of its requested shift, its unfilled household share becomes available once to local substitutes in the receiving town. Each affected town replans in settlement order against one shared inventory. Substitutes draw from the same remaining reference value within their category. Existing stock, binding deliveries, industrial inputs and other specific orders keep their original treatment. No extra payroll or shipment occurs during planning.

### Household income and orders

Standard new games use C0, zero local income. The isolated C3 development build uses 0.16 coins per resident-day. Both use Model C. The [milestone assessment](TASK-3.5c-VERIFICATION.md) records why the positive rate remains experimental.

At each daily transition, the population at the opening boundary earns local income once. The credit follows the fiscal review and precedes industrial payroll and shopping. Multiply the opening count by the run's fixed rate in ten-thousandths of a coin. It applies to every resident, employed or otherwise. On D0 there is no credit. Migrants and growth change the next day's payment. An instant trade, a preview, a reload and terminal freeze cannot issue it. This income creates no jobs, productive work, stock, wage bids or employment credit.

The household forecast starts with the actual balance once. Add the floor of mean daily observed wages times the horizon, then add the known rate times current residents times the unpaid days. A committed snapshot looks forward ten days. During the day, once the credit is already in cash, only nine further credits belong to that horizon. The forecast shares one wallet and accounts for substitutes together. It can support a delivery to an empty shelf even at zero current savings. Current shopping requires real cash and available goods. An offer may shrink if a rival arrives first.

The replenishment horizon measures town requirements independently of the player's commission timer. As with predicted wages and scheduled production, it stays at ten days near the deadline. The projection is conditional on continued trade. A terminal snapshot is frozen and issues no further money.

## Atomic regional operations

RegionalWorldState alone owns every account, physical store, ship, schedule, construction, policy and objective. Commands validate first, stage changes privately and commit one immutable snapshot. Exceptional failure rolls back all fields and earlier staged daily attempts. Expected stock/funds/capacity shortages are completed outcomes. A changed command increments revision; rejected/no-op commands preserve the snapshot. Instant commands never advance time, and previews require the exact snapshot.

AdvanceDay runs company planning, automated ships, private procurement, due four-day fiscal review, public production by port/priority/ID, private production, private sales, consumption by port/kind/ID, welfare/population and next-day quote parameters, voyages, due construction, then opportunity progression. When adaptive companies are present, automated ship order rotates by day across companies and across each company's fleet. Ordinary manual actions and physical voyage dates retain their existing semantics. Every phase reads earlier staged results. The final staged commit records bounded aggregate observations and evaluates objectives.

## Production, construction and storage

The daily catalogue in data/content.json supplies all physical coefficients. At the start of the production phase private jobs share each employer budget across towns in priority order, then share local workers by descending premium and proportional funded demand. Stable job ID prefixes assign indivisible worker ticks. Prefix differences of the payer's payroll determine actual subcoin debits. Staff receive pay even on blocked days. No separate recurring service jobs are assumed.

Private sites share one physical/FIFO company pool per town, with individual schedules, enabled states, operating rates, priorities and production counters. Pool capacity sums granted/paid sites including pending ones. Same-recipe output ceilings sum operational sites including disabled ones, never pending sites. Private production runs by ordinal port, High/Normal/Low priority, then ordinal facility ID, reading fresh shared stock.

Enabled rate from 0 to 100 scales requested work once. Each worker-day and full recipe-day has 1,000,000 ticks. Tomorrow's pending recipe replaces the active mode on its next production step. The feasible fraction respects hires, mandatory inputs, output ceilings and net storage. Cumulative prefixes round inputs up and outputs down on the selected recipe. A blocked site gains no capacity credit. Public production precedes private production by town, descending priority and ordinal ID. Ranch output requires room for both Meat and Hides.

For an optional input use at most the available amount and the full coefficient times base work. Yield increases only the first output. Throughput also increases every mandatory input and secondary output. A bounded search tests additional headroom. Off declines and On accepts feasible usage. Auto requires strictly positive incremental value based on local executable quotes, replacement cost and observable demand. These are estimates. Track actual sales separately.

Each actual pool owns one warehouse policy, independent of factory controls. Per-good Buy target/maximum marginal price and Sell reserve/minimum marginal price use exact local units; zero price means unrestricted. Both enabled requires BuyTarget<=SellReserve, preventing buying from directly generating sellable surplus. Known goods need not appear in local recipes. Targets/reserves cannot exceed actual capacity. Cash reserve limits buying, not wages. New warehouse rules are all off. Buying precedes private production and selling follows it, with at most one transaction per good per phase in stable port/owner/good order. Ordinary exact prices, capacity, finite cash, FIFO, commercial fees and net-sale objective history apply; counters belong to the pool. No input reservation or hidden replenishment is introduced.

A construction bill combines the complete kit and the industry cash amount. Private orders use local company materials first, buying any available shortage at the market ask. Paid materials enter the asset receipt exactly once. Ascension 0 builds immediately. Ascension 1 pays on D, completes after voyages on D+2 and first produces on D+3. Paid pending storage can trade immediately. Ship orders take four days.

## Physical shipping

Direct lanes have positive integer distances and speeds. Navigation chooses the least-time connected path, with ordinal path tie-breaking; duration is the sum of ceiling(edge distance/speed) for its individual lanes. Intermediate passage grants no dock, trade or visit. Rendering never determines travel. Departure consumes no day; each AdvanceDay decrements voyage once. Committed arrival permits immediate dockside commands. A remote quote is informational. Enabled automation blocks mixed manual ship commands; pausing preserves cargo, voyage and progress.

Current player itineraries and NPC research policies use the same ordinary trade/transfer/departure paths. See [automation](AUTOMATION.md). Fleet construction consumes real local Planks and payments; pending plus completed owned ships cannot exceed the configured fleet limit (three by default).

## Exact inventory-edge pricing

### Values belong to inventory transitions

Define transition `n` as the edge between market stocks `n` and `n - 1`, for `1 <= n <= int.MaxValue`. Both directions use that same edge, avoiding a buy/sell mismatch caused by evaluating two different stock boundaries.

The exact rational reference values are:

```text
K = max(1, floor(T / 4))
Linear:   R(n) = P + k * (T - n) / T
Scarcity: R(n) = P + k * (T - n) / T + 3 * k * max(K - n, 0) / K

Ask(n) = clamp(floor(R(n)) + h, L, U)
Bid(n) = clamp(floor(R(n)) - h, L, U)
```

The divisions in `R` are exact rational operations; sum the terms before taking the mathematical floor. Floor means rounding toward negative infinity, including when abundant stock makes the raw value negative. It is not C# truncation toward zero. `clamp(x, L, U)` limits the final side price to the inclusive bounds. This keeps every executable marginal price positive and representable as `long`, even when an intermediate reference value or spread operation exceeds that range.

The scarcity model equals the linear model at and above `K`. Below `K`, its additional term increases the slope of the scarcity response. The unrounded curve is continuous at the knee; integer prices still form steps, and the slope change can make late purchases much more expensive. For targets below 8, `K == 1` and no executable edge lies below the knee, so both dynamic models coincide. The knee fraction and coefficient 3 are explicit provisional hypotheses, not independently tunable hidden state.

The spread parameter is a per-side adjustment, not a promised observed bid/ask gap. Clamping each side can compress it, including to zero when both sides reach the same floor or ceiling. On the same edge `Ask(n) >= Bid(n) > 0`. Both side prices are nonincreasing as `n` increases. At a current stock `S`, the next purchase uses `Ask(S)`, while the next sale uses `Bid(S + 1)`; these are different adjacent edges.

### Quantity totals and performance

For a purchase of `Q` from market stock `S`, sum `Ask(n)` for edges `S, S - 1, ..., S - Q + 1`. For a sale, sum `Bid(n)` for edges `S + 1, S + 2, ..., S + Q`. Each unit is priced at its own transition; multiplying the initial marginal quote by `Q` is generally incorrect.

The calculator uses `BigInteger` intermediates, at most two affine curve segments, analytic intersections with price bounds, and a logarithmic Euclidean floor-sum calculation. It does not iterate once per unit, per stock level, or per distinct price. Requested quantities can reach `int.MaxValue`; the complete total must still fit a positive `long`, and an unrepresentable total throws `OverflowException`. Mathematical intermediates crossing `long` bounds are permitted; public prices, totals, balances, and quantities remain bounded.

The pure `InventoryPricing.PriceAtEdge(direction, upperStock)` and `Quote(direction, marketStock, quantity)` methods expose the same curve calculation for experiments. They know no trader stock or cash. A pure `Quote` purchase beyond market stock throws `ArgumentOutOfRangeException`; a sale beyond maximum market stock throws `OverflowException`. Use the world's `PreviewTrade` to obtain normal stock/funds rejection outcomes rather than calling this lower-level price calculator directly.

Reversing a purchase crosses the same edges at bids no greater than the asks paid. Any closed sequence returning market stock to its starting value crosses each edge equally often in both directions, so it cannot increase trader cash without an intervening economic change. Splitting a purchase or sale preserves its exact total when no other trade, production, or configuration change intervenes. Flooring each edge before summation and clamping both directions on that edge preserve these properties. These are accounting/no-arbitrage contracts for one local market. Transport between differently priced markets and intervening production can create profitable opportunities; these tests do not establish their balance.

## Read-only quotes and previews

`WorldSnapshot.GetMarketQuote(goodId)` derives a `MarketPrice` from that snapshot's inventory and immutable configuration. It exposes `GoodId`, `MarketStock`, and nullable marginal `Bid` and `Ask`. At zero market stock, `Ask` is null; at `int.MaxValue` market stock, `Bid` is null. These nulls describe impossible market stock movements. A displayed marginal price does not promise that the trader has goods/cash, that the market can pay, or that the receiving account has capacity.

`WorldSnapshot.PreviewTrade(command)` returns the same structured `TradeAttempt` calculation used by execution, without changing stock, balances, controls, or tick. It includes stock/funds rejection when appropriate and throws for invalid references, missing market configuration, or trade arithmetic failure just as execution does. In a preview, `Traded`, executed quantity/amount, and before/after balances describe what would happen, not a completed transfer. A successful preview matches a subsequent trade calculated against the same state. It evaluates one trade, not the complete tick: tick overflow or a later production failure can still abort `Step`. Earlier trades in a step can also change the state seen by a later trade, so a preview is not a reservation or a promise about a future step.

`TradingConfiguration.Quotes` holds configurations, not cached current prices. `MarketQuote.IsFixed` identifies the baseline; `Pricing` is null for fixed quotes. The fixed-only `MarketQuote.Bid` and `Ask` properties are available for fixed configurations only and throw `InvalidOperationException` for dynamic ones. Use the snapshot quote API for current marginal prices. Historical snapshots continue to derive historical prices after the live world moves on.

Production consumes market logs and adds market planks. The committed snapshot derives prices from the resulting stock, so consuming logs can raise their quotes and producing planks can lower theirs, subject to rounding and bounds. Prices do not change solely because the tick advances. There is no separate price clock, asynchronous update, demand state, or mutable price cache.

## Trading commands and outcomes

The scale-one low-level fixtures and Model A use the cash checks below. In C the shared calculator checks the supported sale limit and reports `InsufficientDemand` if an exact sale exceeds it. In B an otherwise eligible sale always clears the cash check. In every model the company must fund its purchases.

`TradeCommand(direction, goodId, quantity)` requests a positive `int` quantity. Commands are immediate all-or-nothing requests for one step, with no partial fills, reservations, persistent orders, or queues.

After validating all command references, fixed-price trades use this order: compute `checked(quantity * unitPrice)`, check seller stock, check buyer cash, then check all resulting inventories and cash balances. A fixed total overflow therefore throws even if stock or cash would also be insufficient.

Dynamic trades check the seller's stock before pricing. An insufficient-stock request returns the appropriate rejection with no price calculation (`Price == null`). A fully stocked sale that would exceed the market's `int.MaxValue` stock throws before pricing, since no corresponding inventory transition exists. Otherwise calculate the complete marginal total, check buyer cash, and check all remaining receiver/account limits before applying anything. This explicit precedence change avoids quoting nonexistent dynamic transitions. For both modes, seller stock takes precedence over buyer cash, and exact stock/affordability are sufficient.

Each trade calculates both resulting inventories and both cash balances before applying any changes. Stock or cash insufficiency is a normal rejection; an unrepresentable total or receiver balance remains exceptional. A priced but unaffordable dynamic request retains its full proposed price breakdown even though it executes nothing.

| `TradeOutcome` | Meaning |
| --- | --- |
| `Traded` | Entire requested goods and money transfer succeeded |
| `InsufficientMarketInventory` | Market cannot supply the requested purchase |
| `InsufficientTraderInventory` | Trader cannot supply the requested sale |
| `InsufficientTraderFunds` | Trader cannot afford the purchase at ask |
| `InsufficientMarketFunds` | Market cannot afford the sale at bid |

The four insufficient-resource outcomes leave both participants unchanged for that attempt. Later commands still execute and the tick can commit. Exact stock and exact affordability are sufficient; balances may reach zero. All models conserve the traded quantity. A also conserves combined cash. Production is a separate recipe transformation and is not included in goods-conservation claims.

## Historical inventory costs and committed events

Accounting shares the staged regional operation. `AccountingSnapshot` contains company aggregates and the open cost lots of `ship:<id>` and `company:<owner>:<port>` stores. Public market goods do not carry a company acquisition basis; the price actually paid when buying them creates one. Accounting observes actual successful changes through the existing economic operations and does not authorize a different price or transfer.

### FIFO and exact remainder allocation

FIFO is **receipt order within each store and commodity**. A purchase appends a new lot with its executed quantity and exact paid total. A transfer removes source FIFO slices and appends those preserved slices to the destination's queue, after stock already there. It does not sort the destination by original acquisition ID. A partial sale or production input withdrawal consumes the earliest available slices at that store.

For a lot with original quantity `Q`, original paid/material cost `C`, and the still-held interval `[s, s + q)`, its cost is:

```text
prefix(k) = floor(C * k / Q)
sliceCost(s, q) = prefix(s + q) - prefix(s)
```

`C` is nonnegative. Exact `BigInteger` intermediates evaluate the products/divisions; public costs and cumulative expenditure are checked `long` values. Lot and inventory quantities retain checked bounds. Transfer slices keep the original `Q`, `C`, start offset, ID, origin, and provenance. They are never re-averaged with a new denominator. Dividing, moving, and later selling a lot therefore releases exactly its original cost across the complete quantity.

Purchases, grants, and manufacture have distinct origins. A starter grant has zero **paid** basis and explicit charter/initial provenance; it is not claimed to have zero market value. Manufactured lots retain their canonical recipe and originating facility through transfers and sales. A production event also records consumed slices, so the actual input provenance can be audited in the committed journal. Only still-open lots remain in current accounting state.

### Transformations and capital

Successful private production consumes the actual mandatory and optional quantities. Each output inherits a deterministic share of the consumed FIFO basis. The original slice intervals determine every partial transfer. Employer wages remain expense.

Outputs are appended as manufactured lots. Full input material cost equals full output material cost. Extraction has no modeled material expenditure and hence zero material basis, while retaining manufactured/recipe provenance. Production wages and commercial service fees are real expenses recorded separately, not capitalized into these lots. Unmodeled fuel or depreciation is never invented.

Construction transfers cash to the town and increments `ConstructionExpenditure`. It creates no inventory basis, sale revenue, or repeated per-unit capital charge. A granted starter facility is marked `IsStarterAsset` with provenance and produces no construction expenditure. Blueprint construction cost is a current replacement quote, not a resale or liquidation value.

### Financial reconciliation and history

For each company, every committed regional snapshot preserves:

```text
Cash = InitialCash + SalesRevenue + MintReceipts + RewardReceipts - InventoryPurchases
     - ConstructionExpenditure - WagesPaid - FeesPaid - PublicCommissionExpenditure - ProjectExpenditure
InventoryPurchases = CostOfGoodsSold + HeldInventoryCost + MintMaterialCost + ProjectMaterialCost
RealizedGrossMargin = SalesRevenue - CostOfGoodsSold
OperatingSurplusAfterWages = RealizedGrossMargin - WagesPaid
OperatingSurplusAfterExpenses = OperatingSurplusAfterWages - FeesPaid
HeldGoods = Granted + Purchased + Produced - Consumed - Sold - Surrendered
```

The physical formula applies independently to each commodity. Transfers cancel within the company. The material-cost equality includes transformation reallocations and excludes capital, wages and fees. Wages are expensed immediately, including those for goods still held; operating surplus after wages is not matched full-cost profit. The implementation checks the basis identity when constructing company financial snapshots; experiments additionally reconcile actual cash and physical stores. Regional money includes civic or market balances, households, companies and the treasury. All-account money adds free authority cash and reserved escrow. Count each firm once, including ships sharing that account. The model-specific identities below apply.

`RegionalResult.EconomicEvents` returns the current operation's committed purchases, sales, physical transfers, private production, construction payments and delayed construction completions. A completion event has zero cash, quantity and allocated cost; only the order contributes capital expenditure. Events carry committed day/revision, company, source/destination owner/store, port, relevant good and quantity, actual cash total and signed company change, allocated cost, recipe/facility, and gross consumed/produced cost slices as appropriate. Initial grant provenance is retained in initial lots and facility configuration. A host can retain a bounded journal without becoming an authority.

Rejected commands leave lots, aggregates, snapshot identity, and revision unchanged. Exceptional failure discards all staged accounting and all other world changes, including earlier actions in the same chain/day. Cost or aggregate overflow is exceptional, not permission to lose attribution. World snapshots retain current lots and aggregates, not an immutable copy of every past transaction. The amount of open-lot state can grow with unsold acquisitions; historical event count alone does not grow it.

Material gross margin excludes wages and service fees; reports show these actual expenses separately. Other freight, overhead, financing and capital depreciation remain unmodeled. Held material basis is historical expenditure still attached to goods, not a current quote, predicted sale value or realized profit.

## Current run outcomes

Grand Commission is the sole scored challenge. Four typed drafted goals and100 liquid company coins must hold together by the configured deadline (day720 by default). Evaluation follows each atomic operation; success takes precedence on the deadline. Success/failure/abandonment freezes mutations. Sandbox has no deadline or score. Retry recreates the complete immutable identity; [schema 13 saves](SAVES.md) restore exact state without stepping.

One solvency point per10 coins is capped at100; victory adds1000; remaining-day points are10 per day capped at600. Grand Commission objective points are specified below. Starting grants are real endowments with zero paid basis, not fictitious purchases or earned profit.

## Expanding Economy v3 quantitative and monetary contracts

Small fixed-price fixtures can use scale1. Current v3 uses 10,000 physical subunits per good and 10,000 monetary subunits per coin. `int` stock remains bounded at 2,147,483,647 subunits; each cash balance is a checked nonnegative `long`. Complete recipe inputs/outputs and capacities scale once. Ship trades/transfers require whole-unit multiples; household retail and local warehouse stock may be fractional. The [v3 guide](EXPANDING_ECONOMY.md#exact-quantities-and-money) specifies examples and limits.

The local workforce is half of population rounded down. The base daily wage is 0.50 coin. With pressure p equal to funded jobs divided by workers, the target wage factor is 1 + (p - 1) times 0.40 below parity or 1.50 otherwise. Move at most 0.05 daily inside 0.60 to 2.50. With no workers the factor holds. Bids may add up to 20%.

Households may spend their opening savings plus local income, earned wages and net transfers. Buy 0.16 Food satisfaction per resident, then 0.04 Everyday. Satisfaction equals actual quantity times the reference price. Rank within category by ask divided by reference, then catalogue ordinal. Cap each offer at two thirds of the stage target on pass one and release the cap on pass two. Carry a remainder only if it is below every available increment and the next increment is affordable. A real failure blocks extras. After both floors, split remaining cash by unmet A8 desires using cumulative floor differences. Each category retains unused money in savings.

Wealth starts at prosperity divided by 20. After 28 prior days, take daily means of recurring local income plus actual wages per head a, savings per head s and capped Food and Everyday coverages f and e. Use round(clamp(1 + 4*(a/0.20 - 1) + min(1,s/1.40),0,5)*min(f,e),3) tomorrow. Convert to objective prosperity by multiplying by twenty and flooring. Fee receipts, relief and migration transfers do not enter earnings. The wages-only diagnostic holds the observed savings and coverage fixed and omits the local earnings term on that same trajectory. Keep six paid Food observations for objectives. Review seven consecutive days at 95% Food, 85% Everyday and 90% employment. Healthy towns with funded openings may grow at up to 0.001 per day. Distressed movers carry proportional savings toward healthy openings with no worse basic coverage, most openings then ordinal ID, at up to 0.02 per review. Track fractional residents. Healthy voluntary departures are zero.

Pricing uses the same edge formulas above, with inventory target scaled and numeric price ratios unchanged. The first marginal rate is money-subunits per goods-subunit, equivalent numerically to coins/whole-good; exact total comes from the complete edge sum. Positive minimum cost, same-edge ask/bid ordering, bulk/split identity and unchanged-model reversal bounds apply at subunit resolution. No binary floating-point authoritative quantity, per-subunit loop or repeated conversion rounding is introduced.

All-account money equals its opening value plus Mint issuance and net settlement. In C net settlement is gross ordinary payouts plus public industrial wages plus local income less actual household retail and firm market purchases, including kit materials. In A it is zero. In B it equals cumulative uncovered gross bills. Regional money changes by the same amounts plus net external receipts. Handling is split within gross. Local civic funds receive their share of fees, paid construction cash after labour and project cash. Retail and market purchases leave tracked circulation. A finite authority remains responsible for contracts and the Crown remains responsible for funded public works.

All player industry kinds, multiple same-kind sites, whole physical ship orders, finite outside contracts, public Mint ownership/reserve, shipwright materials/labor/timing and reference Company Value use the exact authored tables in [Expanding Economy](EXPANDING_ECONOMY.md). Private construction preserves Ascension 0/1. Public Mint and ship orders use separate four-day deadlines and complete after voyages with the ordinary pending-construction phase. Mint/contract/manual development previews bind the same snapshot as execution. A rejected ordinary shortage retains state identity; exceptional failure rolls back the complete operation.

FIFO slices retain `floor(C*end/Q)-floor(C*start/Q)` in raw subunits. Company wages are expense, not capitalized material basis. Mint receipts and surrendered-metal material basis are separate from sale gross margin; public commission payments are separate from privately owned capital. Pending ship/facility capital is counted once in Company Value until replaced by completed reference assets. Values use stable reference prices, not mutable local bids or fictional liquidation proceeds.

The current schema retains per-recipe physical prefixes and pending modes, payroll and savings windows, fractional residuals, active and pending routes, opportunity terms, investment receipts, stock and costs. See [saves](SAVES.md).

## Grand Commission draft and objective contracts

Grand Commission draft version 2 uses the current generator and the same economy as Sandbox. Each of four categories contributes one mandatory card.

Victory requires all four selected cards currently met, company cash at least 1,000,000 monetary subunits (100 coins), and day at most the configured deadline (720 by default). Final-day success is evaluated before deadline failure. Existing terminal mutation guards apply to success, failure and abandonment. Net town/good supply is exact player-company sales minus purchases across ship and private warehouse market paths. Buybacks can reverse it; previews, NPC trades and private transfers cannot manufacture it. First docks and actual arrivals count toward bounded per-owned-ship visits; a commissioned second ship must reach a second town. Failed atomic operations publish no history.

For A New Industry the same identified Mill and Bakery must operate in different towns and each must have completed paid production. Named commodity goals still require their specific outputs. Welfare goals use the shared Food basket.

The authored thresholds and stream algorithm are in [Grand Commission](GRAND_COMMISSION.md). Current schema 13 restores the resolved plan and bounded history without reevaluation. Retry reconstructs the same complete identity from day zero.

## Ordered cargo itinerary contract

`CargoItineraryPolicy` version 1 applies only to player ships with explicit v3, pooled storage and `RunIdentity.ItineraryVersion == 1`. It contains 2–4 unique connected port stops, 1–8 commands per stop and at most 24 total. Each immutable command chooses BuyFromMarket, SellToMarket, LoadFromCompanyTownStock, UnloadToCompanyTownStock or DeliverContract, a known good, positive whole-cargo maximum/minimum, and Skip or Wait below minimum. Buy/sell use the ordinary exact quote and finite accounts; transfers use the ordinary matching dock/owner/store path and move original FIFO slices without payment. The full user-facing limits and example are in [Automation](AUTOMATION.md#ordered-cargo-itineraries).

Policy validation is structural: an owned company warehouse need not exist at a planned stop. Assignment, preview, execution and schema 13 restoration accept such future logistics. Missing company storage is a normal `MissingCompanyStock` Skip/Wait blocker, never an exception or permission to create assets. Existing cargo/space constraints can take precedence. Once ordinary construction creates the real owned store, the unchanged instruction uses it. Structural route and actual-store accounting validation remain strict.

An instruction selects the largest qualifying whole quantity, executes once per visit and advances, including a partial quantity above minimum. It is not a hold target or a retry-until-maximum order. Skip advances with no transaction; Wait retains the exact action and stops the chain. Unmentioned mixed cargo remains aboard. Each staged action reevaluates current stock, capacity, buyer demand, applicable cash, marginal threshold, purchase reserve/cap and warehouse reserve. No action executes remotely or grants public/private inventory interchangeably.

A `DeliverContract` instruction stays bound to its named good when a multi-material contract advances. A fulfilled line, an ended contract or a contract that has left retained history causes a skip even under Wait. This consumes one operation and moves no goods or money. The route and its progress remain valid across save and reload. To deliver a different good, edit the instruction. A temporary shortage on a live, unfulfilled line still follows the chosen Skip or Wait policy.

The authoritative `CargoItineraryProgress` retains stop/action, cycle, last decision/reason/quantity, and OperationsDay/OperationsUsed. Successful actions, skips and departure each consume one of eight per ship per day. Wait/paused/sailing inspection consumes no operation budget; recording a changed last decision can still commit one revision. Repeated dockside calls and restore cannot reset the budget. ActionIndex equal to command count means ready to depart; departure advances to the next stop/action zero and increments cycle only when leaving the last listed stop. That cycle counts policy passes, not necessarily full circuits from an initially middle-stop application. Travel uses normal days and cannot loop instantly.

`ConfigureItinerary` is snapshot-bound and passive. Replacement requires disabled automation, an actual dock in the proposed plan, and an old cursor at zero or after every stop command. Any already-consumed current-day itinerary budget also prevents replacement until the next day. Equivalent policy content retains cursor and budget. Pausing preserves the ship's voyage/cargo; enabling requires its next stop or the corresponding incoming route. Manual relocation remains paused and cannot forge itinerary arrival. The active market, industrial and itinerary policies are mutually exclusive. All progress, accounting and last-decision changes share the existing atomic world commit; a later exception restores the entire old state.

Current RunIdentity defaults to itinerary version1 and includes it in comparisons. Schema 13 restores bounded typed policy/cursor/budget alongside exact cargo and FIFO, rejecting inconsistent indices, goods, stores, modes or enabled locations before returning a world. Retry recreates the initial identity and terminal saves remain frozen.

## Economic circulation revision 1

New modern v3 identity selects economic rules1 (generator4/content4, storage2, itinerary1). Explicit revision0 research controls are diagnostic only. The [complete circulation contract](ECONOMIC_CIRCULATION_REVIEW.md#revision-1-contracts) describes the original A transfers. These include a 2% ordinary company sale handling fee with cumulative per-company/town floor rounding and market/household split and a four-day fiscal review. C retains available-food relief and has no municipal payroll levy. Gross market affordability applies in A. Exact prices and material FIFO apply in every model. Fees are separate company expenses and household service receipts, never production wages.

The fiscal review follows procurement. A and B protect ready payroll. In C no public payroll claim remains, so the four-day review can only fund bounded relief from civic resources. The essential reserve uses the same local basket calculation and output availability. No missing supply triggers a payment.

Coverage estimates are market signals. Actual household purchases always require physical stock and household cash.

## Contract and project lifecycle

The [opportunity board](CONTRACTS_PROJECTS.md) belongs to the same atomic regional owner. Acceptance reserves the full finite external payment, with reservation cash counted outside the regional boundary and inside all-account cash. Contract delivery transfers actual docked whole cargo to the named town (royal exports are a physical sink), releases exact FIFO sale basis and transfers reserved cash once. Only paid contract execution updates its obligation; ordinary sales and previews do not. Completion rewards have separate RewardReceipts, and project cash/materials have separate ProjectExpenditure/ProjectMaterialCost.

Daily evidence follows actual public production and paid consumption. Industrial progress requires successful paid work at the named facility and sufficient unused delivered-input credit. Relief requires sufficiently fulfilled paid essential food observations and sufficient unused player-contribution credit. Individual recurring windows are inclusive and cannot be supplied early. Missed windows/deadlines fail the remaining commitment, return unspent reservation to its account and retain valid past delivery receipts.

Project contributions consume real cargo or local company stock and pay the town. Completion installs only its funded permanent asset. Public industries retain canonical recipes, intervals, input consumption, wage payer and structural production constraints; first production waits a full interval. Depots add finite capacity to the one company/town FIFO store without producing goods. Exact save continuation retains all progress, reservations, infrastructure and bounded ordinary history. Privileges affect actual fee calculation; active permits never bypass structural constraints.

## Autonomous companies

NPC company planning runs after household day reset and before automated ships. Reviews use one shared regional analysis of committed observations and check current feasibility in the staged world. The strategy checkpoint sets business priorities. Business reviews can commit one candidate, adjust existing facilities, or initiate route withdrawal. Companies retain finite operating reserves. Pending assets count toward company caps, and short reservations expire automatically. The shipwright and construction operations use shared costs, delays, materials and accounting. New vessels arrive empty at the shipyard and physically reposition to their business harbor.

Schema 13 preserves personality, portfolio assignments, strategy and business review schedules, recent diagnostic decisions, reservations and selection state. The economic history uses bounded four-day aggregates with weighted boundary buckets for partial-window overlap. Market transactions, physical production, actual consumption and delivery remain separate measures. Warehouse rules use ordinary paid paths, and profile only influences preferences. See [adaptive companies](NPC_COMPANIES.md) for the forecasts, operational rules and limitations.

## Fractional work and material costs

A feasible daily step can consume material before it releases the first stock subunit. Work is in millionths of a recipe day. For each recipe, carry the remainder of each scaled flow across funded steps, including the fractional opportunity for optional input. Never accumulate a missed whole optional dose. Work at zero staffing, with an unavailable mandatory input or against a full joint store earns no prefix. A change of rate or mode leaves the old recipe's prefixes intact. All workers assigned before production earn their wage, including on idle days.

When a paid private input leaves FIFO on a step with no representable output, its cost stays with that facility's recipe until the next release. Allocate that cost once alongside newly consumed material to the released output lots. A positive fractional step has no completed output, construction material or objective credit until stock actually exists. Pending basis is part of held cost. Company Value has no separate asset for it. Wages remain expenses.
