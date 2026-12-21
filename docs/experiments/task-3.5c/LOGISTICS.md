# Which delivery changes the outcome?

**One paid Ore trip brought a complete Lumber Camp kit forward fourteen days.** In the ordinary seed 42 start Highhaven had every material on D32–35. Redirecting one existing ship opened D18–20. An additional ship under the same owner yielded just D90 elsewhere. The private buyer could afford each bill. Availability measures a local purchase opportunity. None of these neutral players submitted a construction order.

These branches use **C3, 0.16 coins per resident-day**, chosen after the [first panel](income-screen.json) and run before [confirmation](confirm-screen.json). They remain diagnostic after C3 failed confirmation. The [manual card](PLAYTEST.md) uses three separate starts on the final **C0** default.

## Why the outcomes differ

The [five matched versions of seed 42](lane-panel42.csv) had identical D1–90 Food coverage of 98.11%, zero Everyday, 439 occupied NPC slot-days and 515.0948 NPC ship margin. Household savings changed by −4,920.0073, −2,234.4073, −891.6073, +451.1927 and +1,793.9927 coins respectively. Opening savings already financed all available basic purchases. More purchasing power alone did little to the first deliveries.

| 42, D1–720 | Food % | Everyday % | Household savings change | Cash gap in basics | Stock gap in basics | Logs made | Tools made | NPC sales |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| C0 | 36.03 | 2.62 | −9,651 | 11,910 | 26,038 | 199.5250 | 7.2130 | 265 |
| C1 | 35.30 | 2.13 | +7,595 | 0 | 38,313 | 211.5477 | 5.4097 | 253 |
| C2 | 51.68 | 1.25 | +12,462 | 0 | 31,368 | 211.5477 | 5.4097 | 289 |
| C3 | 50.76 | 2.34 | +21,523 | 0 | 31,647 | 0 | 6.3113 | 211 |
| C4 | 52.39 | 1.76 | +31,744 | 0 | 31,010 | 0 | 5.4097 | 214 |

Gaps are reference satisfaction, savings are coins and production is in crates. These are whole-run measures on one seed. The [paired screens](RESULTS.md) use D661–720 on ten seeds. On 42 the nonzero rates eliminated observed cash gaps, while physical gaps persisted. In C0–C2 a rival built a Lumber Camp in Elmhaven. C3 and C4 had a [Fishery there instead](income-investments.json). Its owner paid 594.6085 on D184, began work that day, sold through the warehouse on D198 and regained pre-order cash on D264. Other activity can fund that recovery. Both buildings need the same four Planks and one Tool. C3 Log production stayed at zero despite use of 60.2381 crates and movement of 39 through sales.

### Do the planner and the dock see the same offer?

The standard planner includes new earnings in its regional household observations. It uses the same ten-day executable ceiling as the dock to admit a C route and cap the cargo. A recurring route may narrow this for existing commitments, competing use, a private budget or a marginal price constraint. The itinerary checks again at the actual dock. See `RegionalEconomicAnalysis.ObserveHouseholds`, `RegionalAdaptiveTrade.cs`, `RegionalDemand.cs` and `CargoItineraryEvaluator.cs` under `src/SaltAndLedger.Simulation`.

The [household tests](HOUSEHOLDS.md) isolate a town of 40 with no cash, no jobs and empty shelves. The C3 forecast gives 64 coins over ten days, enough for 3.2 Meat at the fixture price. The dock allows four whole crates immediately while today's retail payment remains zero. Four Meat from a rival close the alternative Fish bid. In the empty-shelf recovery test the D1 credit of 6.40 remains unspent until a real delivery. One Meat after D1 restores D2 Food spending of 6.40 and leaves 6.40 in savings.

Across the twelve C3 shipping traces, all **459** executed, eligible itinerary sells agreed with the fresh dock quote and settlement. All **68** demand blocks agreed too. This comparison uses each decision's exact snapshot, command limits and cargo, including protection of FIFO cost. It excludes commands without a minimum load. The [trace](lane-cases.json.gz) also records remote quotes at departure, without guaranteeing that stock or price will hold.

