# Task 3.5 economic expansion

## Decision on 20 December 2026

**Needs further implementation and designer review. The autonomous economy fails the long-run viability test.** Retain the supplied economic values. Do not select balance changes from this run.

| Area | Assessment |
| --- | --- |
| Correctness | **PASS** for the measured checks. The solution, appendix, accounting and replay tests passed. Planning, subunit work and UI coverage remain incomplete. |
| Health | **ECONOMIC FINDING**. All 100 Full baseline worlds finished with widespread deprivation. The median world had only 44.01% of its Food floor and 25.37% employment in the final 60 days. Median Everyday coverage was zero. |
| Entry | **ECONOMIC FINDING**. No company bought a site or ship in the baseline. All 30 investment runs fell back to trading. A separate paid freight trial built on day 68 of seed 42. |
| Activity | **ECONOMIC FINDING**. Only 11 worlds paid for any Luxury. Seven recipes never produced. Four were never selected, including ordinary Clothing. |
| Evidence | **PASS** for 100 Full baseline, 10 Core and 40 policy runs, all to day 720. That is 108,000 Sandbox world-days plus 8,640 separate campaign days on 12 starts. Partial stress and interaction coverage. |
| Confidence | High for the measured version, medium for mechanisms, low for strategy rankings beyond this heuristic. No inference about human enjoyment. |
| Change control | No A1–A10 price, rate, workforce, kit, household curve, order or Mint term was tuned. No change to normal grants, fee rates, charter cash, fleet limits, deadlines, seed selection or trial duration to improve the results. |

The most urgent question is whether shipping can bring Tools and Everyday goods to the right town before market accounts run dry. Confirm the implementation and opportunity estimates first. The observations below cannot distinguish all policy, generation and economic effects.

## Scope, identity and conventions

Work started on main at bb646341140f2e73d4dccaa2cd783abf8e7b8f1b, the reviewed commit. Existing Unity recovery files, Learn settings and README-PACKAGE.md were outside the change. The [frozen manifest](experiments/task-3.5/manifest.json) records the source files, dirty diff identity, binary hashes, platform, SDK, original command, ordered cases and performance. Content SHA-256 is `08286a659de9f1d2d1ebf23a399fe0406700566a8b428cc0fe0de2ffa3017862`. Full catalogue fingerprint is `600ae5bb673ca857b17b2839f1c41c1ec337d87cefd18b4e2b7d74aa78ea3ae4`. Generation fingerprints start with `452be510f522` for Full and `71169dccdb3c` for Core.

Full is the default with 39 goods, 37 ordinary buildings, 41 daily recipes and 12 optional rules. Core uses 32, 30, 32 and 11. Both use the same generator 4, content 4, valuation 2, daily revision 1, circulation 1, pooled storage 2, itinerary 1 and schema 12. Older schemas are unsupported. The Royal Mint remains a public institution. Low-level batch fixtures remain separate from supported play. See [mechanics](MECHANICS.md), [automation](AUTOMATION.md), [construction](EXPANDING_ECONOMY.md), [saves](SAVES.md) and [projects](CONTRACTS_PROJECTS.md).

### Pre-run choices

* Retain default geography, 8–12 towns, 20–60 residents, 20–42 household coins per head, local market cash 500–1,600 and existing company draws and caps. Extend Mill placement and storage ranges to additional workshops. Use first ordinal available recipe at opening. Retain the existing starting stock list. New goods start at zero. New price targets use four crates, quarter-reference sensitivity and twice-reference ceiling. Existing limits expand only to accommodate a higher reference.
* Eligible sites hire before production. Industrial wages alone count toward industrial jobs. No extra service budget was added. Construction labour and fees transfer real money once. Employers share account budgets across towns. Premium is optional. Public and private pay assigned workers even when blocked. Each site keeps recipe-specific cumulative work with ceiling inputs and floor outputs. Warehouse rules remain independent.
* Use all available household savings after transfers. They are a stock. Next-day income includes only actual pay. Seed wealth is prosperity divided by 20. The earned 28-day measure maps back to prosperity by flooring 20 times wealth. Voluntary healthy departures are zero. Weekly destination priority is funded openings at healthy towns, then port ID. Only a net town increase can be observed in some counters, so positive changes include arrivals.
* Small, Large and Ocean use the same existing ten-slot speed-100 hull at D+4. Pay 40 of the kit cash to households, the balance and purchased materials to the market. Paid Warehouse means Trading Depot. Use local pooled stock first for company builds, then buy any shortfall. No implicit remote or onboard material draw. Production payroll stays outside material basis. Use company-level realised results where shared pools make site attribution ambiguous.
* A7 examples are domestic orders with finite external escrow and a completion premium. Existing Royal exports leave the region. The payer starts with 1,200. Six bids exceed that opening balance, including Coronation and Overseas Mission. The A7 purse is a fixture input. No live top-up. Named Bread and Furniture objectives retain those goods. Welfare uses paid Food substitutes. Both firms in A New Industry must be the player's distinct-town operational Mill and Bakery with paid production.

## Method and evidence

The [150 cases](experiments/task-3.5/worlds.csv) contain 100 unique historical-plus-panel seeds, no failures, missing cases, replacements, duplicates or truncations. The baseline uses Sandbox, Merchant, Ascension 0, StockOnly, active companies, the default configuration and a passive player with 1,800 cash and a ten-slot ship valued at 500. There is no starter factory or intervention. Each of the first ten seeds has Core and four Full policy counterparts. All same-seed Full openings matched by complete save hash. Cross-profile economic layouts differ. Never treat Core as a matched intervention with identical supply.

