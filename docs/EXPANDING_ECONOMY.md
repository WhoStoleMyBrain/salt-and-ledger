# The Expanding Economy

The supported Expanding Economy uses generator 4, daily production revision 1, content 4, valuation 2 and Model C and save schema 13. Full supplies 39 goods and 41 recipes. Core supplies 32 goods and 32 recipes. Both use the same world and economy.

The rules and authored numbers below describe the implementation contract. Construction prices, wage rates, monetary ratios and objective thresholds are **provisional design hypotheses**. Numerical tests, economic comparisons and actual Unity interactions are separate evidence; the [acceptance record](REPOSITORY-CLEANUP.md) separates these evidence types. Nothing in the generator guarantees a winning strategy, a healthy idle economy or perpetual growth.

## Exact quantities and money

V3 stores **10,000 physical subunits per whole good** and **10,000 monetary subunits per displayed coin**. Inventory fields are nonnegative checked `int` subunits, up to 2,147,483,647, equivalent to 214,748.3647 goods. Cash fields are nonnegative checked `long` monetary subunits. Wider `BigInteger` intermediates protect products and aggregates; converting back outside the public bounds throws and rolls back the whole operation. Legacy inventories retain scale 1 and their original API meanings.

Markets, daily inputs, output and local holdings may use subunits. Ship cargo is whole. See [daily mechanics](MECHANICS.md).

Households buy daily Food and Everyday floors from real stock, paying out of savings, daily local income, wages and net transfers. Their paid retail spend leaves circulation in Model C. The [daily basket](MECHANICS.md) keeps missing stock, affordability gaps and discretionary purchases distinct. Municipal use consumes stock separately.

### Pricing retains the shared inventory-edge formula

The existing exact bounded price algorithm operates at physical-subunit resolution. Scale inventory targets by 10,000; keep numeric reference, minimum, maximum, sensitivity and spread as monetary-subunits per physical-subunit, numerically equal to coins per whole good. For example, a marginal value of 20 means 20 monetary subunits for the next physical subunit, or an equivalent rate of 20 coins/good. It is not a whole-order total.