* D61 on ordinary 42, merchant 001 chose Fairhaven → Elmhaven Bread. The only forecast use was 2.2974 household crates. The merchant paid 100.3383 for three. The D61 quote and D67 receipt both gave 129.36 net.
* The same seed's merchant 003 paid 64.8544 for four Olives on D6 with a Highhaven estimate of 84.28 net. On D11 merchant 002 sold two first. The dock took three of the four for 58.8 and left one aboard. It cleared on D21 for a further 19.3247. A real partial sale preserved custody.

Delayed assignments and missed spreads are visible below. We found no common implementation error that wrongly rejected a demonstrated profitable executable order. The planner and starting fleet are unchanged.

## Seed 7 • a workshop with two inputs

The [3.5b control](../task-3.5b/FOCUS.md) made 5.872 Pottery at Dunhaven over 720 days, with 283 Clay-limited days and 433 Logs-limited days. Seed 7 is a [separate C0 parity witness](parity.json). It is outside the matched ten. The C3 branches below cover D1–90 only.

| Dunhaven branch | Clay / Logs delivered | First / last work | Pottery made | Bought locally | Shipped out | Wages | All NPC ship margin |
|---|---:|---|---:|---:|---:|---:|---:|
| Ordinary | 20 / 0 | D10 / D53 | 6.6485 | 6.6485 | 0 | 15.3244 | 579.3659 |
| Redirect | 24 / 0 | D7 / D64 | 7.8290 | 7.8290 | 0 | 18.4132 | 524.8849 |
| Fleet | 26 / 0 | D10 / D64 | 8.6057 | 7.6057 | 1 | 20.4106 | 524.2210 |
| Split | 23 / 2 | D10 / D51 | 7.0523 | 5.0523 | 2 | 16.8595 | 755.0761 |

**Ordinary.** On D3 Brinehaven had 4.5 Clay. Dunhaven's industrial gap of 11.7275 admitted twelve, but only four could move. Merchant 002 committed on D4 and bought four on D7 for 31. The three-day loaded leg earned 45.08 net on D10. Bricks took 1.45 Clay and 0.3 Logs. Pottery took 1.03 and 0.3, paid six workers 1.80 and made 0.8. Households bought 0.225 for 8.10. Over 90 days the nine Clay arrivals split exactly into 11.44 for Bricks and 8.56 for Pottery. Households spent 239.6607 on Pottery. Clay limited 86 days including partial shifts. In Elmhaven the other shop reported Clay shortage all 90 days, yet the input offer said “No current use”. Cedarhaven had a whole crate every day just three days away. An input warning at a site is insufficient to establish authorized work or a legal sale. No carrier could clear that tested lane at the recorded closes.

**Redirect.** On D0 merchant 002 sailed empty to Brinehaven. D3 four Clay cost 37, leaving two slots free. The same stop had eighteen Logs, but Dunhaven already had seven and offered to buy zero. The coordinated trip therefore carried Clay alone. Its D6 receipt of 45.08 yielded 8.08 over six ship-days, or 1.347 per day. The later ordinary trip earned 14.08 over the same six-day route, or 2.347 per day. No cargo remained at release. Other merchants resumed Clay deliveries on D22. By D90 the assigned ship's net receipts rose from 224.3083 to 374.36 and its FIFO margin from 41.6315 to 74.1933. Each branch ended with one Plank aboard. Aggregate merchant margin fell by 54.4810.

**Next constraint.** In ordinary play Dunhaven first wanted Logs on D66. By D75 two from Kingshaven cost 36 against 42.5583 net but no free hull was there. Logs remained above zero throughout ordinary and redirect. The old Logs production limit never surfaced as the recorded first limit in these 90 days. In Fleet, Logs reached zero by D69. A Clay delivered on D75 remained there with no Logs at D90. The Pottery site reported “No current demand” on D75. Both a required input and authorized work were missing. On D85 Kingshaven had four Logs, three free slots and a two-crate spread of 43.12 less 34.6666. Merchant 003 left on D86 with three Logs for competing Fairhaven. In Split two Logs arrived on D87 after the Clay ran out. Coordination matters even when regional transport grows. Extra production also left the town. Fleet exported one Pottery to Glenhaven, Split one each to Brinehaven and Glenhaven.

**Player intervention.** The Merchant begins at Brinehaven. Waiting to D3 and taking four Clay generated the same 8.08 gain and D7 startup. The ship then stayed passive. Pottery ran on only seven days and made 4.3183 by D90. Early help did not secure continuous input supply.

## Seed 42 • ore, a forge and a building