The host accumulates daily observations and records days 0, 7, 30, 60, 90, 140, 180, 360, 365, 500, 540, 660 and 720. [Checkpoint totals](experiments/task-3.5/checkpoints.csv) are cumulative. The [retained compressed observations](experiments/task-3.5/metrics.jsonl.gz) hold the individual towns, companies, goods, recipes and allocation diagnostics at each checkpoint. They contain no raw save. [Findings](experiments/task-3.5/findings.json) include linear-interpolated percentiles and signed paired differences. [Flags](experiments/task-3.5/flags.json) contain aggregate denominators. Quantities, reference satisfaction and cash use 10,000 per unit, work uses 1,000,000 ticks, and wealth uses thousandths. Blank event times mean unobserved. A first-site day of 1 can be a starting grant.

### The world over time

For each window, sum paid basic satisfaction and underlying floors within each seed. Divide hires by local workforce-days in the same way. Each seed has one vote in the distribution. Figures are percentages. Windows exclude the left checkpoint. N is 100 per row.

| Days | Food min | P10 | Median | P90 | Max | Everyday median / P90 | Employment P10 / median / P90 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1–60 | 94.21 | 98.45 | 99.99 | 99.99 | 99.99 | 0 / 5.15 | 78.70 / 89.43 / 96.51 |
| 61–180 | 58.19 | 68.20 | 79.54 | 92.54 | 99.99 | 0 / 8.25 | 42.46 / 50.84 / 58.45 |
| 181–360 | 35.62 | 39.25 | 57.06 | 75.87 | 88.32 | 0 / 1.51 | 22.84 / 31.64 / 42.50 |
| 361–540 | 25.58 | 33.44 | 46.95 | 66.99 | 87.87 | 0 / 0 | 18.17 / 26.34 / 38.36 |
| 541–720 | 20.17 | 32.36 | 44.32 | 64.21 | 82.18 | 0 / 0 | 17.81 / 25.64 / 37.25 |
| 661–720 | 19.75 | 31.34 | 44.01 | 61.61 | 80.85 | 0 / 0 | 16.71 / 25.37 / 36.66 |
| 1–720 | 40.23 | 46.29 | 58.56 | 74.95 | 89.45 | 0 / 2.41 | 29.78 / 37.12 / 46.23 |

Among [984 towns](experiments/task-3.5/towns.csv), 706,167 of 708,480 town-days missed Food 95% or Everyday 85%. Employment missed 90% on 642,065. The shortage flag requires seven consecutive daily misses of either basic. Widespread means at least half the towns simultaneously in such a streak. All 100 worlds triggered it. Median duration was 714 days. All towns were still in a streak at day 720. Only 53 towns ever returned to both floors for even a single day after their first warning. There were 409 towns with seven days of zero Food purchases, 15 with seven days of zero hires and 984 with a seven-day stock shortfall and positive closing savings. Positive savings need not cover a full basket.

### Historical seeds

The [matched profiles](experiments/task-3.5/matched.csv) revisit the previous circulation seeds. The separate [80-world circulation comparison](experiments/task-3.5/economic-circulation.json.gz) has 64 revision 1 and 16 control runs for 29,200 world-days. It retains its different horizons and treatments. The [earlier findings](ECONOMIC_CIRCULATION_REVIEW.md) remain historical.

| Seed | Full Food days 361–365 | Full Food last 60 | Core Food last 60 | Market opening / D365 / D720, coins | Towns ever 7 days without Food |
| --- | ---: | ---: | ---: | ---: | ---: |
| -734282136 | 38.25% | 28.52% | 34.92% | 10,631 / 19.91 / 14.18 | 7 of 12 |
| -42 | 41.25% | 38.05% | 30.82% | 7,813 / 14.11 / 11.02 | 4 of 8 |
| 42 | 46.71% | 40.32% | 46.65% | 9,294 / 13.45 / 10.55 | 3 of 8 |
| 99 | 46.25% | 41.41% | 56.71% | 10,039 / 12.92 / 11.83 | 3 of 8 |

### Money, goods and employers

Across the Full baseline the account checks and checkpoint physical reconciliations found zero residual. The regional boundary adds net external receipts and issuance. The broader boundary includes free authority cash and escrow once and changes only by issuance. No passive world commissioned the Mint or received an external payment. Cumulative flows include 2,701,328.479 coins in wages, 102,091.7367 in levies, 1,301.5714 relief and 15,535.109 in fees, including 7,767.6161 to households. For the median world at day 720, household cash was 19,379.39, company cash 8,946.38 and market cash only 18.38. These are separate medians. On seed 42, households rose from 10,905 to 18,383.61 while companies rose from 5,611 to 7,415.84. Opening savings mask weak ongoing labour income. Stock gaps accounted for 2,932,362 reference coins and cash gaps for 15,855 across attempted Food and Everyday stages. Seven worlds had any cash gap. Blocked discretionary demand does not appear as a failed sale.

