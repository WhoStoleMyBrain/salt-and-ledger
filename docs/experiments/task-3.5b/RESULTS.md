# Model C comparison results

## What the two controls establish

The [primary protocol](PANEL.md) holds geography, populations, stocks, starting assets and random state fixed within each profile. The [opening hashes](identities.csv) include these fields. Core has its own layout. A reproduces the saved bytes on all 20 [repaired 3.5a cases](control.json). B changes one ordinary trade veto. C changes settlement, purchase limits and public work together. Differences between B and C cannot identify any one of these changes separately.

### Ten matched Full worlds with the player idle

Each coverage or employment rate below is the median of ten seed rates over D1 to D720. Sales, circuits, sites and net money are sums. NPC sales require a settled ship receipt. The late column group covers D661 to D720.

| Measure | A | B | C |
|---|---:|---:|---:|
| Food floor covered | 53.77% | 71.78% | 34.13% |
| Everyday floor covered | 0.125% | 10.29% | 3.02% |
| Workforce employed | 32.24% | 60.28% | 5.80% |
| Productive share of assigned work | 40.27% | 45.36% | 98.79% |
| Idle share of wages | 55.66% | 52.13% | 1.42% |
| Price samples at twice target stock or higher | 5.90% | 10.10% | 0.103% |
| New NPC sites | 0 | 2 | 12 |
| Net change in finite coins | 0 | +428,154.49 | −77,975.42 |
| Late ship sellers | 0/50 | 50/50 | 46/50 |
| Late ship receipts | 0 | 378 | 251 |
| Late ship FIFO margin after fees | 0 | +20,046.13 | +4,772.17 |
| Profitable circuits among late returns | 0/3 | 375/375 | 128/149 |

B raised all three of Food, Everyday and employment on all ten neutral seeds. It also enabled [profitable repeated sales without an end use](FOCUS.md) and increased excess inventories. Holding ordinary sales to a local wallet can strand useful cargo. Eliminating that check alone can pay for circulating unnecessary goods.

Compared with A, C reduced Food on all ten seeds by 9.28 to 34.44 percentage points. The median paired drop was 19.24 points. Employment fell on all ten. Everyday rose in nine and fell in one. Against B, C also had lower Food and employment in every pair. It had better Everyday coverage in just one. C's much higher productive share concerns a small fraction of the available workforce. The loss of paid work limits what households can buy. Net tracked money fell in nine C worlds and grew in one.

See [seed-by-seed changes](pairs.csv), [distributions](distributions.json) and [all observation windows](windows.csv). A difference between group medians generally differs from the median paired change.

### Matched Merchant and research strategies

The active Merchant starts with 1,800 in liquid coins. Across ten matched starts, the median D720 cash balance was 3,032.40 under A, 15,890.63 under B and 2,978.96 under C. C beat A on six individual seeds despite its lower group median. Its median paired improvement was 150.65. B exceeded C in every pair. In D661 to D720 the player made 0 ship sales in A, 126 in B and 36 in C. Five C players still sold, while four closed at least one positive circuit. A positive aggregate does not guarantee late play on every start.

The following C rows each contain the matched ten seeds. Quantities in the first three columns are medians. Activity is summed. The active policies all use the Full Merchant charter. Core is a separate passive comparison.

| Policy | Food | Everyday | Employment | Player ship sales | Late player ship sales | New player sites | New rival sites | Late rival sellers |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Merchant | 36.76% | 4.64% | 7.34% | 917 | 36 | 0 | 20 | 50/50 |
| Specialist | 37.94% | 5.19% | 7.72% | 1,102 | 86 | 0 | 21 | 48/50 |
| Integrated | 36.84% | 4.56% | 7.12% | 931 | 56 | 2 | 13 | 49/50 |
| Value | 37.71% | 5.08% | 7.44% | 893 | 47 | 0 | 17 | 48/50 |
| Core passive | 33.45% | 1.80% | 4.98% | 0 | 0 | 0 | 10 | 41/50 |

