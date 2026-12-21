# Fish, Everyday supply and starting an industry

These are separate, reproducible interventions on the [measurement binaries](studies.json). Run the [focus suite](METHODS.md) for each model. All trial files use 10,000 subunits per crate and coin. No stock or cash is supplied outside opening rules, except the explicitly stocked Tailor fixture. None of these trials contributes to the primary 190 cases.

## An early shipment that worked

In the unmodified Full C neutral pilot on seed 42, Merchant 004 bought three Iron Ore in 006 for 55.20 coins on D10. The ship delivered to 002 on D14. The town offered 27 for the first marginal unit, falling to 24 by the last. The [actual receipt](ore.json) was 76.80 gross, 1.5360 fees, 75.2640 to the merchant and **20.0640 realised margin**. Later that day the smelter used 1.05 Ore and 0.55 Logs to make 0.8 Iron. This was an ordinary sale with competing merchants active.

## The same buyer on D96

Hold every physical and financial field fixed on [the original D96 Fish snapshot](d96.json). The buyer has 8.7591 market coins. The held cargo is six Fish with 111.8038 gross across marginal edges from 24 to 13. Only the settlement policy changes in the pure buyer preview. The snapshot and save hash stay unchanged.

| Policy | Accepted | Result |
|---|---:|---|
| A | 0 | Even the first crate costs more than the buyer can spend. |
| B | 6 | Use 8.7591 locally and supply exactly 103.0447. Gross 111.8038 splits into seller 109.5677, market 1.1181 and households 1.1180. |
| C | 0 | Existing 3.2126 Fish cover the 1.9911 assigned household use. Bread also competes for Food. No unmet industrial, construction or municipal Fish use remains. |

This compares three quotes on one A world. The following journeys test actual sales from each world's own D0. No balance or save was migrated.

## The same legal shipping rule through D180

From a normal seed 42 Merchant start, hold to D54, reload with all rivals active, then sail to 004. Load up to six whole Fish and sail to 005. The first shipment tests access. Later shipments require the visible bulk bid after fees to exceed cost and time to arrive by D180. The rule uses the 3.5a price screen, so it can misjudge the final buyer. At the dock, retry the actual permitted depth each day, accept partial loads and retain the rest. Stop shipping after D180. Continue all worlds through D720.

| Policy | First opportunity | Second | Third |
|---|---|---|---|
| A | Bought six D67. D74 refused. D82 sold all six, 136.5196 margin. | D96 refused. D100 sold one, 22.9521 margin. Five remained at D720. | Never unloaded the rest of the second load. |
| B | Six on D74, 136.5196 margin. | Six on D88, 117.2809 margin. | Six on D102, 132.9072 margin. |
| C | No whole Fish on D67. D80 bought one for 30.5403. D87 sold for 28 net, loss 2.5403. | At D94 two cost 57.8141. Current net was 54.3199. The ship did not depart. | No third journey. The second remained unprofitable. |

B completed eight six-crate deliveries by D172. At 005 cumulative basic Food coverage over 720 days was 14.46% in A, 63.14% in B and 19.58% in C. Retail Fish use was 7, 31 and 4 crates respectively. Buyers and other ships can move goods too. Paid retail volume includes all sources and cannot identify the original supplier.

[All attempts and settlements by journey](fish.csv) give gross fees, dates, depth, rival Bread, historical FIFO, retained cargo and subsequent Fish purchases through the next arrival. [Welfare on both shores](welfare.csv) includes Food, Everyday, actual jobs, earnings and savings through D180 and D720. The detailed action and town bridges retain daily retries and individual settlements for [A](A-partial.json.gz), [B](B-partial.json.gz) and [C](C-partial.json.gz).

### Deliberately dumping Fish

In [the forced C branch](C-dump.json.gz), keep buying every available whole Fish up to hold capacity without a profit screen through D719. Wait until each load clears. The merchant sold 47 crates across 19 loads and lost **48.0614** in realised FIFO margin after fees. Every completed load lost money. Retail used 45, rival ships took a net two and final Fish stock was zero.

A particularly revealing rejection occurs on D171. There is no Bread, no Fish, no current household money and no wage payment. The marginal bid still reads 29. The seller has two Fish worth 55.4284 gross at those price edges, and civic money is 1,253.4077. **The households cannot afford another delivery.** The first crate sells on D184 and the second on D351. On D694 the final three-crate load finds room for one. The two retained crates finish selling by D708. A high marginal bid does not reveal the wait or likely profit.

## Everyday needs and the Clay route