The [good totals](experiments/task-3.5/markets.csv) and [seed rows](experiments/task-3.5/goods.csv) reconcile production, all uses and remaining custody. The [recipe totals](experiments/task-3.5/production.csv) and [individual rows](experiments/task-3.5/recipes.csv) distinguish no active mode, no work and staffed downtime. Base utilisation excludes optional uplift. Public output was 185,767.4253 crates and private output 610.7645. These are volume sums across goods, including intermediate production. No unit of internal transfer is sales revenue. Of 510 NPC firms, 142 were observed with sites on day 1 and 172 with a second hull. No later first site or second hull was observed. See [company accounts](experiments/task-3.5/companies.csv). Gross quotes and book value are separate from receipts, fees and FIFO costs.

NPCs spent 54,492 ship-days sailing, 20,075 empty, and 436,548 docked. End-of-day loaded slot-days divided by available slots were 9.94% across all NPC ship-days. Zero recorded Wait decisions excludes other reasons for inactivity. No single company held over half of final company cash in a baseline world. This flag alone cannot rule out local market power.

### Generation, unsold stock and stalled trade

All 100 baseline geographies were connected, with no measured mandatory adjacency violations. There were 101 economic placement attempts. Seed 31 needed two. Every baseline had all 37 public industry types, with 46–62 public sites per world and a median of 56. This passed the potential-source test. The paid construction screen failed at the opening. The [seed-level activity table](experiments/task-3.5/activity.csv) includes job, movement and company evidence. Total population began at 39,053, with 235 residents gained in towns that grew and 221 lost in towns that shrank, a net increase of 14. These are summed daily changes. All 984 towns finished at earned wealth zero.

Across the 510 NPCs, combined liquid cash rose 283,076.32 coins, marked value rose 284,595.10 and operating surplus after expenses was 287,532.94. Unsold inventory retained 4,456.62 in paid FIFO basis. Total recorded portfolio exposure was 243,460 business-days with 12,806 firm-days holding reservations. A change to last investment evidence need not indicate a purchase. There were no zero-cash NPC days. Those figures hide a severe loss of trading activity.

[Commodity indicators by seed](experiments/task-3.5/commodity-signals.csv) and [distributions](experiments/task-3.5/distributions.csv) distinguish market stockouts from regional stock. A persistent surplus here means regional holdings above the opening at all three checkpoints 540, 660 and 720, with at least one idle source site-day in the last 60 days. Salt, Clay, Iron Ore, Hemp, Wool, Silver and Resin triggered this screen in every world. For Salt the median world still had empty local stock on 69.76% of port-days. Regional inventory divided by final 60-day daily use is blank when there was no use. Spread means the time mean of each day's maximum less minimum local bid. Quoted bids do not establish executable depth. Leather, Shoes, Clothing, Olive Oil, Wine and Perfume recorded neither a company purchase nor a sale. Household transactions are tracked separately.

### Matched entry and trading

These are four deterministic heuristics. At a dock each may liquidate existing cargo, then select one profitable shipment using local prices, fees, reachable depth and sailing time. The three investment variants give double weight to their focus cargo. Every 16 days they try to enter timber, Grain through Bread, or household manufacturing respectively and would set warehouse rules on success. A failed search falls back to trade. No policy received a site, material grant or advance revenue. The implementation uses a local kit and buyer screen. It does not collect the construction kit across remote ports. An unsuccessful screen alone cannot identify which requirement failed.

**All 1,350 investment reviews across 30 runs returned no candidate.** No investment or recovery date exists. Median idle days were 591.5, 598, 604 and 595.5 respectively. No intervention was needed to keep companies alive. Every active policy recorded a positive trading result at some point. All four first did so on day 4 in seed 42. The day 500 fork on the neutral seed 42 state found no feasible build. Holding left 1,800 cash and 2,300 value after the remaining 220 days. The unexecuted build's payback, opportunity cost and residual asset value are unobserved.

[Strategy medians](experiments/task-3.5/strategies.csv) in coins, each cell showing cash / Company Value. Each column has ten paired worlds.

| Day | Merchant | Timber | Integrated | Value |
| --- | ---: | ---: | ---: | ---: |
| 90 | 2,831 / 3,471 | 2,840 / 3,392 | 2,665 / 3,282 | 2,654 / 3,305 |
| 180 | 3,126 / 3,626 | 3,099 / 3,599 | 2,866 / 3,366 | 2,920 / 3,475 |
| 360 | 3,126 / 3,626 | 3,099 / 3,599 | 2,866 / 3,366 | 2,920 / 3,475 |
| 720 | 3,126 / 3,626 | 3,099 / 3,599 | 2,866 / 3,366 | 2,920 / 3,475 |

Day 720 paired comparisons against Merchant. Differences are Merchant minus the other policy in coins. Wins/ties count Merchant outcomes out of ten. Full pairwise observations at each checkpoint are in [findings](experiments/task-3.5/findings.json).

| Opponent | Cash wins / ties | Cash P10 / median / P90 | Value wins / ties | Value P10 / median / P90 |
| --- | ---: | ---: | ---: | ---: |
| Timber | 5 / 4 | -5.19 / 0.01 / 169.61 | 6 / 4 | 0 / 17.54 / 169.61 |
| Integrated | 9 / 0 | 49.52 / 152.39 / 304.37 | 9 / 0 | 49.52 / 177.39 / 304.37 |
| Value | 7 / 2 | -15.18 / 71.11 / 334.58 | 7 / 2 | -15.18 / 71.11 / 334.58 |

