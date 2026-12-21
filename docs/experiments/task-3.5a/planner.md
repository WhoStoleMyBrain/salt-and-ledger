# Live companies and procurement

These are controlled proofs of capability, independent of the campaign and seed panels. [Raw fixture observations](planner.json) include the initial quote, subsequent reviews and payments. Day numbers in the log refer to the committed snapshot at the start of an action. Thus day 62 in the fixture is the transition from D62 to D63. All amounts in the file are raw subunits, with 10,000 per coin or crate. Sale events show gross market expenditure. Fees are counted separately.

## Reproduce

From the repository root, after locked restore and Release build, run

```powershell
dotnet test tests/SaltAndLedger.Simulation.Tests -c Release --no-build --filter "FullyQualifiedName~Procurement35aTests" --logger "console;verbosity=detailed"
```

The two-port fixtures use the Full catalogue, physical work and warehousing, existing public quote schedules, current fee and labour rules, one NPC hull with six slots, 1,200 coins for the company and ordinary reviews starting on D8. They explicitly supply ports, initial stock, two-day travel and a willing buyer. The player remains passive throughout the live trade trials.

| Autonomous case | Observed outcome through D90 |
| --- | --- |
| Two producing farms, a surplus of Grain and a hungry destination | 20 deliveries of three crates, 660 coins gross, 540 cost of sold goods, 13.2 fees. The next 27-coin cargo was in transit. Cash rose 79.8. |
| Same world with equal fixed buy and sell prices at both ports | No orders. Fees would make each exchange loss-making. |
| Two public processors, initial Ore and fuel, an eligible farm with Planks but no Tools | The company chose project supply on D8 and D56. It delivered Ore on D10, 16 and 22, Iron on D30, 34, 38 and 42, then Tools on D58. It withdrew from Iron shipping on D50. It paid 528.6085 for the farm on D62. The same step produced and sold 0.792 Grain for 8.712 gross. |

The industrial fixture started with no Iron or Tools. The first quote was three Ore, two Iron and one Tools. The company bought goods again on the open market when they became available. The smelter and workshop owned all their own output. The original distant quotes for Iron and Tools were unprofitable. Those legs executed only when repricing made a trip pay. Ordinary profitable shipments supplemented the project decision. No scripted command accelerated production or sent a ship. Closing company cash was 948.6132 against 1,200 initially. The company earned 277.2217 in operating surplus, with trading included. It did **not** recover its construction expenditure by D90. No standalone farm profit is inferred.

A separate interference test buys out all twelve Ore with the competing player's legal dockside purchase after the first plan is quoted. The same search reports the missing input. The company neither sold Ore nor built. For persistence, the separate named Merchant seed 42 test reloads paid Ore in transit with active rivals, checks cargo, settles, advances, requotes the target and compares exact saves. Custom two-port fixtures are outside the named-world save contract.

The private Tailor probe gives the town 1,200 residents, a market with 20 Cloth and the company four Cloth. No Dyes are available. The private site kept the opening Fine Garments recipe through D8, selected ordinary Clothing at its strategy review and produced 0.5 Clothing on the next step for 1.5083 wages. The field `employed` in the fixture log is the available workforce of 600. This fixture establishes private control only. Daily1 public sites still use their scheduled recipes.

The Release test host timed 24 repeated quotes of the three-stage plan on this machine after warm-up, including public analysis construction. They took 193.876 ms in total and allocated 11,560,896 bytes on the test thread, or 8.08 ms and 481,704 bytes per quote. Other verification jobs ran concurrently. This is a fixture measurement. The live path reuses its analysis and checks at most one project per eligible review.

## Controlled build comparison

The original and correctness-only frozen builds produced identical fixture reviews and cash events. D90 outcomes below use one company per arm. These worlds are designed to separate access from profitability. They do not measure how frequently generated worlds present a comparable opportunity.

| Observation | Original | Correctness only | Planner |
| --- | ---: | ---: | ---: |
| Settled Grain trips | 20 | 20 | 20 |
| Equal-price trips | 0 | 0 | 0 |
| First step Clothing after review | 0 | 0 | 0.5 |
| Industrial arm gross sales | 457.9996 | 457.9996 | 817.9441 |
| Industrial arm operating surplus | 75.6873 | 75.6873 | 277.2217 |
| Industrial arm construction paid | 0 | 0 | 528.6085 |
| Industrial arm D90 cash | 1,175.0657 | 1,175.0657 | 948.6132 |