| Branch | Ore delivered to Brinehaven | Iron made | First Tools | Tools made across both forges | Complete Lumber Camp bills | NPC ship margin |
|---|---:|---:|---|---:|---|---:|
| Ordinary | 9 | 6.8571 | D31 | 4.3549 | D32–35 Highhaven | 515.0948 |
| Redirect | 11 | 8.3809 | D17 | 4.5081 | D18–20 Highhaven | 713.6404 |
| Fleet | 11 | 8.3809 | D23 | 3.6065 | D90 Elmhaven | 834.2849 |
| Split | 12 | 9.0000 | D23 | 5.6500 | D32–35 Dunhaven | 753.9955 |

**Ordinary.** D1 Fairhaven had one Ore ready. Brinehaven needed 9.1875, with seventeen Logs already available. Merchant 004 positioned on D4 and purchased three Ore for 55.20 on D10. D14 net was 75.264 after 1.536 fees. Ten worker-days converted 1.05 Ore and 0.55 Logs into 0.8 Iron. Ore constrained work on 86 days. The smelter used 4.7143 Logs by D90 and needed no Log delivery. Cedarhaven received no Ore.

D25 Brinehaven had 5.3333 Iron. Five for Dunhaven cost 264.4 against an estimated 372.9875 net, a positive 108.5875 over at least eighteen round-trip days. A six-slot hull was present but there was no shipment to Dunhaven. The review log also shows merchant 001 tied to a minimum commitment and a D24 additional hull proposal missing materials. Merchant 004 had already selected Highhaven on D22. It paid 94.5333 for two on D26 and collected 160.1971 on D31. With the return to Brinehaven by D36 that earned **6.5664 per ship-day**, above the alternative's estimated 6.0326 before positioning. A missed input to Dunhaven can coincide with a reasonable commercial choice. Dunhaven produced zero Tools. A profitable-looking outward lane with no source stock cannot deliver them.

Highhaven produced 0.55 Tools on D31 and reached 1.1 on D32. The complete bill with four Planks, one Tool and 110 cash cost 372.0519 against the passive player's 1,800. D36 municipal use took a Plank, leaving three. Another went on D48. Merchant 001's second ship bought a Tool on D49 for Cedarhaven and another on D55 for Elmhaven, briefly leaving 0.7049 locally. These were in private cargo until D51 and D58. No private Tool stockpile or new construction occurred in the neutral forks. By D90 regional markets held 4.3549 Tools including four whole crates. All four eligible towns lacked Planks.

**Redirect.** Merchant 003 left Brinehaven empty on D0. It paid 58.8 for three Ore on D4 and received 75.264 on D8, clearing the hold for **2.058 per ship-day**. The first partial smelt on D9 made 0.5647 Iron. Autonomous trade then bought two on D12 for 118.709, delivering on D17 for 160.1971. The kit became complete on D18. On D21 another ship bought a Tool, leaving only 0.8032. Further Ore deliveries began D23 and Iron shipments reached Highhaven on D37 and D47. Dunhaven finally received one Iron on D87. The timing window stayed narrow.

The displaced Olives assignment earned 13.2703 across the fifteen days from D6 to final clearance, or 0.885 per day. Over D1–90 merchant 003's net receipts rose from 173.0867 to 616.1666 and its realized ship margin from 42.3775 to 179.8177. It ended with five Logs costing 78.3333 against three Grain costing 36 in ordinary play. Earlier access changed later assignments too.

### Freight capacity and ownership

| Ordinary fleet | Ships | Serviceable slot-days | Occupied | Loaded capacity | Empty sailing | Docked | Docked with cargo or itinerary | Unused at sea |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 7 | 8 | 2,880 | 608 | 1,088 | 1,274 | 518 | 60 | 1,754 |
| 42 | 6 | 2,520 | 439 | 1,000 | 1,056 | 464 | 69 | 1,617 |

Seed 7 spent 590 of 720 ship-days under way and 42 spent 438 of 540. The [fixed-lane estimates](depth.csv) distinguish theoretical gaps from service.

