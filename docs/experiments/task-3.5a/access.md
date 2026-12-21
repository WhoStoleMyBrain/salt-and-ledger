# Why did both shipping policies deliver the same cargo?

The ten Full Merchant starts yielded the same physical outcomes for both shipping policies. The policies made different plans in five worlds. Their first loading instructions differed only once. By the time the ship reached that supplier in seed 42, its inventory had fallen below four crates.

[Paired comparisons and seed 42 replay](access.json) record raw subunits. One crate or coin is 10,000. Dates are the committed snapshot before the player's actions. D90 measurements thus precede the sale at that dock. All grants, prices, payroll, generation and competition were unchanged.

## Paired trials

Each arm reviewed the same eligible timber project every 16 days from D0 through D704. When a line was short, the deficit arm sought the missing quantity. The full-bill arm sought that whole line after subtracting owned stock, including the portion presently on the local market. Neither re-fetched a fully covered line. The estimate could span multiple trips. Only the next trip was attempted. Current executable stock, cargo space, buyer funds and company cash determined loading. The policy replanned at later reviews. It had no claim over stock between reviews and no dedicated reservation for the remainder of an incomplete load.

| Outcome | Deficit | Full bill |
| --- | ---: | ---: |
| Project reviews | 450 | 450 |
| Ship occupied | 49 | 49 |
| Projection found a complete path | 31 | 30 |
| Insufficient staffed production within the forecast horizon | 4 | 4 |
| A projected market could not fund one whole crate | 366 | 367 |
| Of those, the unfunded purchase was Logs | 328 | 326 |
| Dispatches | 39 | 39 |
| Delivery events at the intended destination | 34 | 34 |
| Stranded observations | 5 | 5 |
| Fallback sale events | 5 | 5 |
| Paid timber projects | 0 | 0 |

Projection counts include the full dependency search. A failed later stage can still leave an exploratory first trip. The logs identified eight such reviews under deficit and nine under full bill. Event counts include partial sales. They do not measure unique cargo lots. At the final review, nine starts in each arm stopped at the purchase of Logs. In seed 5 the vessel remained committed and closed holding inventory with 96.532 coins of paid basis.

Of 450 paired reviews, ten had different logged proposals or blockers. These were D32, D48 and D96 in seed ?734282136, D64, D80 and D96 in ?42, D32 and D64 in 42, D48 in 2 and D16 in 6. Only D64 in 42 changed the logged first leg. Across all ten pairs the dispatch, delivery, stranding and fallback-sale logs matched exactly. The strategy counters, opening and closing save hashes and all thirteen checkpoint records including D0 also matched. These are ten paired observations. Logs only record the projected total and next leg, so unpublished later legs cannot be compared directly.

## Seed 42

The first shipment moved three Ore, followed by two separate one-crate Iron deliveries. The target town's own workshop made Tools. On D64 the proposed Lumber Camp needed one crate of Tools and four of Planks. Tools were already covered. The target market held one crate of Planks. Both policies sent the empty ship to `town_001`.

| Observation | Result |
| --- | --- |
| D64 quote | Source stock was 4.4214 Planks. The deficit arm requested three crates, full bill four. |
| D72 | Municipal use took one crate each from the source and target. No rival bought those crates. |
| D77 loading | Source held 3.4214. Both bought three for 103.7358. Ten free cargo slots, 1,858.7784 company cash and a 205.8239 reserve left ample room. The target had 620.3126 against 158 gross for four. No purchase quote for four existed at the source. |
| D90 before sale | The ship held three Planks. Public markets held just 0.6666 in total. The target held none. |
| D90 sale | All three sold for 120 gross and 117.6 net. The bill remained one crate short. |
| D96 next review | Another municipal withdrawal left two Planks at the target. No other market had a loadable crate. The upstream sawmill at `town_006` had 5.9201 against 22 gross for one Logs. |
| D108 and D120 | Further municipal withdrawals took the remaining two. |
| D180 | No Planks remained in markets or on ships. The player's 1,872.6426 cash exceeded the original 1,800. No timber site had been built. |

A round trip from the target to the original supplier took 26 days. Even an immediate departure after unloading on D90 could only reach it on D103 and return on D116. The next review on D96 implied D109 and D122. There was no whole crate of Planks available elsewhere at any observed opening from D91 through D719. This finding concerns the actual path. It leaves open other interventions before depletion.

## Could the same ship have picked up the fourth crate on the way?

Two additional scripted forks reloaded the full-bill state before the D77 purchase. Each bought the same three crates at the dock and visited exactly one other supplier with a whole crate visible on D77. The ship tried to buy the fourth, then sailed to the target and tried to sell its cargo. Rivals and municipal withdrawals remained active. Both branches stopped at the first sale attempt.

| Additional supplier | D77 stock | Arrival stock | Attempted sale at target |
| --- | ---: | ---: | --- |
| `town_006` | 1.6666 | D85, 0.6666 | D95, 38.773 cash could buy zero crates. Three remained aboard. |
| `town_008` | 1 | D86, 0 | D90, sold three for 117.6 net. |

The other whole crates were consumed on D84. These were the only two extra suppliers offering a whole crate at D77. Adding one of these stops could not complete the kit. The direct full-bill trip had requested four and legally loaded the three available. It then faced a fresh shortage with no timely whole-crate source. A different earlier dispatch or order of procurement is outside this comparison. The scripted 3.5 freight intervention already demonstrates that an earlier trip can change access.

## Reproduce

The isolated probe uses the measured Demo and Simulation assemblies from `work/35a/entry-bin`. It verifies their SHA-256 digests and the content digest against `manifest-0.json`. It compares all ten recorded pairs, then calls the archived research policy for both seed 42 runs sequentially. Opening and D720 exact save hashes, every logged action, all market cash balances, company cash and regional market and ship Planks at D90 and D180 must match. These checks are independent of measurements in the original host. Detailed changes show stock before and after the daily step, with player commands already executed. Views on D77 and D90 are duplicated deliberately to show before and after those commands.

Run from the repository root with .NET 10 and Python 3. The probe creates a unique temporary build under the ignored `work/35a/planner` directory.

```powershell
python tools/economy35a_access.py --output work/35a/planner/access-replay.json
Get-FileHash docs/experiments/task-3.5a/access.json,work/35a/planner/access-replay.json
```

The measured cases are in `work/35a/measured/access`. To regenerate them separately, use a fresh path with the retained binary and pass it to the probe as `--cases`.

```powershell
dotnet work/35a/entry-bin/SaltAndLedger.Demo.dll data/content.json --economy-35 --suite access --days 720 --workers 1 --out work/35a/planner/access-cases
python tools/economy35a_access.py --cases work/35a/planner/access-cases --output work/35a/planner/access-fresh.json
```