On seed 42 Value retained 2,678 cash versus Merchant's 2,526. On seed 1 Merchant retained 3,112 versus Value's 2,800. On -42 the timber preference won on cash but lost on value because of unsold cargo. This evidence supports route sensitivity. It cannot rank actual integrated, specialist or Luxury production businesses. In the ten paired seeds median lifetime Food coverage was 53.54% Full and 50.63% Core. Employment was 32.49% and 31.24%. The direction changes by seed. The two profiles share the geography engine and differ in enabled goods, jobs and allocations.

## Controlled calculations and shocks

[All recipe and boost calculations](experiments/task-3.5/reference.csv) come from independent appendix comparisons. The spreadsheet case assumes full employment, flat prices, no friction and unlimited eligible demand. All 41 base gains and 12 incremental gains match. A Lumber Camp pays back 345 / 13.95 in 24.73 days, faster than the 30–55 band. Baseline Auto declines Silver Tools, tanning Fish and tied Furniture Resin. Sixteen [order bills](experiments/task-3.5/orders.csv) have 63 material lines. A Naval expedition needs 19 crates, costs 651 at reference, bids 749 and leaves 126 of 875. Planning one lot over 60 days contributes 19/60 crates per day analytically. There is no averaged daily charge in play.

| Controlled calculation | Expected and observed |
| --- | --- |
| Employment | 77 physical sites, 531 Full slots, 476 Core. Payroll 180, 265.50, 345.15 and 424.80 across A10. Developing has only 25.50 after 240 Food. Four prosperous copies support 1,800 workers paid 1,440. |
| Production | 20 fully staffed days give 11 Fish. A 0.625 Hemp limit gives 0.4 Cloth. Half cattle feed produces 0.8 Meat and 0.2 Hides. The same 0.2 Grain costs 2.40 at reference and leaves 14.40 surplus. Saturated Hides blocks Meat. |
| Throughput | Mill availability of 1, 1.10 or 1.20 Grain limits additional Tools consumption to 0, 0.011 or 0.022. Milk adds up to 0.15 Bread with unchanged base inputs. |
| Pricing | [Quote shocks](experiments/task-3.5/quote-shocks.csv) reverse soap ranking around Oil 45.517241 and Fish 29.659091. Wool 24.2 ties Hemp. Incoming freight 3.62 ties the Fine Garment modes. These are exact flat-quote comparisons. |
| Top-up | 0.8 private plus 1.2 bought at 12 loads two, leaves 14.2 market stock and 15.6 spendable. A rejected minimum spends zero. Six days at one Flour per day fill six of eight slots. Eight in six would require 4/3 per day or another source. |
| Mint | Commission cost 400. Each whole Silver creates 120 split 95/25. Sixteen exchanges give 1,920 split 1,520/400. The seventeenth fails. A company can still prefer a funded buyer after fees. |

The [retail shocks](experiments/task-3.5/household-shocks.csv) ran the actual basket calculation with 400 residents, wealth 5 and 160 spendable coins. The independent, divisible extra pools were 60.80, 80 and 99.20. Olive Oil's subunit left 0.0025 satisfaction to carry, making the executable pools 60.8025, 80.0025 and 99.2025. Actual Jewelry receipts were 7.92, 10.416 and 12.936 coins as the Food price ratio fell from 1.30 to 1 to 0.70. Of ten crates, 9.967, 9.9566 and 9.9461 remained. The market received the purchase cash. With no Jewelry, 10.4351 allocated coins had no supplier. No cash and no stock separately produced Food gaps of 64. After two explicit stockout days the first resupplied day restored purchases. This is a controlled restoration. It establishes no autonomous recovery time.

The [business fixture](experiments/task-3.5/business.csv) nets internal flows once. A pays 48 workers 24 from seven sites costing 4,250, sells 1.05 local Food worth 34.74, imports 0.42 Logs and exports 1.25 crates. B pays 36 workers 18 from four camps costing 1,380 and ships 4.92 Logs daily. With illustrative eight-slot ships costing 711, the six-day fleet requires one versus four hulls. A earns 77.90 on 4,961 and B earns 55.80 on 4,224. Their daily gains per 1,000 are 15.70248 and 13.21023. A leads by 18.866%. At 0.95 local Food, 8.1 outgoing crates require a second hull and the lead falls to about 4%. The one-hull threshold is 0.966667. A three-day loop gives B 19.91435 per 1,000. A six-day B-only log bid of 17.13969 ties A at unchanged import price 15. In play B exceeds the default fleet cap, co-location is restricted, and A's local sales need another 10.74 per day beyond its own payroll. A partially loaded return, a longer accumulation interval or fewer sites merits a separate legal route trial.

### Matched physical interventions

The [ten branch records](experiments/task-3.5/shocks.json) use separate seed 42 saves with Merchant, StockOnly, Ascension 0 and zero competitors. Opening inventories below are explicit fixture inputs at each town. Normal settlement, ship capacity, arrival and fees apply. These controls describe individual physical transactions and isolate the changes listed below. They are excluded from all panel counts.