* Twelve missing Clay in a six-slot hull require 36 occupied slot-days, two shuttles taking at least twelve days with 72 total slot-days. That already exceeds a ten-day forecast. The redirect used 12 occupied of 36 actual slot-days. Brinehaven had Clay and a positive matched spread on 33 closes but some free docked capacity on only three of those. Two Logs from Kingshaven require 10 occupied slot-days and ten days round trip. Brinehaven's alternative requires six occupied and six round-trip days. Neither estimate includes waits.
* Ten missing Ore require 40 occupied slot-days and sixteen ship-days for two five-slot shuttles. The actual reroute used 12 occupied of 40 slot-days. The ordinary Ore lane was positive on 42 closes with some free capacity on eighteen. Five Iron to Dunhaven require 45 occupied slot-days, twice that much capacity with the empty return. The lane was positive on 53 closes with some free capacity on nine. The existing commitment and alternative outlet above limit what this implies about missed freight.

Adding a ship in 7 raised occupied slot-days from 608 to 617 under common ownership and 744 under split ownership. In 42 the corresponding figures were 439, 557 and 619. On 7 a six-slot ship added 300 reference value. The original owner had 1,762 cash and a 95.20 reserve. Splitting to 881 each left 785.80 each above reserve. On 42 a five-slot ship added 250 value. Splitting 812 into 406 each against 113.60 reserves left each 292.40 spendable. The extra reserve reduces aggregate working headroom and the smaller purses cannot pool financing. Both extra ships in the two ownership alternatives earned positive margins on each seed. The extra common-owner ship in 7 held a Plank costing 23 at D90. The other added ships had no cargo. More capacity helped some deliveries and failed to sustain others. These two examples do not identify a preferred fleet size.

## Seed 42 • what the player can sell

**Fish.** The [historical access trial](../task-3.5b/FOCUS.md) warned of a loss even on the first successful sale. Here the player holds until D54 and accepts every available shipment up to six, irrespective of profit. The ninety-day test ends D144. Dunhaven → Elmhaven takes seven days. The maximum gap of three Fish in the ordinary branch requires 21 occupied slot-days and fourteen ship-days round trip. Of 36 closes with buyers in the ordinary D1–90 trace, just eleven overlapped whole source stock. None of those full matched lots had positive net spread.

In the forced branch D54 showed two crates wanted but none ready. Positioning took thirteen days. D67 Elmhaven received three Bread and no longer wanted Fish. The buyer had 1,256.8645 in savings. Dunhaven had no whole Fish until D80. The player paid 30.5403 for one when only 28 net was on offer. Two rival Bread deliveries on D81 and D82 reduced the Fish allowance from two to one by arrival. D87 the player sold for 28, losing 2.5403. D88 retail consumed 0.1991 Fish and 0.0766 Bread. Remaining Fish covered that day's prospective order. D94 two more cost 57.8141 against 54.3199 net. Both sold on D101 at that loss.

Five crossings moved nine Fish over 63 occupied slots. Counting thirteen days to reach the source, thirteen waiting, five seven-day loaded legs, four empty returns and a final idle day gives ninety ship-days. Paid net of 245.2793 less 258.7265 basis lost **13.4472**, or 0.1494 per day. Households used 6.2986, a rival took one and 1.7014 remained in Elmhaven. Commercial rejection here protects working capital even when consumption is real.

**Mixed merchant.** The existing `original-1` merchant trades from D0. On D2 it paid 33 for a Plank in Alderhaven against Highhaven's 36.26 estimate. A rival sold one first on D5. D11 the player's net was 35.28. Three Logs bought on D17 cost 40.3333 and sold back in Alderhaven for 59.9107 on D26. That trip occupied eighteen sailing days and eight waiting days. Later, three Bread delivered D78 earned 129.36 net against 100.9728 cost and closed Elmhaven's Fish bid on D79. Over 90 days 39 crates sold for 1,109.4334 net against 846.4584 FIFO. This yielded **262.975**, or 2.922 per day, with two Olives still held at 32.6216. This is a different business and calendar window from forced Fish. The final C0 replay yielded 263.287.

**Industrial Consortium.** The ordinary Bakery started with two Flour, two Logs and 1,200 cash. Local rules bought each input up to one crate and offered all Bread without a price threshold. The player also collected three Flour in Brinehaven for 90.3333 on D4 and transferred it home on D8. D9–11 used the shipment. Twelve Bread accumulated by D12. Flour blocked D13 and the first fractional sale waited until D71. By D90 the firm made sixteen, sold 4.3377 and paid 195.8714 wages including 159.4218 on 74 blocked days. Gross 151.8195 less 3.0363 fees, 68.1309 FIFO and wages left **−115.2191**. Cash closed at 698.8455 after 454.0663 purchases. Inventory retained 385.9354 paid basis. Company Value fell from 2,411 to 2,294.6752.