For upper inventory edge `n`, the [existing formula](MECHANICS.md#values-belong-to-inventory-transitions) floors the exact rational curve, applies the side spread and bounds the positive result. Purchases sum ask edges from stock down; sales sum bid edges upward. Prefix-floor sums remain logarithmic/bounded; there is no loop per requested subunit or distinct price. Every subunit costs at least one monetary subunit. Uninterrupted order splitting telescopes across the same edges, including fractional boundaries, and same-edge bid never exceeds ask. These guarantees concern an unchanged local model; voyages and production can create real cross-port opportunities.

`UnitPrice` continues to identify the first marginal subunit rate. The exact bulk total can differ from quantity times that initial rate. Formatting and execution averages are presentation-only. Coverage is still the provisional alternative to StockOnly: funded household targets are rederived only at initialization and daily boundaries, then remain immutable across instant commands.

Food histories retain at most six exact observations. Welfare combines exact fulfillment and purchasing-power ratios before rounding its final integer indicator; it does not repeatedly round each fractional meal to an integer good. Prosperity remains bounded, slowly smoothed, with the existing sustained luxury and demographic conditions. Population growth changes needs, not bank balances. Recovery evaluates the larger current/initial-population need so shrinking population cannot manufacture progress.

## Geography, roles and actual productive capacity

Generator4 distributes the existing economic content over 8–12 towns by default. Integer placement, sparse connected sea lanes and constrained public/private availability are configured in `data/world-generation.default.json`. See [configuration and algorithms](WORLD_GENERATION.md).

Canonical economic specifications live in the daily catalogue. The [recipe reference calculations](experiments/task-3.5/reference.csv) give worker requirements, base payroll and return at flat reference prices.
Eligibility follows actual generated capabilities. With default specialization, public industries, permitted private industries and starter grants cannot contain a direct producer/consumer pair in the same town. This is derived from canonical recipes, including all direct dependencies on Grain, Flour, Logs and Planks. Inputs may still be imported, stored and traded. Structural supply checks require potential reachable production; they do not guarantee profitable or timely operation.

Multiple same-kind sites may coexist. Each has individual controls, work history and eligible daily output. Company inventory and FIFO lots remain pooled by town.

A Mill requests five workers and converts up to one Grain to one Flour per base day. Tools can increase throughput by a fifth only with spare Grain and capacity.

Merchant starts with 1,800 coins, Industrial 1,200 and Independent 1,500. Ordinary starter grants remain operational and carry zero paid basis.

## Money boundaries and finite outside commerce

New games pay for accepted deliveries immediately. A ten-day replenishment horizon, shared household needs, real industrial customers and finite bills bound what a town will buy. Ask how much it will take before sailing. Another ship can fill that need before you arrive. Public work needs useful output and the necessary inputs. Working for the town pays residents directly. Private payroll, household purchases, company capital, Crown procurement and contract funds remain finite.

The [3.5b accounts](experiments/task-3.5b/SETTLEMENT.md) now include one further external credit for [local household income](MECHANICS.md#household-income-and-orders). The former market cash draw becomes the town civic fund. Its balance supports limited food relief independently of ordinary trade and industrial hiring.

The external authority begins with **1,200 coins**, with no periodic reset. The generated royal harbor offers these player-company cargo contracts when their goods are enabled. Their deadlines are capped to the configured run horizon, without increasing quantities:

| Contract | Total whole quantity | Coins per good | Window, inclusive | Maximum payment |
| --- | ---: | ---: | --- | ---: |
| Royal Planks | 10 Planks | 25 | Days 0–120 | 250 |
| Royal Furniture | 4 Furniture | 100 | Days 0–180 | 400 |
| Royal Flour | 12 Flour | 20 | Days 0–240 | 240 |

The maximum combined commitment is 890 coins; the remaining initial authority funds are not implicitly spent elsewhere. Partial whole-unit deliveries consume the finite remaining entitlement. Actual selected-ship cargo must be docked at the specified harbor and manual control enabled. Goods are exported as a recorded physical sink and payment goes authority→company. Insufficient funds, stock, remaining entitlement or an expired/not-yet-open window blocks execution without replenishment. NPCs do not secretly bypass contract eligibility.

## Public Royal Mint and Silver

Silver Mines require a Mine kit including Rope. Base production is 0.21 Silver per full day. Jewelry competes for the same Silver.

Commissioning the Mint pays **400 coins company→treasury**, once, and takes **four days**. It is public property, has no private factory warehouse and never appears in Company Value. Its delay is explicit and independent of private-facility Ascension timing. A pending Mint cannot issue currency.

The active public Mint accepts one whole Silver at the real dock. Issuance is 120 coins, with 95 for the supplier and 25 for the treasury. Leave four days between deliveries. Sixteen exchanges exhaust the 1,920 coin authorisation.

A buyer offering more than 95 after fees and transport can beat the Mint. A Jeweller can use 0.23 Silver to produce 0.16 Jewelry per fully staffed day, subject to inputs, storage and actual demand.

Public works may buy up to **20 delivered Planks at 25 coins each**, consuming the physical Planks. Payment comes only from actual treasury cash, including commissioning and public issuance shares. It is a bounded funded procurement, not an automatic household bailout. The separate circulation rules provide a bounded municipal levy/relief review. There is no bank, debt, credit line or inflation controller.

## Fleet construction and per-ship execution

The normal limit is three ships including orders. Small, Large and Ocean use the complete A2 bills and 200, 450 and 777 cash respectively. Forty coins of each cash component go to local labour. Purchased materials leave circulation at the actual ask. The cash share after labour goes to civic funds. Ocean requires Full.

An order placed on D completes after daily voyages on **D+4**. The completed ship is empty, docked at the shipwright, has capacity ten whole goods and speed 100, and receives a deterministic unique ID. Pending capital is replaced by the completed asset exactly once. Private-facility Ascensions do not change this schedule.

All owned ships share company cash; each keeps separate cargo, dock/voyage, policy, enablement and priority. Historical routes retain their industrial stage and at most four dockside actions per chain. New v3 pooled runs expose [ordered cargo itineraries](AUTOMATION.md#ordered-cargo-itineraries): exact stop/action/pass state and at most eight operations per ship per day, including skips and departure. Manual and automated commands target the selected `shipId`, validate actual dock/ownership and share the ordinary trade/transfer/departure operations. Stable priority/ordinal-ID execution still runs through one staged world operation. Switching selection or editing a draft is passive. Saving a blocked itinerary retains its next action, budget and all unsold mixed cargo.

The player explicitly chooses ordered market and company-stock actions through two to four towns; NPC merchants keep their complementary two-port policies. Neither system optimizes a strategy. An empty return still ties up the hull and exposes cargo to rival deliveries. The [headless route evidence](AUTOMATION.md#headless-evidence) checks repeated physical loops and funded Bakery output without introducing grants or subsidies.

## Reference Company Value and honest finance

```text
Company Value = company cash
              + reference value of all owned cargo and warehouse goods
              + completed ship reference value
              + completed private-facility reference value
              + paid pending ship/facility capital
```

Valuation version 2 uses A1 reference prices. Starting ships retain 50 coins per whole slot. Completed orders use A2 replacement total including materials and cash. Completed industries use A3 outlay. Value each held item once.

Starter gifts have positive reference value but zero historical paid basis. Multiple stores are counted once each. FIFO held basis is not added again. Treasury, households, public Mint, other owners and surrendered Silver are excluded. No depreciation or liquidation simulation exists. A finite market might be unable to buy the holdings at all; reference value is never described as realizable proceeds.

A Merchant starts with 1,800 cash and a 500-coin reference ship: Company Value **2,300**. Ordering a 260-coin Mill leaves cash **1,540** and adds 260 of pending or completed capital, preserving the same total before other operations. Commissioning the public Mint instead reduces private value because the payment acquires no private asset. Shipbuilding's own payment/material flow remains separately auditable.

Material FIFO retains original interval slices: `floor(C*end/Q)-floor(C*start/Q)`. Fractional sale/transfer/production releases exact acquisition basis. Private wages remain period expense: `operating surplus after wages = realized material margin - all wages paid`, including wages for still-held output. Public commissions, Mint receipts and surrendered-metal basis remain separate. Company Value change is not sale revenue, realized margin or full net profit.

## Run identity, local saves and objectives

The current identity is generator4/content4 plus the complete canonical generation configuration, valuation2, current pricing, seed, charter, Ascension, Grand Commission draft or Sandbox, storage2, itinerary1 and circulation1. Company rules version 3 appears in the comparison identity. Retry recreates that initial identity. Current schema 13 saves restore the complete world at its saved day. See [save policy](SAVES.md).

Grand Commission is the sole scored challenge, with four mandatory drafted goals and100 liquid coins by the configured deadline, day720 by default. The [Journal](GRAND_COMMISSION.md) distinguishes cumulative accomplishments and reversible conditions. Sandbox has no deadline. Current charters retain their real endowments; public Mint assets never count as company property.

## Evidence and unresolved tuning

The separate `--expanding-economy` report and `--expanding-economy --check` are the reproducible comparison surface. Keep deep multi-seed sweeps opt-in. Compare current idle, one-way imports, complementary commerce, Mill/upstream expansion, external exports, Silver/Mint development and a multi-ship production network. Audits must track exact accounts/flows/FIFO and value alongside actual paid food, wages, population, prosperity and blockages.

In particular, increasing Flour capacity can expose Grain, Logs, payroll or transport as the next limit. Minted money without food can still fail; food without household income can remain on shelves. Public-fund expenditure and exported goods are actual transactions, not evidence by themselves that an economy is sustainable. The [measured experiment analysis](EXPANDING_ECONOMY_EXPERIMENTS.md) records actual productive recovery, additional Flour output, three challenge wins and later household-affordability collapse. These bounded results do not imply permanent growth. Distinguish automated tests, Editor screenshots and standalone-player interaction in the [acceptance record](REPOSITORY-CLEANUP.md).

GitHub Pages remains manual-only. This task neither publishes nor reconfigures it.

## New modern circulation revision

Task2.4 added port handling expenses, one bounded municipal review, a Coverage luxury-target floor and finite role-specific starting imports. These [circulation1 rules](ECONOMIC_CIRCULATION_REVIEW.md) remain part of current v3 worlds. Harbor displays exact gross and net settlement. Ledger separates wages, fees, FIFO, capital and Mint receipts. The separate `--economic-circulation --check` verifies matched experiments alongside the current productive-economy report.