C improved Everyday on every Merchant pair against A, while Food and employment fell on all ten. Within C, the specialist ended with more cash than Merchant in six starts and less in four. Integrated split five and five. Value had four wins, four losses and two ties. Using these observed differences to choose a default would confound the strategy with the economy.

### Where the business plans stop

The 30 [research starts](entry.csv) recorded 1,350 investment reviews. Of these, 1,268 lacked materials and 1,058 specifically lacked Tools, sometimes alongside another input. Of the 82 with a complete kit, 80 failed the policy's current output revenue versus payroll check. Zero failed its separate cash check. Specialist, integrated and value each completed all dispatched procurement legs, respectively 49, 46 and 27. Paying to put materials in an open market did not reserve them for the next review. [Seed 2 illustrates a merchant taking back its own Tool](FOCUS.md).

There were **two paid entries in 30 attempts**, up from zero in 3.5a. Both integrated players built Farms. Both paid staff, produced Grain and sold from the pool the next day. Only one recovered the previous liquid balance.

* Seed 99 paid 470.9421 at 007 on D160. The [transaction monitor](investments.json) first observed pre-build cash again on D208. The policy's own check recorded it on D218. D720 cash was 3,973.2211.
* Seed 4 paid 565.6085 at 006 on D384. Cash fell from 2,521.5011 just before purchase to 2,076.9367 by D720. Company Value rose from 3,047.9280 at the D365 checkpoint to 3,694.7879 by D720. Inventory and a working site can raise book value while leaving less to spend.

Recovery is a company-wide liquidity measure. Other trade can fund it. The [entry records](entry.csv) distinguish the policy's decision-time observations, including the first trading profit which may predate construction, from observations after individual commands. The [investment detail](investments.json) excludes starting grants. Its matching sale records a local sale of the site's product from the owner's pool. Shared custody prevents identifying a unique production lot by this measure.

## One hundred C worlds with the player idle

The matched C neutral worlds above are included once. These observations cover 984 towns and 510 rivals. Daily rates are medians across the 100 seeds. Seller, receipt and return counts pool actual observations. Median prices are per-world payments divided by settled quantities, in coins per crate. The last row overlaps the preceding row.

| Days | Food | Everyday | Employment | NPC ship sellers | Positive returns / returns | Effective sale / purchase |
|---|---:|---:|---:|---:|---:|---:|
| 1–60 | 99.99% | 4.53% | 9.33% | 501 | 1,710 / 2,095 | 29.22 / 21.43 |
| 61–180 | 51.92% | 5.74% | 3.84% | 492 | 3,748 / 4,377 | 31.37 / 22.92 |
| 181–360 | 26.33% | 1.81% | 5.47% | 471 | 5,123 / 5,819 | 26.97 / 21.09 |
| 361–540 | 22.89% | 0.18% | 5.93% | 450 | 4,896 / 5,652 | 26.51 / 19.42 |
| 541–720 | 21.17% | 0.15% | 5.55% | 448 | 4,728 / 5,527 | 26.66 / 18.82 |
| 661–720 | 19.64% | 0.00023% | 5.56% | 432 | 1,504 / 1,777 | 26.67 / 18.66 |

### Households lose purchasing power

Across D1–720 the median world covered **35.74% Food and 3.17% Everyday** with 5.72% employment. While 98.87% of assigned work was productive by the median measure, 510,562 of 708,480 town-days had zero hires. In 983 of 984 ports this happened at least seven days running. Public sites paid no wages on zero-work days. Private wages reached 23,179.8255, of which 4,230.9422 were paid on idle days. Opening and closing residents totalled 39,053.

Household savings fell from 1,216,186 to 159,953.1964. At D720, 258 [towns](accounts.csv) had zero savings and 559 held less than one coin. Food purchases stopped for seven consecutive days at least once in 839 ports. In 738 of those a subsequent positive purchase occurred. At the close 429 had a current streak of seven days or more, including 271 with at least 180. After a sustained failure of the Food or Everyday welfare threshold, 284 towns returned to meeting both thresholds at least once.