This industrial branch's first Iron shipped D39 from Brinehaven to Dunhaven. D48 municipal use reduced Planks to two. D49 the first whole Tool was available but two Planks were missing. No full Lumber Camp bill appeared by D90. The same supply, payroll, sales and D49 kit observations held in the final C0 industrial replay. These are normal grants and prices with active rivals.

## Tailor • controlled comparison only

The existing isolated Brinehaven fixture on 42 removes rivals and replaces one public schedule before D1. With no Cloth, both Fine Garments and ordinary Clothing reported missing Cloth for all seven days. Supplying six Cloth and two Dyes left Fine Garments idle for lack of demand. Only the supplied Clothing schedule hired workers. It used 4.83 Cloth to make 3.5 Clothing, paid 15.375 for 35 worker-days and sold 0.2559 to households for 20.3872. Both the material and mode mattered. A normal player has no authority to make this experimental public switch.

## What changed in each branch

The [income comparison](PANEL.md) chooses the rate. Both forks start before the first shortage on D0 with the ordinary Full Sandbox Merchant, Ascension 0, StockOnly pricing, all rivals and ordinary endowments. Neither of these two specific openings has a starting private site or a ship at sea. Seed 7 has no Clay at Dunhaven and seed 42 has no Ore at Brinehaven. Both have Logs. The initial merchant sees potential supplying sites, no existing input stock there and no guaranteed future sale. Each branch runs through D90.

* **Ordinary** keeps the player passive and every NPC autonomous. Ships check current price, executable quantity, cash, capacity and any minimum or FIFO limit at the dock.
* **Redirect** sends one unassigned ship before the first NPC review. On 7, merchant 002 leaves Dunhaven for Brinehaven. On 42, merchant 003 leaves Brinehaven for Fairhaven. Each uses actual owner cash to take the largest available load within current destination demand, including any needed Logs after Clay on 7. The merchant tries to sell the actual accepted quantity immediately on return. Orders confer no reservation. The ship is then left to normal reviews, including any cargo it retained. A manually ordered D6 arrival can feed first work on D7. An automated sale during the D10 transition precedes D10 production.
* **Fleet** adds a single empty copy of that company's ship at its actual D0 dock, inside the fleet cap. Initial money, population, stocks, jobs, random states, companies and decision rules remain as configured. **Split** gives that same ship to a new independent carrier, splitting the original owner's cash in half. The new company shares the parent's initial profile, personality, home, preference, first review and initial random state, with a separate controller, accounts, operating reserve and later draws. The original owner retains its own ship. This changes competitive position and review order as well as financing. The simulator checks original local stocks, population, institutions, opportunities and aggregate money. The reducer checks identical ship configurations and aggregate cash between treatments. No added ship enters a normal start, construction history or playable save.

Trade margin equals paid gross less actual fees and FIFO basis released on those sales. Spending on retained loads remains tied up. Reported net and margin exclude wages, capital, changes in held goods and future receipts. A ship's additional opening reference value is an endowment for this experiment. There is no separate per-day ship maintenance charge. All voyages use the real lane duration, including positioning and any empty return. Current quotes do not ensure an available hull or an attractive rate of return.

## Reading the evidence

[Freight and finance](freight.csv) separates aggregate NPC ship observations from the named actor's results. Loaded, Empty and Docked count **capacity slots multiplied by days** in each state. Occupied counts actual carried slots on loaded legs. Every physical progress step counts including the arrival day. SpareAtSea includes empty return slots. CommittedDock counts docked capacity with cargo or an itinerary at the start of that transition. The remainder is an upper bound on idle capacity. Neither category measures transferable ships at a particular source.

[Lane observations](depth.csv) use the ordinary branch's end-of-day stock and an empty reference hold matching the redirected ship, at the same owner's fee prefix. A ship elsewhere remains elsewhere. Overlap counts closes with a whole crate both present and saleable. Positive counts those with a positive spread across the **full currently matched lot** before travel or positioning. A smaller parcel can have a different spread. Free-positive additionally requires some empty, unassigned NPC capacity physically docked at that source. It does not assure capital, a large enough hold, room after reserve or a profitable return. The raw quotes include cash, accepted quantity, acquisition cost, net proceeds and both stocks.