[The old 1.43%](denominator.json) is output divided by the nominal minimum. The calculation is 16,050.423 reference satisfaction divided by 1,125,255.6, or 1.42638%. There were 28,131,390 resident-days at 0.04 each. Basic carry across the observations added 11.2876 to the separate retail floor denominator. Actual household use including any discretionary purchases was 15,861.8889. Nominal desire is the full daily target at current wealth. The new panel keeps this separate from floor, production, delivery, stock and use.

At full output one Pottery Shop supplies 0.8 crates daily at 36 reference each. The 28.8 points can cover 720 residents' minimum if every unit can reach a paying customer. Ship lots, recipe inputs, other uses, working time and geography matter in practice.

* Seed 7 A first sold Pottery to households in 005 on D9 after a four-Clay delivery. The shop used 0.824 Clay and 0.24 Logs and made 0.64 Pottery. Households bought 0.1666. In B, 005 still started on D9 and had 329 crates of Clay delivered by D720.
* In C, 004 first processed and sold on D10. The four-Clay shipment also supplied Bricks. That recipe took 1.45 Clay and 0.3 Logs. Pottery took 1.03 Clay and 0.3 Logs, releasing 0.8 Pottery. Retail paid 8.1. Across 720 days the shop used 7.5602 Clay and 2.202 Logs to make 5.872 Pottery, all bought. It recorded 283 Clay-limited days and 433 Logs-limited days. No Logs arrived by ship there.
* C's 005 began with Logs and received no Clay. At least one whole Clay was present in another market on every closing day. No carrier made the delivery. Regional availability and local purchasing access diverged throughout this run.

Inspect [shop totals](pottery.csv) and the [A](A-pottery.json.gz), [B](B-pottery.json.gz) and [C](C-pottery.json.gz) day traces. A limit may apply to partial work. Stock in a remote port does not guarantee a financially viable shipment.

The [separate Tailor diagnostic](tailor.csv) uses seed 42 without NPCs. Replace only the target public schedule before the next day's hiring step. In the supplied fixture add six Cloth and two Dyes in both mode branches. No scheduled production controller was added to the game. With no Cloth, switching produced no Clothing. With supply, only the switch to ordinary Clothing unlocked D1 sales. All three models sold 0.0365 Clothing in that comparison. C paid for five worker-days in the supplied Clothing case and none in the other three D1 cases. The experiment establishes an available mode and buyer. Procuring Cloth remains an independent problem.

## A paid Lumber Camp and the interrupted supply chain

The [complete bill and operating history](timber.json) repeat the buffer variant of the earlier paid witness. Use ordinary Merchant funds, visit the Ore mine, support the smelter, move Iron to a Tools producer, then seek a timber site with executable Tools depth and Planks. Wait at most 14 days for each supply. Where Planks are short, carry the entire bill's line as insurance. Let rivals and municipal withdrawals compete throughout. Try construction once. As in the original witness, the new site gets no automatic stock-sale policy. The neutral company otherwise holds 1,800 cash and 2,300 Company Value.

| Model | Attempt | D90 cash | D90 Company Value | Later outcome |
|---|---|---:|---:|---|
| A | D68 in 004, paid 364.0066 | 1,421.1295 | 2,672.0295 | First paid output D69. No pool sale or liquid recovery. |
| B | D46 in 008, paid 372.6085 | 1,194.7399 | 2,579.7399 | First paid output D47. No pool sale or liquid recovery. |
| C | D63 in 005, short two Planks and one Tool | 1,800 | 2,300 | No paid order or production. |

A and B each finished with 36 Logs produced. Both show how book wealth can initially rise while spendable cash falls. The absence of a sale rule matters. The measured result does not imply that all possible owners would lose money.

In C no Ore was on the selected mine's shelf at the D22 cutoff. At 002 one Ore and 0.5239 Logs made 0.7619 Iron on D35. The merchant left D40 without a whole crate. On D46 the second Ore and 0.5238 Logs took output to 1.5238, six days too late for the merchant's wait. This is a timing failure of the script under the rules. Check actual voyages and production in [A](A-timber.json.gz), [B](B-timber.json.gz) and [C](C-timber.json.gz). [Research strategies](entry.csv) and [autonomous firms](actors.csv) are separate ordinary cases.

### Ordinary C strategies on the same seed

The [Merchant](actors.csv) used six ports, sold ten products in five towns and completed twenty positive ship circuits. Its 61 sale receipts through D718 covered 116 crates. Gross sales of 3,389.091 less fees of 67.7816 and FIFO releases of 2,678.1309 left 643.1785 trading income. Cash reached 2,443.1785. This is a mixed-cargo alternative to the forced Fish losses.