The earlier companies had bought Tools on D88 but had not yet sold them at D90. The planner company had 226.4525 fewer liquid coins when compared with either earlier arm. The earlier Tailors kept a Dye-dependent recipe with no Dyes and paid 1.5083 for zero Clothing. The comparison uses a test-host copy of these four cases that only logs observations and omits calls to the new search API. The historical binaries have no such API. The local comparison harness, matching binaries and logs are retained under ignored `work/35a/`. The digests of the simulation assemblies and the observations are in [planner.json](planner.json). The planner fixture results were also checked again after the foundry repair.

To replay the matched observation against the two retained controls and the first planner build, use fresh test directories in PowerShell.

```powershell
$probe = "work/35a/planner"
foreach ($phase in "before-bin","fix-bin","main-bin") {
    $out = Join-Path $probe ([guid]::NewGuid().ToString())
    Copy-Item "$probe/compare-bin" -Destination $out -Recurse
    Copy-Item "work/35a/$phase/SaltAndLedger.Simulation.dll" -Destination $out
    dotnet vstest "$out/SaltAndLedger.Simulation.Tests.dll" --TestCaseFilter:"FullyQualifiedName~PlannerFrozenComparison" --logger:"console;verbosity=detailed"
}
```

## Foundry regression

A world-generation check exposed an exception in the first planner build. The minimal regression uses a project town with three Iron. Its foundry kit required two Iron and three Tools. The tool supplier already had one Iron and needed another three whole crates from the project town. The first implementation priced a purchase of two Iron from the now empty local market. The isolated `FoundryCannotUseTheSameIronForToolInputsAndConstruction` test reproduced the exception twice, once for each loading policy. It now returns an unavailable Iron supplier with the snapshot intact. Each planned input is checked before depletion. The search recomputes construction deficits after earlier deliveries, then checks all lines against the final projected market before repricing. This is a feasibility check with no change to physical production or kit sizes.

## Behaviour and bounds

* Before shortlisting commercial prospects, exclude markets that cannot afford one whole crate and those whose final one-crate marginal purchase and sale edges fail the existing fee test. Filter reserved prospects and buyers beyond the firm's working budget. The prior ranking could fill a bounded shortlist with attractive nominal spreads on insolvent markets. Final decisions still require itinerary pricing, position and a comparison with other uses of the hull.
* Previously the local construction check stopped at a missing line. A reviewed company can now examine its strongest otherwise eligible missing-kit project using an unassigned empty docked hull. The proposal must pass the existing operating reserve, reliability and payback tests. The search forecasts upstream inputs recursively from the catalogue. It first ranks available suppliers by coverage, ask, travel time and ordinal name. When stock is absent it considers one enabled public supplier ranked by input availability, route and ordinal identifier. It checks projected public production, output limits, local payroll, whole-crate capacity, current buyer budgets and remaining material quantities. It allows up to four dependency edges, 24 transports, 64 requests and a maximum 30-day production window per stage. There is no exhaustive backtracking.
* The quote charges purchase costs and the local construction payment before any projected sale. It treats repeated loads as sequential trips and includes positioning and estimated wait time. For a missing line, full-bill mode carries the quantity still required after owned stock. Already complete lines need no shipment. A loaded vessel cannot contribute cargo directly to a bill. Existing company stockpiles and public purchases determine the actual price.
* Only the first available and independently profitable leg can become a live temporary itinerary. Ordinary review and execution check cash, commitments, exposure, prices, capacity and stock. Each new decision recomputes the prospective project from current state. No future order, sale or reservation of processor output is recorded. Poor results use the existing withdrawal, cargo recovery and reassignment logic. A started commercial voyage can still settle profitably if its intended construction project becomes unavailable en route. The quote is an estimate, with future labour, competitors and withdrawals uncertain. The normal route planner can combine connected voyages. The procurement search prices separate transports and leaves consolidation to execution and policy.
* The private mode review uses active daily recipes and switches only an unencumbered NPC site to a better funded margin at the next production boundary. It checks mandatory input depth, inventory value, payroll, headroom, market payment and recent household baskets. Freight obligations keep the committed recipe. It does not choose player or public modes. Warehouse policy, protected daily inputs, staffing costs and loaded business validation now follow the selected recipe. A linked upstream construction forecast also checks the physical bill. No changes were made to the save schema, content, review cadence or grants.
