# Model C income results

**C0 stays the new-game default.** The first screen selected C3 at 0.16 coins per resident-day for the logistics forks. [Fresh confirmation](#one-confirmation-on-fresh-worlds) failed the ten-point Food threshold. C2 and C4 also pass the numerical checks. C3 has the stated preference because it funds the reference Food floor without covering the Everyday floor. No rate fixes scarcity. In the late window C3 gets both basics on just **17 of 5,820 populated town-days**, all on seed 42. A zero median paired change here conceals one improving world, five ties and four declines.

All 50 cases completed D720, representing 36,000 world-days. All openings paired, all 650 checkpoints passed accounting and physical reconciliation, and no basic coverage denominator was missing. The eleven C0 controls matched 3.5b including seed 7 outside the study. [Declared rules](PANEL.md) · [Methods and field definitions](METHODS.md) · [Build and timing](income-manifest.json) · [Compressed observations](income.json.gz) · [Exact screening result](income-screen.json)

## Ten paired worlds

Each entry gives median Food coverage, Everyday coverage and populated days meeting both floors in percent. Give each world equal weight. The last 60 days overlap the previous interval.

| Days | C0 | C1 | C2 | C3 | C4 |
| --- | --- | --- | --- | --- | --- |
| D1–60 | 99.82 / 3.80 / 5.04 | 99.86 / 3.80 / 5.04 | 99.74 / 3.72 / 4.75 | 99.80 / 3.65 / 4.39 | 99.76 / 3.65 / 4.02 |
| D61–180 | 54.53 / 3.65 / 2.74 | 56.64 / 5.85 / 4.24 | 52.55 / 4.67 / 2.95 | 54.13 / 4.52 / 2.35 | 53.40 / 5.26 / 2.71 |
| D181–360 | 25.53 / 1.17 / 0.56 | 29.54 / 0.91 / 0.20 | 30.03 / 0.44 / 0.15 | 32.65 / 2.32 / 0.62 | 31.49 / 2.56 / 0.78 |
| D361–540 | 19.93 / 0.51 / 0.23 | 26.44 / 0.00 / 0.00 | 29.57 / 0.74 / 0.00 | 30.86 / 0.00 / 0.00 | 32.21 / 0.10 / 0.05 |
| D541–720 | 18.28 / 1.81 / 0.58 | 21.59 / 0.47 / 0.09 | 29.22 / 0.00 / 0.00 | 28.12 / 0.00 / 0.00 | 32.51 / 0.00 / 0.00 |
| D661–720 | 17.36 / 0.64 / 0.17 | 23.53 / 0.00 / 0.00 | 29.21 / 0.00 / 0.00 | 29.25 / 0.00 / 0.00 | 33.31 / 0.00 / 0.00 |
| D1–720 | 34.13 / 3.02 / 1.48 | 35.31 / 2.18 / 1.31 | 38.60 / 1.92 / 1.57 | 39.25 / 2.42 / 1.63 | 40.82 / 1.67 / 1.24 |

Late paired changes against each seed's own C0, in percentage points. The ranges are minimum through maximum. [All pairs and dispersion](income-pairs.csv) · [Distributions](income-summary.csv) · [Per-seed counters](income-windows.csv)

| Arm | Food median (range) | Food up | Everyday median | Both median | Worlds selling | Screen |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| C1 | +6.17 (−6.22 to +25.91) | 8 | −0.003 | 0 | 9 | Below ten points |
| C2 | +12.22 (−6.22 to +25.91) | 9 | −0.041 | 0 | 9 | Pass |
| C3 | +12.99 (−6.22 to +32.47) | 8 | −0.003 | 0 | 9 | Pass, preferred |
| C4 | +17.50 (−8.19 to +27.76) | 7 | −0.041 | 0 | 9 | Pass |

A sharply mixed result appears on seed 3. C3 raises Food by 10.75 points while Everyday falls from 16.66% to zero. On seed 1 Food drops 5.62 points and Everyday rises 6.51 points, yet no late day covers both. On seed 6 C4 cuts Food from 21.02% to 12.83%. Median changes against a near-zero Everyday or both baseline warrant particular caution.

## Household budgets and empty shelves

Late world medians. Recurring income is wages plus local income as a percentage of the nominal basics. The price column is realized cost per basic satisfaction unit relative to reference, affected by product mix. Savings are closing household coins. Other columns count actual observations across the ten worlds. Availability uses a stock-limited basic quote. Affordability compares the real wallet to that quote.

| Arm | Recurring | Price | Savings | Quoted days | Wallet covers | Earnings alone cover | Worlds with a quote |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| C0 | 4.13% | 97.58% | 1,565 | 467 | 22 | 0 | 7 |
| C1 | 44.66% | 102.62% | 18,847 | 69 | 69 | 0 | 2 |
| C2 | 65.70% | 105.92% | 29,918 | 68 | 68 | 27 | 2 |
| C3 | 85.16% | 104.32% | 40,089 | 17 | 17 | 0 | 1 |
| C4 | 105.85% | 101.86% | 50,127 | 15 | 15 | 12 | 2 |

A 100% conditional affordability rate for C3 describes only 17 days in one world. The other nine worlds have an undefined conditional rate. In late C3 the ten regions together received 38,064 local coins, 2,515.8109 wages and 143.7140 other net transfers, spent 12,405.7677 retail and accumulated 28,317.7572 savings. Closed accounts reconcile to the last subunit. C0 instead used 656.1913 existing savings. With a fixed late reference cost of 47,580 across the worlds, stock-limited basic gaps rose from 28,583.50 to 36,165.31 reference units and cash-limited gaps fell from 12,482.20 to 61.71. The remaining C3 cash gap was on seed 2.

On 5,014 C3 late town-days, savings rose during a stock shortage in basics. There were 3,887 days without a purchase and 41 purchase recoveries after at least a week of no spending. Sixty of 97 towns still had such a streak at D720. C0 had 916 days of rising savings with stock shortage, 3,766 zero-spend days, 30 recoveries and 42 ongoing week-long gaps. The longest observed zero-spend streak through D720 was 668 days in C3. Extra cash alone can exhaust a thin supply sooner.

## Employment, wealth and production

Late median industrial employment across C0 through C4 was 4.94%, 5.65%, 6.67%, 6.14% and 7.14%. Median paid industrial wages per worker-day were 0.3295, 0.3378, 0.3392, 0.3480 and 0.3332 coins, excluding C1 through C4's world without any late paid work. C3 over D1–720 paid 86,481.33 worker-days with 85,282.33 productive and 139.72 funded vacancies. C0 paid 81,719.47 with 80,520.47 productive and 185.21 vacancies. Four 0.50-coin jobs still add two coins at 40 residents. That raises C3's 6.40 to 8.40 against 8.00 of reference basics while C4 starts at 8.00 already. The employer pays the same private wage in all arms. The benefit in purchases depends on stock.

The industrial-employment criterion flagged 1,181 C3 town-days meeting the two supply thresholds and was the only failed criterion at 117 scheduled reviews over D1–720. The corresponding C0 counts were 1,216 and 114. No such review changed population in any arm. This separates the measured flag from actual migration.

C3 wealth fell in bins 0 through 5 on 66,317 / 705 / 1,386 / 1,348 / 84 / 0 town-days. Including income changed the bin on 807 days compared to the same observations with wages alone. The wealth gates for Comfort and Luxury opened on 3,522 and 2,790 days versus 2,716 and 2,688 in that diagnostic. Only 1,194 days covered both basics in C3. Full-run Comfort purchases rose from 115.43 coins in C0 to 588.83 in C3. Luxury spending was zero in both. Only one C4 world bought any Luxury, totaling 4.91 coins. In late C3 only 21 days reached the Comfort wealth threshold, with 2.69 coins actually spent and no Luxury eligibility.

The [category ledger](income-categories.csv) records output, use, loading, deliveries and stock. Over D1–720 median Everyday production relative to nominal minimum need was 3.75% / 2.53% / 3.25% / 3.71% / 3.04% across C0 through C4. In late C3, Food output was 11,259.51 reference units and households bought 11,287.67. Everyday output was only 87.32, households bought 164.71 including earlier stock, ships sold zero and every market, ship and pool finished without Everyday goods. Late C3 had 33,444 zero-work site-days including 17,186 input and 14,993 no-demand observations. The [first observed bottlenecks](income-bottlenecks.csv) give recipes and ports.

## Trade and development

Actual D661–720 NPC outcomes. A completed circuit is accounted on return. FIFO margin is recognized on sale. [Firm details](income-late.csv) separate both measures from whole-company surplus. [Blocked quantities](income-orders.csv) count attempts, including retries.

| Arm | Firms selling / 50 | Ship sales | Profitable returns / all | Gross coins | Fees | FIFO margin | Unsold crates | Docked ship-days |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| C0 | 46 | 251 | 128 / 149 | 13,105 | 262 | 4,772 | 59 | 840 |
| C1 | 44 | 269 | 186 / 209 | 12,448 | 249 | 5,449 | 58 | 1,155 |
| C2 | 42 | 261 | 211 / 231 | 11,785 | 236 | 4,811 | 62 | 1,090 |
| C3 | 38 | 236 | 195 / 219 | 12,053 | 241 | 4,512 | 43 | 1,563 |
| C4 | 40 | 252 | 172 / 207 | 11,739 | 235 | 5,346 | 39 | 1,610 |

C3 had 12 firms without late ship sales and 37 crates of blocked attempted sales. It sailed loaded for 1,207 ship-days and empty for 1,370. Median payload occupied 11.13% of all serviceable slot-days and 17.18% of sailing capacity. Fragmented routes and competing commitments limit immediate reuse of slack. Whole-company C3 late operating surplus totaled 4,256.68 coins. The greatest individual NPC closing cash was 3,779.73 on C3 seed 3, compared with 4,115.94 on C0 and 5,265.42 on C4. Median regional NPC cash and Company Value finished at 8,416 / 10,092 coins in C3 and 9,328 / 12,194 in C0.

Whole Tools remained on local shelves on 1,654 late C3 town-days versus 1,584 in C0. There were 12 / 13 / 10 / 11 / 12 new NPC sites over D1–720, with no paid extra hulls. All 11 C3 sites produced and their owners made later compatible ship sales elsewhere. Two recorded a local pool sale and ten owners regained pre-build cash. These observations cannot attribute all sale proceeds to the new site. For example, on seed 1 merchant_company_003 paid 371.0969 coins for a Lumber Camp at town_004 on D688. It produced that day and the owner made a compatible external sale on D694. Its 2,048.5301 pre-build cash level had yet to return by D720. See [site histories](income-investments.json).

[No-use checks](income-traffic.csv) found six C3 ship sale events in the late window without a recorded local use since a prior sale there. None involved a good with zero late use regionally. Whole-run C3 did show six world-good combinations with a repeat and zero end use, compared with five under C0. On −734282136 C3 firms paid 152 coins to buy four Cloth, sold four for 182 gross and left the full 7.2 production in markets. C0 already had five such Cloth sales by quantity, 221.20 gross versus 184.76 purchases. In that same seed both C0 and C3 moved five Tools for 556.5641 gross on 439.3030 purchases without a Tools use. These are finite payments for stockpiling. No zero-use good had sales exceeding opening stock plus production. The observations reveal weak end-use discipline but do not demonstrate a new repeatable cash exploit.

## A passive region stops

In seed −42 all nonzero arms lost household Food purchases and NPC ship sales before the late window. C0 still covered 6.22% of Food and saw seven ship sales in D661–720. It made 9.5774 Olives, 0.2830 Fish and 0.0004 Milk. The same seed had zero Everyday coverage in C0. This is the clearest adverse Food reversal. In C3 the last ship sale was D185 and the last positive Food spend D200. During D661–720 every scheduled site-day had zero work. Input limits accounted for 1,920 site-days, no current demand for 1,320 and the two private sites recorded payroll limits for 120. Idle industrial employment and missing retail coexist with cash throughout the region.

A [bounded C3 replay](stall.json) reproduced every common checkpoint through D180 and traced D195–208. At D208 none of the eight towns had any Food, yet combined household savings were 13,878.3688 coins. Bakeries in town_001 and town_002 lacked Flour. The other six towns held 22.7573 Flour between them. The Grain farm in town_006, Grape grower there, and fisheries and dairies in town_007 all reported no current demand. Town_006 alone had 1,252.4295 household coins and a 4.16 Food gap on stock. This combination warrants playtesting. The fixed ten-day public rule allocates forecast uses to deeper recipes and possible shipments before daily input checks. A scheduled producer can have no remaining claim even while local shelves are empty. This trace identifies the observed limits, without resolving which hypothetical allocation displaced which job. It establishes a passive stall. The trace did not attempt a player rescue or demonstrate that player actions were impossible.

```powershell
dotnet $demo data/content.json --economy-35 --suite baseline --seed -42 --income C3 --trace 195 --days 208 --workers 1 --out "$p/stall"
```

## One confirmation on fresh worlds

**C3 misses the required Food gain. Keep C0.** All twenty worlds on seeds 101–110 reached D720, another 14,400 world-days with 260 clean checkpoints. C3 improves Food in nine pairs but the median paired gain is only **5.825 points**, below ten. Changes range from −14.536 to +32.176 points. Three gains are smaller than 1.3 points. Median paired changes for Everyday and both are zero. No world improves on both floors together. Eight tie and two decline. Nine worlds still have late NPC ship sales. The rule bars replacing C3 with C2 or C4 after confirmation.

| Days | C0 Food / Everyday / both % | C3 Food / Everyday / both % |
| --- | ---: | ---: |
| D1–60 | 99.99 / 2.62 / 3.12 | 99.99 / 2.70 / 2.71 |
| D61–180 | 51.22 / 3.30 / 3.05 | 52.40 / 2.09 / 1.49 |
| D181–360 | 24.98 / 1.80 / 0.15 | 32.56 / 4.62 / 0.12 |
| D361–540 | 22.34 / 2.04 / 0.36 | 28.32 / 0.00 / 0.00 |
| D541–720 | 19.24 / 0.08 / 0.03 | 28.28 / 0.00 / 0.00 |
| D661–720 | 22.69 / 0.03 / 0.00 | 27.79 / 0.00 / 0.00 |
| D1–720 | 35.04 / 2.60 / 1.46 | 40.69 / 4.09 / 0.82 |

The strongest reversal is seed 101. C3 covers just 0.0027% of late Food against 14.539% on C0. Its last NPC ship sale occurs on D476. Seed 107 is the largest gain, from 23.74% to 55.92%. None of the 5,820 late C3 town-days had stock for a complete basic quote. Conditional affordability is therefore undefined in all ten worlds. C0 had 421 quotable baskets across five worlds, four affordable. Neither arm had undefined basic coverage measurements. Late C3 accumulated 27,501.25 coins of household savings and recorded 5,298 town-days of rising savings with missing stock. Employment medians were 5.92% and 5.90%. Across the full confirmation, the jobs criterion alone failed on 101 C0 and 82 C3 reviews with no resulting population changes.

C3 had 36 of 51 firms selling late, down from 49 in C0. Profitable returns numbered 158 of 167, against 159 of 184. Gross receipts fell from 13,465.46 to 11,005.70 coins and ship FIFO margin from 4,938.29 to 4,575.48. Docked ship-days rose from 561 to 1,596. Both arms built 13 NPC sites and zero hulls. The only repeated C3 world-good with zero use over the entire run was Hides in 103, also present in C0. No zero-use good exceeded physical availability. This evidence supports a trial through the isolated development command. It does not support promoting the rate or declaring the economy healthy.

[Confirmation screen](confirm-screen.json) · [Manifest](confirm-manifest.json) · [Case identities](confirm-identity.csv) · [Compact archive](confirm.json.gz) · [Per-seed counters](confirm-windows.csv) · [Paired changes](confirm-pairs.csv) · [Dispersion](confirm-summary.csv) · [Goods categories](confirm-categories.csv) · [Firm results](confirm-late.csv) · [Orders](confirm-orders.csv) · [No-use review](confirm-traffic.csv) · [New sites](confirm-investments.json) · [Bottlenecks](confirm-bottlenecks.csv)

## Final-path verification

The selected C3 development run on seed 42 reproduced its study save, SHA-256 `7A113F5E0CBBD7FFC18B1EE8ADEEEB1E27EA47827F69F67CDC0D9BCE828C6522`. Both C0 launches, with and without a rate override, reproduced `E01D42DEE440DB5FB9EC900934DE5D862ACC3B88F853C355C1F36CC8F29C7CA9`. All 13 economic observations matched in each comparison. The first verification host ran all 12 passive campaigns on seed 42. Each used the four first offers, `second_command`, `artisan_guild`, `royal_exporter` and `royal_institution`. All 12 failed passively at D720 as expected, after D28 and D719 reloads. Every terminal state froze and reloaded exactly. The final host changed resume validation only. It repeated both C0 D720 launches, the two Core/Full smoke and reload checks, valid resume, damaged evidence and a multirow case. See [first execution](verification.json), [final checks](checked.json) and [commands](METHODS.md).

On the final host a valid resume kept the row unchanged. Seventeen invalid commands returned exit 1 without altering any evidence, including malformed JSON, identity differences and a stale second case alongside an incomplete first case. Regeneration reproduced all 22 summary files byte for byte from the compact archives.
