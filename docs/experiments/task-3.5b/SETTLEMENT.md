# Market settlement and finite accounts

New Full and Core games select Model C in Sandbox and Grand Commission. The settlement policy is version 1. The ten-day replenishment setting belongs to the immutable run identity. Prices and the replenishment target are separate calculations. Actual trade, private orders, purchases and capital still require the appropriate goods and ownership.

## Cash flow map

Amounts use 10,000 monetary subunits per coin. Opening accounts in A, B and C take the same generation draws. C labels the old market opening once as civic money. A schema 12 save continues in A. No conversion entry or migration income is booked.

| Event | A and B | C |
|---|---|---|
| Ship or warehouse sells | Debit gross from market. Only B supplies any uncovered part directly at settlement | Issue accepted gross once |
| Handling | Withhold from gross. Half to market by cumulative prefix, rest to households | Same rounding and split, local share to civic funds |
| Fee privilege | Existing eligible local discount | Same finite duration and discount |
| Ship, warehouse or top-up buys | Buyer pays ask to market | Buyer pays ask out of circulation |
| Household retail | Debit household savings, credit market | Debit actual household payment out of circulation |
| Private industrial staff | Company pays local households once, including idle staff | Same |
| Public industrial staff | Market funds positions before hiring and pays actual assignments | Plan feasible work, issue assigned wages directly to households |
| Civic review | Four-day review reserves ready payroll, may levy surplus or fund relief | Payroll reserve and levy zero. Existing available Food relief remains capped by local civic cash, 12 coins and 10% of available funds |
| Industry construction | Firm pays construction cash and bought materials to town | Construction cash to civic account, local material asks leave circulation |
| Shipyard | Firm pays full bill. Workers receive 40 from the cash component, town gets the balance | Workers receive the same 40, remaining cash component to civic account, bought materials leave circulation |
| Project, storage and public commission projects | Company project cash goes to town, delivered materials consumed | Project cash to civic account. Same material surrender |
| Public Mint commission | 400 from company to Crown | Same |
| Silver exchange | One physical Silver to reserve, 95 issued to supplier and 25 to Crown | Same. Four days to build, four-day cooldown, 16 exchanges and 1,920 total |
| Public works | Treasury pays funded Planks, consuming the delivery | Same finite treasury and entitlement |
| Royal and domestic contracts | Finite authority to escrow at acceptance. Pay seller from escrow, refund unspent entitlement at expiry | Same. Domestic goods enter local stock, Royal exports leave. Neither pays an additional ordinary bill |
| Rewards | Cash from included funding, recorded separately from sales | Same |
| Municipal materials and public production | Physical use and transformations, no valuation receipts | Same |
| Opening assets, company transfers, migration | Grant with zero paid basis, transfers carry original FIFO, movers carry proportional savings | Same |

For a fresh, undiscounted 100-coin sale, the seller receives 98, the local account 1 and households 1. With 30 available in B, only 70 enters from outside. The fee retained locally is one share of the 100 already allocated. There is no separate prefunded order, payroll or escrow in the ordinary market wallet. A market balance does not include accepted contract escrow.

## Reconciliation

The all-account total counts companies, civic or market balances, households, Crown, finite authority and reserved escrow exactly once. Ship cash mirrors company cash. Regional cash excludes the authority and its escrow.

```text
all accounts = opening + Mint issuance + net settlement
regional     = opening regional + Mint issuance + net settlement + external net inflow
A net settlement = 0
B net settlement = sum of actual uncovered gross bills
C net settlement = gross ordinary sales + assigned public industrial wages
                 - company market purchases including purchased kit lines
                 - actual household retail
```

The atomic owner checks all-account and regional balances on commit. C also reconstructs each civic fund from opening, handling, contributions, construction receipts net of hull labour and relief. It checks issuance against local sales and public site wages, retail against household accounts and purchase sinks against inventory expenditure and construction receipts. A failed operation cannot publish a partially updated ledger. The save reader checks the version, configuration, integrity, accounts and restored flows before returning a world.

Company cash, gross sales, fees, FIFO cost released, wages, investment, inventory marked at reference and Company Value remain distinct. A fee changes net proceeds and operating surplus. A paid pending investment is counted once. Neither an offer nor a marked holding finances a purchase.

## Sale commands

`QuoteSale` takes the transferable amount, applies the command's marginal limit and minimum, and returns accepted quantity, fee split, first and last price through the price breakdown, gross, net and reason. A model override on this pure query permits the isolated D96 comparison. It cannot change a run. Ship and store commands independently validate ownership, inventory and the snapshot. An exact manual request above capacity fails unchanged. The caller can submit the quoted smaller quantity. Itineraries select the largest eligible whole prefix and apply Skip or Wait below the minimum. Warehouse rules trade fractional subunits above reserve.

The ceiling for ordinary market storage is the representable inventory of each good. A production ceiling limits the facility's output. New demand does not expand either. A positive residual can admit the final whole ship crate. The ledger prices just its excess tail using the difference between the full gross and the exact supported prefix. Subsequent sellers see the new stock immediately. Unchanged local reversals traverse the same stock edges, with bid at most ask and handling deducted. Local reversibility alone cannot establish that a cross-town voyage is viable or fair. See the [Model C measurements](../../TASK-3.5b-VERIFICATION.md).