Stock and affordability both matter. Across the two basic baskets the model recorded 3,251,411.3032 reference points of stock gaps and 816,422.8507 of cash gaps. Meeting both representable floors unlocked discretionary purchases on 11,601 town-days, or 1.64%. Just 114 of the final 59,040 town-days qualified. Four worlds recorded any Luxury purchase, amounting to 0.2051 crates and 28.8983 coins. All occurred by D60.

### Everyday reaches more worlds but rarely covers the floor

Eleven worlds had no Everyday purchase at all, versus 54 in [3.5a](../../TASK-3.5a-VERIFICATION.md). Fifty recorded some in the final 60 days. All figures below are reference satisfaction. Delivery moves existing goods and does not add to output.

| Everyday over 28,118,160 resident-days | Reference points |
|---|---:|
| Basic requirement before carry | 1,124,726.4 |
| Nominal desire from the current daily targets | 1,500,542.3887 |
| Produced | 51,365.9652 |
| Sold from ships | 17,781 |
| Paid household consumption | 43,887.8271 |
| Pottery used by industry | 373.0140 |
| Closing public stock | 7,105.1241 |
| Closing private stock and cargo | 0 |

Output reached 4.567% of minimum need, up from 1.426% in the [original calculation](denominator.json). [Shoes and Pottery](chains.csv) supplied 29,483.4645 and 18,880.0452 of that output. Olive Oil and Soap supplied the rest. Clothing output was zero. The [supplied Tailor and seed 7 Clay trials](FOCUS.md) isolate how mode, complementary inputs and transport can each prevent a sale.

### Late trade persists in most worlds

There were **432 active ship sellers out of 510**, up from zero in 3.5a. All 432 had positive realised margins on late ship sales. Six worlds had no such sale. Their last sale dates were D345 on seed 13, D275 on 40, D203 on 56, D392 on 57, D222 on 60 and D210 on 63. Merchant 001 on seed −734282136 was still selling on D720.

[Late operations by owner](late.csv) separate three financial measures.

* The 2,363 ship receipts in D661 to D720 covered 4,153 crates, with 2,193 repeats of a prior seller, product and destination. Gross receipts of 111,294.4903 less 2,225.8881 fees and 69,527.8118 FIFO cost left **39,540.7904**.
* Physically completed circuits contributed 32,772.4943. There were 330 firms with at least one positive return. This count can include sales before D661 and omits later returns on unfinished circuits.
* All-in operating surplus for these 510 firms, including pool sales and wages, was 38,500.1102. Cash increased for 407 firms and decreased for 27. Final unsold cargo totalled 569 crates on the books of 266 firms.

The median world saw ships visit ten ports, sell in nine and trade fifteen products over D1–720. There were 113,925 idle docked hull-days, 25,939 with cargo. Companies sold 54,902 crates from ships and 927.0169 through stores. Unfilled [ship attempts](orders.csv) totalled 8,366 crates, including repeated attempts at the same retained cargo. A demand block accounted for 6,771, a remaining-demand limit for 1,533, a price limit for 53 and other price or FIFO limits for nine. The late period had 759 unfilled crates, all demand-related.

### Entry and concentration

Across the [510 rivals](actors.csv), 83 owners opened 98 sites in 44 worlds. Every new site achieved paid production. A matching pool sale occurred for 43, firm-level cash recovery for 80, and both for 37. The new sites were 49 Farms, 39 Lumber Camps, four Hemp Farms, three Clay Pits and three Dairy Farms. No new processors or ships appeared in these 100 starts. Across the other C arms the NPC in seed 3 ordered one ship each in the Merchant and Value worlds. There were 240 operating or held private sites at the close of the neutral panel including grants. Rivals logged 20,468 production site-days. Tools output totalled 492.6839 crates in 87 worlds, with 158.8178 used in 66.