* **Silver** started at one crate per town. The player paid 81.20 in town_001. Fork on D24, observe through D60. Holding retained 1,718.80 cash, one Silver and no issuance. Commissioning the Mint and surrendering on D37 paid 95 plus 25 to the treasury after the 400 commission cost. Closing cash was 1,413.80. Selling the same crate to town_002 on D28 earned 105.84 net of 2.16 fees. Its public Jeweller used the full crate and made 0.6957 Jewelry. No final Jewelry buyer is implied. Supplier cash closed at 1,824.64 with zero issuance. The proceeds alone beat the Mint by 10.84 on this trip. Travel time and destination differed.
* **Freight** started with 12 Logs, 10 Flour and seven Furniture. A six-Log shipment from town_001 lost 27.3599 on an eight-day return via town_002. Adding four Flour filled the hold and increased the loss to 49.1599. Via town_004 the 26-day returns lost 62.6399 and 146.1770 respectively. All four ships unloaded and returned empty. More occupied capacity alone was a poor measure of profit. Different destinations confound travel time with market depth.
* **Competition** used the same six-Furniture cargo on D4. With seven crates already at town_002, the next crate paid 90.16 net. After five preceding sales the next crate paid 75.4599. The preceding seller here is the same company, so the fee prefix is continuous. This measures price pressure without assuming independent competitor behaviour.
* **Late investment** started with 80 Tools, 80 Planks and 80 Bricks in each market. The D500 fork bought the cheapest affordable eligible site in town_003, a Saltworks costing 115 at the glutted market's actual asks. Holding for 220 days retained 1,800 cash and 2,300 value. Building paid 318.7962 in wages and earned just 4.1133 gross less 0.0822 fees. No cash recovery occurred. Cash finished 429.7651 below the control. Company Value finished 275.2334 above it because of 345 in reference capital and 359.9985 in goods. A higher book value did not fund a second investment.

### Independent sellers and time-limited orders

All 16 [physical A7 lots](experiments/task-3.5/deliveries.csv) were offered and completed through the real delivery commands on the applicable board review. In these isolated cases each authority started with the A7 purse. At one cash subunit short of the bid the lot was absent. The buyer paid the reference value on each line and the premium once at completion. These tests use explicitly stocked markets with 30 crates of each requested good and a ten-slot ship at the delivery port. Orders larger than the hold took multiple loads. The receipts equal the bids, combined cash residuals are zero and the goods ended in the named market. This tests execution and funding. It does not show that a tender can be sourced from a normal start. Buying and redelivering local goods leaves that market's net inventory unchanged. A domestic tender can therefore pay a supplier without adding local stock.

* In the [delay trial](experiments/task-3.5/delays.csv) a rival bought the only two Salt or three Rope crates at the Naval port. An immediate resale allowed all 749 coins to settle. Holding them past the 14-day deadline left 432 or 462 paid for earlier lines respectively and 443 or 413 with the payer. The rival kept the missing materials. No unpaid premium was created.
* The [independent seller trial](experiments/task-3.5/sellers.csv) compared two firms arriving together at town_001 on D7. When the rival held its cargo the player's next Furniture crate returned 90.16 after fees. Selling five first cut that to 75.46. Two preceding Silver sales cut net receipts from 60.564 to 55.664. The player's costs were 96.9999 and 84.2, so both shipments lost money even without the rival sale. At the Mint the non-player ship was refused and kept its Silver. Only the player's surrender issued 120.

## Investigations and decision queue

All references below can be reproduced with the single-seed command in the next section by changing the seed, policy or trace day. These flags never affect game rules.

### E35-1 • Essentials and market cash • Severe economic finding

**100/100 worlds.** On day 720 in seed 42, town_005 had 0.0001 market coin, 2,794.263 household coins and 666 consecutive days without Food. Town_004 in the same world had no empty Food day but still missed the Everyday test on every day. At the regional level 58 worlds never purchased a single Everyday item. Only 11 bought any Luxury. In seed -42 town_008 purchased 164.3632 coins of Luxury over the horizon. There is no baseline day flagged with a positive Luxury allocation, available local Luxury inventory and zero Luxury payment. The budgeting gate and location of effective supply deserve separate attention.

The [14-day trace](experiments/task-3.5/food-trace.csv) shows the onset. D54 in town_005 consumed the last 0.1302 Bread for 6.1194 coins. On D55 its shortfall was attributed to stock. The other town still bought Fish and Bread. The [paid delivery trial](experiments/task-3.5/freight.json) branches from the same Merchant start with all default companies and budgets. Departing on D54, the player bought six Fish at town_004 for 6 coins on D67 and sold them to town_005 for 142.5196 net on D74. Household spending resumed the next day. The town covered its representable Food floor for 20 days, partly met it on D95 and bought nothing on D96–102. Total Food spending in those 28 days was 157.4281 coins versus zero under passive play. The merchant gained 136.5196 liquid coins. This shows a profitable response to one observed shortage, with no autonomous recovery after the shipment ran out.

A plausible mechanism is that blocked and overstocked employers continue to pay wages while depleted shops cannot earn those coins back. Household liquidity and public payroll then move in opposite directions. The shortage may also reflect transport choices and bottlenecks in upstream supply. Confidence is high in the account movement and limited on the causal split. **First decision** is whether to test repeating this paid delivery against a one-trip control, keeping all prices, money and payroll rules fixed. Measure whether the market can still finance the second consignment.

### E35-2 • Construction access • Severe economic finding with a policy limitation

