# Task 3.5a · Can trade sustain a town?

**No. The corrected economy still loses sustained autonomous trade.** All 150 cases completed through D720. In the last 60 days of the 100 neutral Full worlds, none of 510 firms made a ship sale. One local warehouse sold 0.006 crates of Dyes. No NPC firm built a new site in 720 days. All economic values, geography, grants and opening modes stayed frozen.

| Measure | Before | After |
|---|---:|---:|
| D661–720 median Food coverage, historical 100 → confirmation 100 | 44.005% | 44.467% |
| Same window, median employment | 25.37% | 25.18% |
| Worlds with no Everyday retail in 720 days | 58/100 | 54/100 |
| Worlds making Tools | 12/100 | 12/100 |
| Fresh matched ten, D661–720 Food, original → final planner | 38.07% | 37.84% |
| Fresh matched ten, Tools, local access → either shipping arm | 1/10 | 9/10 |
| Matched upgrades with a new player industry, old → new policies | 0/30 | 0/30 |

The historical comparison spans multiple changes. In the fresh ten, the precision-only Food median was 37.50%. The final planner beat the original on four seeds and fell short on six. The median paired change was nearly zero. [Matched comparisons](experiments/task-3.5a/MATCHED.md) · [Full and Core results](experiments/task-3.5a/CONFIRMATION.md)

1. **Food disappeared first, then the buyer lost purchasing power.** The original seed 42 town_005 ran out after D54 with 656.5901 market coins still available at D55. Six Fish sold D74, but on the earliest repeat at D88 the market had 8.3637 against 126.384 gross. After repairs, rival Bread helped temporarily. Fish first sold D82. By D96, 114.7023 in retail receipts could not offset the first gross payment, 109.9998 to other suppliers and 227.5505 payroll. Only 8.7591 remained against 111.8038 for six. The partial fork sold one on D100. Five stayed aboard. No third trip sailed. The buyer could have funded six immediately after the first sale through D87, while the ship was away. It could not draw on household savings. [Cash, partial orders and temporary affordability windows](experiments/task-3.5a/forks/README.md)
2. **Everyday supply failed before discretionary demand.** Pottery reached paying households earliest in natural play, on D9 in seed 7 after four Clay arrived. Clothing could sell on D1 in a stocked Tailor experiment. A mode change without Cloth failed. Public sites lack an autonomous switch. Actual Everyday output was only 1.43% of nominal need. Nobody spent a discretionary coin after D360 across the 100. [Input and retail chains](experiments/task-3.5a/chains.csv)
3. **Some idle ships missed profitable early trades.** On D49 a lawful six-Cloth alternative sold on D52 and returned by D55. It earned 85.8795 after fees and basis and left the company 27.1605 ahead of its actual action. At D660 the independent search found no positive single-cargo return for any of the six docked hulls in either inspected world. Longer combinations remain possible. [Actual and alternative decisions](experiments/task-3.5a/forks/missed.csv)
4. **Entry is legal, yet liquidity recovery is unproven.** The scripted merchant built a Lumber Camp on D68 but was 378.8705 coins behind holding at D90. A controlled autonomous company procured, built, operated and sold, ending 226.4525 behind the earlier controls. In ordinary play none of the 510 NPC firms entered a new industry. All three upgraded player strategies only traded. On seed 42 municipal use took the fourth Plank before arrival. Neither alternate source retained a crate long enough. [Procurement replay](experiments/task-3.5a/access.md) · [Actual NPC tests](experiments/task-3.5a/planner.md)
5. **Campaign starts work.** All 12 combinations started, resumed and correctly lost at the passive deadline. The active witness passed. Campaign difficulty and typical win rates remain unknown. The licensed Editor passed 74 EditMode and 93 PlayMode tests. Windows Mono passed 200 UI checks across both resolutions and all four scales, including a player rerun with the final color fix. Rendered panels were inspected. Physical devices, OS focus and DPI were outside this automated test.

The repairs retain paid fractional work and material basis, correct output forecasts, and let private firms choose modes and search backward through paid suppliers. No public controller, funding scheme or economic adjustment was introduced. [Precision and save compatibility](experiments/task-3.5a/precision.md) · [Verification](experiments/task-3.5a/VERIFICATION.md) · [Unity matrix](experiments/task-3.5a/unity.md)

Reproduce the first failure and repeat Fish, Tools, replay, resume and summary checks with the exact [commands and build identities](experiments/task-3.5a/METHODS.md). The [archived case list](experiments/task-3.5a/manifest.json) records 150 cases with no omissions. Separate controls, replays and campaign checks are outside that count.

## Three decisions for review

1. **Should a town release input-starved public jobs before hiring?** On the repaired Fish bridge 143.0563 coins went to zero-work payroll. Releasing one site reassigned its workers and saved nothing immediately. Test a single pre-hire hold for one missing-input site across the matched ten. Measure next-arrival buying power and lost household income. It could preserve import cash but reduce jobs and the value of timely player resupply.
2. **Should public workshops be allowed to choose a basic mode?** No neutral Full world produced Clothing or Shoes. A stocked switch helped immediately, but the natural unstocked Tailor still failed. Test only a funded, supplied Tailor's choice between its current mode and Clothing on the next legal day. It could open retail sooner at the cost of displaced luxury output and player specialization.
3. **Can a merchant secure paid construction materials during transit?** The access arms often enabled Tools but never assembled a complete bill. A scripted merchant did, while falling behind passive cash. Test one expiring, fully prepaid local material hold against the existing open market. Track delayed municipal use and rival purchases as well as builds and liquid recovery. Better coordination could also let wealthy firms lock competitors out.

All three are proposals. None has been implemented.