Each maximum gap comes from one closing snapshot. The lower bound in occupied slot-days equals the whole-crate shortfall multiplied by travel days. The round-trip column counts ship-days for enough full-capacity shuttles including returns. It omits positioning and waits. Both are conditional requirements, even when no supply is ready. Do not sum substitute outlets, alternative sources for the same shortfall or repeated observations of a rolling ten-day need.

[Public production](sites.csv) counts each limiting reason even if a partial shift also produced output. Days counts positive visible output. Hired uses millionths of a worker-day. Observed use and retail cash cover actual local Pottery purchases. All amounts in the archived files and tables use 10,000 subunits per crate, coin or reference point unless labelled as whole slots, days or percentages. [Daily records](lane-cases.json.gz) also contain rival shipments, original commands, competing public recipes, municipal consumption, private custody, construction bills, fixed-lane quotes, industrial work, wages, actor accounts, bounded reviews and the isolated Tailor trials. In those records the utilization field Retained is the difference between ship purchases and ship-sale FIFO. Transfers to a warehouse can also account for this difference. Use actual cargo and closing owner accounts for custody.

## Replay and integrity

The runner uses `samples/SaltAndLedger.Demo/Economy35cLogistics.cs`, `Economy35cLogisticsTrips.cs` and `Economy35cLogisticsTrace.cs`. The [measurement lock](freeze.json), [run manifest](lane-run.json) and [separate default checks](playtest-check.json) identify each executable, input digest and compressed evidence file. The diagnostic covered eight 90-day forks, three 90-day ordinary starts, one 144-day Fish trace and 28 Tailor observations. All 1,162 transitions completed in 34.47 seconds elapsed on the measured host. The three C0 starts added 270 days and 98 verified itinerary settlements on the final Demo. Their complete per-case files also matched the earlier C0 preflight byte for byte. Historical and provisional results stay separate.

Run the following from the repository root. The first command checks and regenerates summaries in memory from both archives. It needs no game build or scratch directory. The remaining commands are optional exact replays after the [Release build](METHODS.md). Use fresh output directories. An explicit C3 launches the diagnostics. Omitting the override launches only the three fresh play-card starts on the normal default. The reducer compares raw case hashes with the corresponding archive and prints both build identities. A change to effective settings or a trace fails the comparison.

```powershell
.venv/Scripts/python tools/economy35c_lanes.py

$demo = "samples/SaltAndLedger.Demo/bin/Release/net10.0/SaltAndLedger.Demo.dll"
dotnet $demo data/content.json --economy-35 --suite lanes --income C3 --out work/35c/replay/lanes
.venv/Scripts/python tools/economy35c_lanes.py --compare work/35c/replay/lanes
dotnet $demo data/content.json --economy-35 --suite lanes --out work/35c/replay/card
.venv/Scripts/python tools/economy35c_lanes.py --compare work/35c/replay/card
```

The original full study ran with `work/35c/panel/locked/SaltAndLedger.Demo.dll` into `work/35c/logistics/measured`. The no-override rerun used the first verification Release Demo (`6768EC7A`), writing to `work/35c/logistics/final`. After the resume preflight change the final Release Demo (`088CE89B`) reran the three ordinary starts in `work/35c/replay/card`. All three raw record hashes matched again. The measured binary predates the no-override CLI path. The following commands show how the compact archive was originally built using the locked study rows and how to reproduce it into a fresh destination if those raw inputs are retained.

```powershell
.venv/Scripts/python tools/economy35c_lanes.py --source work/35c/logistics/measured --panel work/35c/panel/income --archive work/35c/replay/summary
.venv/Scripts/python tools/economy35c_lanes.py --playtest work/35c/logistics/final --archive work/35c/replay/summary
.venv/Scripts/python tools/economy35c_lanes.py --archive work/35c/replay/summary
```

There is no partial lanes resume. Preserve any error file with the failed command history, revision and last observations, and start again in an empty directory on the same pair of binaries. For individual records, decompress the JSON and look under `batch` by case name, for example `42-ordinary` or `7-redirect`. Day array element zero is the D1 close. Instant player orders after that close appear separately under trades and commands. The digests of opening and closing playable saves are retained without distributing saves.