**100/100 baseline worlds and 30/30 investment policies.** No initial Tools are assigned. Every A3 kit needs Tools. Only 12 baseline worlds ever produced any, totalling about 33.4 crates. Even seed 8 produced only 0.9016. The ten matched Full baselines produced none. The seed 42 day 500 investment test therefore has no valid local entry. The normal campaign witness on seeds 99 and 42 could not start its prescribed construction. The controlled journeys buy materials at true market prices from explicitly stocked test markets. These wins do not establish that the normal start is winnable.

**Counterexample on the same initial world.** The [paid freight trials](experiments/task-3.5/freight.json) used the exact opening save hash of Full neutral 42. They are exploratory branches outside the predeclared panel. The ship bought five Ore at town_006 on D13 and delivered to the Ironworks at town_002 on D17. Fuel was already present. After 14 days it could buy only two whole Iron. It sold both at town_004 on D40 and bought one Tools there on D42. No player grant, private starting site or test stock was added. Four ways of handling the last leg produced different outcomes.

| Decision on D42 | Result | D90 liquid cash / Company Value |
| --- | --- | ---: |
| Choose the largest Planks stock | Town_008 had four, but its market had only 9.4039 coins on arrival D46. The Tools remained aboard and could not enter a market-funded local bill. | 1,773.5908 / 2,368.5908 |
| Check for a buyer first | Town_004 could pay but had only three Planks. Selling Tools there left one Plank missing. | 1,865.7617 / 2,365.7617 |
| Fetch the one missing Plank | A 26-day round trip to town_001 left only one Plank at town_004 before delivery. Two were still missing after delivery. | 1,869.4187 / 2,369.4187 |
| Use the same trip to carry all four Planks | The ship used five of ten slots including Tools. D68 sales netted 150.92 and 88.2065. The player paid 364.0066 for a Lumber Camp including the quoted materials. | 1,421.1295 / 2,672.0295 |

The passive player kept 1,800 cash and 2,300 value. The successful branch was still 378.8705 behind on cash at D90, with 372.0295 greater marked value. No extra warehouse policy was set. This establishes access in one world. It does not show payback or frequent feasibility. Confidence is high in this specific physical path and low in extrapolating from one seed. **Second decision** is whether to measure the cost and benefit of carrying the full bill versus the observed shortfall over the ten matched worlds, retaining all failed attempts and original budgets.

### E35-3 • Idle modes and by-products • Integration risk

Four modes had no selected site-day in 100 worlds. They are Wool weaving, ordinary Clothing, Silk garments and Olive soap. Shoes, Wine and Perfume were selected somewhere but never produced. Of 3,477.4 Hides produced about nine were transformed. In 54 worlds Hides were produced with no recorded sale or use. Hides storage can then constrain Meat. The only observed boost activations were 1,037 cattle-feed days, 156 Fishery days and five Furniture days. In seed 42 cattle feed ran twice. No conclusion about the profitability of unused modes follows from their absence.

First-ordinal opening modes and limited switching are implementation conventions. Demand can remain unavailable even with workers. **Third decision** is to verify the planner's switching and joint-stock estimates against actual feasible production before attributing these gaps to recipe design. A controlled test can switch one stocked Tailor and compare both the paid Everyday basket and stored output.

### E35-4 • Loss of buyers • Severe economic finding

**507/510 NPC firms** had unchanged cumulative sales receipts from D660 through D720. In seed 42 all four stopped selling despite positive cash. Only seeds 48, 55 and 59 had even one firm still registering a sale in this window. A working trading economy would normally produce repeat settlements. Positive lifetime margins therefore overstate late opportunities. A thin market balance, absent profitable routes, stale assignments and planner rejection can produce similar symptoms. The data identify the loss of activity with high confidence. They do not identify the profitable opportunities the AI passed up. Separately log rejected, affordable round trips and the first binding reason at D660 in 42 versus 48 before drawing a conclusion about fees or starting funds.

### I35-5 • Defects corrected before measurement

The first run was stopped after 63 complete cases. Fractional payroll lost two ticks in an integral 100-worker allocation, full Hides could still permit partial Meat and a demographic delta could be overwritten. The prospective basket and staffed-capacity forecasts were brought into alignment. All cases were rerun with the original panel and settings. The [63 paired records](experiments/task-3.5/before-after.csv) are kept separately. For example, Full neutral -42 payroll changed from 19,934.0601 to 22,036.7882. Multiple fixes landed together, so the aggregate difference cannot be assigned to any one change.

### I35-6 • Verification failures and corrections

The initial controlled construction and logistics examples assumed the previous bills and timing. After the change those scripts often made no purchase, so an assertion on a produced good failed before reaching its FIFO or payroll check. The new tests assert missing Tools, rejected construction and unchanged state at the actual default start. Positive fixtures separately specify finite **market** inventory, including 80 each of Tools, Bricks, Planks, Cloth, Rope and Grain for expansion and fiscal comparisons. This affects local prices and the other opening draws. The company still pays the quoted ask and the cash component. The original seed lists, positive production expectations, deadlines, default-world experiments and comparison arms remain separate.

In the stocked fiscal test, the very first build exposed a Planks mismatch in the host's older audit. It had subtracted only the old hull component. The audit now deducts each new receipt's purchased and owner-supplied quantities once and reconciles projects, exports, rewards and FIFO basis. The four-arm test and the separate 80-world check passed after correction. The two-slot custom board now preserves both competing tenders. A relief control on 42 had only 4.9548 of six Bread at D40. Releasing source workers from other jobs enabled a real two-consignment voyage. Only one consignment was dedicated to relief. This is a causal test with an explicit intervention.