NPC cash rose from 434,574 to 847,176.6935. NPC Company Value rose from 676,729.5 to 1,155,416.5715. Cash more than doubled for 209 firms and fell for ten. No rival ran out of cash. There is no separate bankruptcy event. Only Merchant 005 on seed 19 had negative lifetime operating surplus, losing 22.0735 despite three positive circuits. Merchant 001 on seed 30 rose from 570 to 4,449.2943 cash. The highest closing balance, 4,851.5864, belonged to Merchant 003 on 92. Median top share of rival Company Value was 25.60%, peaking at 42.50% on seed 42. Median HHI was 2,044 on the 0 to 10,000 scale.

### Spending, prices and oversupply

| Flow over the 100 worlds | Coins |
|---|---:|
| Opening finite money | 2,986,813 |
| Gross ordinary settlements | +1,539,921.4841 |
| Public industrial wages | +241,398.4620 |
| Mint | 0 |
| Firm purchases from markets | −1,054,170.6583 |
| Household retail | −1,603,675.7382 |
| Net change | −876,526.4504 |
| Closing finite money | 2,110,286.5496 |

The median change was −8,595.9018. Money fell in 99 worlds. Seed 3 gained 1,265.1171. Relief moved 267,465.4266 internally. Fees of 30,798.3068 split existing gross settlements. Neither adds to issuance. The positive company outcomes coexist with declining household funds and declining total money. See [town accounts](accounts.csv) for the corresponding sources and sinks.

Every world used the final indivisible crate rule. In 5,933 fills the excess amounted to 3,186.078 crates, 5.80% of all ship sale volume. Its gross cost across marginal price edges was 102,108.0554, 6.63% of all ordinary payouts. The largest single town total was 1,108.7265 at 009 on seed 39. In the final 60 days there were 451 overshoots in 82 worlds. Across the entire 150-case C panel, counting Core and active policies separately, there were 10,457 overshoots, 5,699.5485 excess crates and 182,867.0157 gross cost. This cost values the delivered excess and does not establish a seller's profit.

The broad sample had 31,673 stocks at or above twice target in 27,630,720 daily port-good observations. All 214,560 bids at the configured ceiling lacked current demand for even a single ship crate. Across all C cases the count was 326,880 of 40,760,640 observations. No simultaneous marginal bid above ask was observed. The effective prices in the table mix products and locations. Their difference does not indicate a same-port arbitrage.

The [regional quantity check](traffic.csv) found a minimum positive resale volume on eight C world-product pairs, all Tools. Every pair had some physical use. In B, 14 such pairs had zero use, including [Jewelry on seed 2](FOCUS.md). A high price and a paid delivery can still precede no use in C. For example, on −734282136 neutral, five Tools sold for 556.5641 gross and none were consumed by D720. Regional output was 5.9598, so these sales could all be distinct. The screen cannot rule out individual profitable loops. The focused C research trader's Tool round trip lost money, as did each of 19 forced Fish loads. No infinite profit claim follows from a finite run.

## Interpretation for design review

Profitable trade continued while most households struggled. An informed seller has current demand, expected net proceeds and the reason for a limit. The universal absence of executable demand at ceiling bids makes the marginal price a poor standalone guide. Household spending responds to income and stock, but starting savings drain quickly and too little work remains. Entry is possible, mostly in raw supply. A site, an actual sale and restored working cash are three distinct milestones.

The evidence supports reviewing access to productive employment and downstream outlets first, the ability to keep complementary construction materials together second, and the high-bid display and cost of indivisible sales third. These are decisions for review. No economic constants were adjusted. Simulations establish neither human understanding nor enjoyment.

For the comparison commands, metric definitions, limits, and archived records see [methods](METHODS.md), [cohort totals](cohorts.json), [panel manifest](panel.json), [focused runs](studies.json) and [regenerated table hashes](regenerated.json).