Each [research policy](entry.csv) found deficient construction materials on all 45 investment reviews. The specialist completed five procurement deliveries, the integrated trader nine and the value seeker seven. None secured a full bill in time. The value seeker aimed at a Jeweller in 005, short four Bricks and two Tools at D0. Seven Tools changed hands before D720. Two went into boosts and two into construction. The remaining 2.3114 Tools in regional stock give no assurance of an executable local bill. See the individual procurement logs and checkpoints in [the C panel](C.jsonl.gz).

The [NPCs](investments.json) demonstrate a useful distinction. On the passive start a rival built a Lumber Camp in 005 on D145 for 419.6085. It produced paid output that day. Its owner regained the pre-order cash balance on D226 despite no matching warehouse sale. On the mixed Merchant start a different company opened a Fishery in 005 on D181, made paid output immediately, sold matching output from its pool on D220 and recovered cash on D289. These are separate worlds with the same physical opening and different player actions.

### Integration with an operating business

The independent [Industrial stress trial](C-bakery.json.gz) on C, seed 42, starts with the normal granted Bakery and 1,200 coins. Buy Flour and Logs locally up to one crate and offer all Bread locally. When either input stock falls below two crates, use the ship to bring up to three from the nearest currently accessible source for the lower-stocked input. Unload with the normal no-cash warehouse transfer. Wages continue even when idle.

The ship delivered 29 input crates at a total cost of 756.9519, included within 1,264.2848 in inventory purchases. Gross sales reached 1,424.5832. FIFO released 1,179.5176, service fees took 28.4916, and wages took 1,331.8067. The after-expense loss was 1,115.2327. Cash ended at **0.0001** with 84.7672 of held basis. The [checkpoint bridge](bakery.json) follows earnings, liquidity and book value. Starting grants are excluded from entry counts and are never treated as earned profit.

## An actual resale risk in the liquidity control

The [repeated-sales check](traffic.csv) found a strong counterexample in B. Full neutral seed 2 opens with zero Jewelry. At the first violating checkpoint D540, public production had reached 36.6598 crates. Firms had already bought and sold 37, without a single unit of physical use. A [replay through D540](resale-B.json) verified the same observations and caught Merchant 005 selling three to 011 on D529 for 647.9985 gross against a town balance of 152.6718. Four crates were already on the shelf. The ship received 635.0385 net and the town closed the trade with its fee share of 6.48.

By D720 every one of the 51.7678 crates produced remained on a shelf. Yet firms had bought and sold 62. At least 10.2322 had to sell more than once. Total gross receipts of 14,921.9690 exceeded 11,468.6520 spent. Even assigning 1,752.8353 in fees for **all** goods and firms to Jewelry leaves 1,700.4817 of positive trading margin. This demonstrates repeated profitable trade in an unused category. The records cannot establish infinite repetition or allocate the exact gain to individually resold units.

Use the [measured host](METHODS.md) and this one command to reproduce the first violating checkpoint.

```powershell
dotnet $demo data/content.json --economy-35 --model B --seed 2 --days 540 --trace 527 --out "$p/resale-B"
```

## A round trip that cost the research merchant money

In the integrated run on C seed 2, all firms together traded 17 Tools by D720. Just 5.4098 were made and two went to construction. During D361 to D540 total physical Tool supply stayed at 4.4098. Five Tools sold in that interval.

The [D540 replay](resale-C.json) explains why some cargo kept moving. On D512 the research trader targeted a Farm in 008. Two Planks and a Tool were missing. The player paid 115.6085 for one Tool in 005 on D517 and delivered it to 008 on D520 for 92.7163 net. The next ordinary trading decision bought it back for 96.6085 and sent it to 005 for 111.3363 net. At the D525 snapshot the original positions were restored and cash had fallen from 2,805.1769 to 2,797.0125. The return leg earned 14.7278, but the complete circuit **lost 8.1644**. At the D528 review the Planks were ready and the Tool was missing again.

This shows how trading between reviews can undo material assembly even without a rival. It also shows why counting positive legs alone overstates the opportunity. The research policy kept the predeclared 3.5a decisions. Component holds or changes to trading between investment reviews remain design choices.

```powershell
dotnet $demo data/content.json --economy-35 --suite baseline --model C --policy integrated --research --seed 2 --days 540 --trace 517 --out "$p/resale-C"
```