## Verification

Run the following from the repository root with the locked solution and Python environment. The measured system used Windows 10.0.26300, SDK 10.0.402 with the repository's stable .NET 10 roll-forward policy and runtime 10.0.13. Before integration the base Release build, 936 C# tests and 69 Python tests passed. The first six Demo attempts reported failures in cargo terms, competition and input allocation. These were working-tree runs during migration, so the Demo failures cannot be attributed to the clean commit.

| Check | Result |
| --- | --- |
| Locked restore, solution build | PASS. Restore required NuGet access beyond the restricted sandbox. Release build had zero warnings and errors. |
| Solution tests | PASS. 991/991 passed, none skipped, in 15 min 24 s. All [39 earlier regressions](experiments/task-3.5/regressions.csv) passed after correction. The intermediate run had 969/970. A further 26/26 cases passed in a separate run after adding the delivery, competition and paid freight trials. |
| Focused checks | PASS. 146 cases covering the appendix, conditional boosts, settled top-ups, malformed catalogues and saves, mode changes, order completion and expiry. The isolated Mint, payroll, hull and rollback group passed 11/11. These overlap solution coverage. |
| Generation and Grand Commission | PASS for the generation witness, controlled victories, exact-deadline precedence and terminal freeze. The [12 passive starts](experiments/task-3.5/campaign.json) use seed 42, first offer in each round, all three charters, both Ascensions and both pricing modes. All reloaded at D28 and D719 and failed as expected on D720. |
| Expansion and circulation | PASS. [29 expansion cases](experiments/task-3.5/expanding-economy.json.gz) over 5,220 days and [80 circulation cases](experiments/task-3.5/economic-circulation.json.gz) over 29,200 days. Current versions live under Task 3.5. Historical reports remain unchanged. |
| Company and logistics witnesses | PASS with scope limits. [Company evidence](experiments/task-3.5/adaptive-companies-results.json) preserves A–G as isolated previous-mechanics controls. H uses three generated 120-day runs and a separate paid, stocked hull control because default companies placed no orders. The adaptive logistics microcases use isolated batch fixtures. Their success does not establish a working 39-good business planner. |
| Portable host | PASS. Built the standalone checks. 8/10/12 towns, four physical lanes, 13/11/11 days respectively, offer acceptance, rejection, stale operations, save, continuation and retry. Parsed 67 Unity C# files. |
| Python | PASS. Pinned dependencies present. Validated data, generated and checked 156 reference files, passed 71/71 Python tests and built strict MkDocs. |
| Research | PASS for the full frozen panel, the campaign integration panel, reference checks, ten branch records, and short Core and Full save-boundary checks. The matching resume succeeded. A changed horizon was rejected before replacing the initial manifest. |
| Unity | PASS for staging, freshness and C# compilation only. BLOCKED for Editor interaction. See below. |

The final full run used `-p:BaseOutputPath=bin/confirmation/` on both build and test to avoid simultaneous Windows testhost locks. It recorded `--logger "trx;LogFileName=verification.trx" --results-directory work/35/confirm-results`. The separate delivery and freight tests used the standard Release output after a fresh build. Python used the existing `.venv` and pip used `--no-index --disable-pip-version-check` with the installed pinned versions. No warm world state is shared between tests. The portable check project is also in the solution. Standard commands are listed below.

```sh
dotnet restore SaltAndLedger.sln --locked-mode
dotnet build SaltAndLedger.sln -c Release --no-restore
dotnet test SaltAndLedger.sln -c Release --no-build
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --world-generation --check
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --grand-commission --check
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --expanding-economy --check
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --economic-circulation --check
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --npc-companies --check
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --adaptive-logistics --check
dotnet run --project tests/SaltAndLedger.UnityHost.Checks -c Release --no-build
python -m pip install -r requirements.txt
python tools/validate_data.py
python tools/generate_docs.py
python tools/generate_docs.py --check
python -m unittest discover -s tests/python -v
python -m mkdocs build --strict
python tools/prepare_unity.py
python tools/prepare_unity.py --check
```

The Editor at 6000.6.6f1 exited 198 before EditMode tests with “No valid Unity Editor license found”. **NOT RUN** for PlayMode, Windows Mono and interaction at 1366×768 or 1920×1080 at Compact, Default, Large or Extra Large. The separately generated Unity project omitted four existing source files. A temporary MSBuild include added ArchipelagoAdaptiveDiagnostics, ArchipelagoLabController.Opportunities, LocalWorldGenerationConfiguration and VoyageVisualInterval for a C# compilation with zero warnings and errors. This verifies compilation only. Follow [Unity verification](UNITY.md) on a licensed host. UI work used the 6000.6 Visual elements reference, Work with text, Control behavior with events, Panel Settings properties, USS properties and Theme Style Sheet guidance. No package was added.

## Reproduction and limits

From a Release build, run these as separate commands. The first is a bounded replay of the Food failure. The second runs the full research panel. Use a clean output directory for a new build. Only append `--resume` to an otherwise identical command. To split work, use `--shard 0/3`, `1/3` and `2/3` with the same folder and inputs. Collect only after all shards finish. The single-shard performance record does not sum parallel processes.

```sh
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --economy-35 --suite baseline --profile full --policy neutral --seed 42 --days 720 --trace 54 --replay --out artifacts/food-42
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --economy-35 --suite all --days 720 --workers 6 --out artifacts/economy-35
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --economy-35 --suite campaign --out artifacts/campaign
dotnet run --project samples/SaltAndLedger.Demo -c Release --no-build -- data/content.json --economy-35 --suite shocks --out artifacts/shocks
python tools/economy35_reduce.py --source artifacts/economy-35 --out artifacts/reduced
```

The trace spans 14 days from the requested day. Inspect town_005 consumption from D54 in `full-neutral-42.json`. The neutral, Full, Merchant, Ascension 0, StockOnly case above returned final hash `B44719DB0DA296E3CF534CC0391E9240A165B19EA99AE47469AE85887D57488D`. For merchant comparisons use `--policy merchant --seeds 42,-42` with no other seed selector. Other policies are `specialist`, `integrated` and `value`. Select Core with `--profile core`. Explicit examples for the other options are `--charter industrial_consortium`, `--ascension 1` and `--pricing Coverage`. Profile and policy options apply to individual or matched panels. The all suite defines its own matrix.

Regenerate the deterministic summaries from the retained data with these commands.

```sh
python tools/economy35_reference.py
python tools/economy35_reduce.py --rebuild
python tools/economy35_investigate.py
```

The following PowerShell commands regenerate the controlled lot, competing seller, delay and freight evidence and extract the compact Food trace. Run the seed 42 replay above first.

```powershell
dotnet test SaltAndLedger.sln -c Release --no-build --filter "FullyQualifiedName~Economy35DeliveryTests|FullyQualifiedName~Economy35FreightTests" --logger "console;verbosity=detailed" *> artifacts/interventions.log
python tools/economy35_investigate.py --food-trace artifacts/food-42/full-neutral-42.json --delivery-log artifacts/interventions.log --freight-log artifacts/interventions.log
```

The optional `--shock-log` reads detailed test output from Economy35ShocksTests. `--compare-runs` requires the local pre-fix, measured and replay directories. The exported comparisons stand alone. The summary scripts validate the metrics digest and the ordered case identities. Rebuilding preserved every existing measured table. No raw saves or full transaction histories are included.

The [manifest](experiments/task-3.5/manifest.json) contains the original lab command and the selected dirty-build identifier `B63247EBB449E9AAE72E34CA2496CB7884AC328EC72A3BA483A5A8A2964DE75B`. The measured binaries precede corrections to descriptive generation labels, validation, the two-slot board, presentation, controlled tests and runner bookkeeping. The original descriptive signature included old content and valuation labels. Actual identity, configuration and catalogue hashes used the new versions. Do not mix output keys. The [four paired replays](experiments/task-3.5/replay.csv) match the recorded observations and opening and closing saves. A second uninstrumented execution used reverse enumeration and a reload on D360. This verifies representative equivalence. There was no third full panel after these changes.

The Full pilot completed two cases in 8.42 seconds with 186,404,864 peak bytes. The Core pilot took 4.87 seconds with 110,297,088 peak bytes. The 150-run job took 1,039.38 seconds of elapsed time with six workers, 2,309.125 CPU seconds, about 21.38 CPU milliseconds per world-day, and 481,873,920 peak working-set bytes. The retained metrics occupy 8,472,565 bytes. Performance is excluded from deterministic comparisons.

### Remaining limitations

* **Implementation review needed.** Structural generation proves potential sources, connection and separation. It does not prove a payable opening construction sequence, practical supply for every order deadline, or simultaneous availability of all competing inputs. Relief still selects a single good for delivery and evidence. Other substitutes may satisfy Food. Current profiles and comparison groups are pre-release.
* **Planning is partial.** Booster decisions use local price, capacity and use signals. They do not fully model reachable transport costs, competing marginal uses and future off-take. Assignment and upstream estimates remain approximations. The branch comparisons expose this uncertainty. The four frozen strategies lack active material consolidation, multi-stage entry recovery and a full model of investing to improve household budgets. The seed 42 paid trials examine a separate, limited version of material consolidation.
* **Arithmetic and lifecycle coverage is partial.** Work uses millionth-day ticks with prefix rounding. The planner skips steps too small to release even one output subunit. There is no permanent service budget. The service and planning-draw examples are separate controls. Individual save categories and cross-checks are exercised, without exhaustive hostile mutations of every combination. Private builds draw pooled stock and pay for shortfalls. Direct ship contributions are available on projects.
* **Evidence gaps.** Some observations aggregate competing shortfalls or report the end-of-day decision. There is no independent lifetime log of every rejected AI proposal, realised profit per completed route cycle, every delivered order alternative, gross bilateral migration flow or per-site realised payback through a joint FIFO pool. No measured policy reached its proposed industrial portfolio. The A7 delivery tests supply each purse and stock explicitly. A full record of which A7 offers could be completed from naturally available stocks, simultaneous independent tenders competing for the same Rope or Salt, and all joint substitution and delay combinations remains outstanding.
* **Interaction unverified.** Host compilation cannot establish readable layout, modal focus, input blocking, or the absence of clipping at all eight resolution and scale combinations. This is a technical and economic assessment. No human playability trial was performed.

**Recommendation.** Keep the frozen values. Resolve procurement and planner correctness first. Review the three proposed isolated trials before making an economic decision. The data support a failure of sustained autonomous trade and welfare under the measured rules. They do not establish that a specific price or recipe caused it.
