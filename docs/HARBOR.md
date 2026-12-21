# Harbor and company town stock

New Run starts with Expanding Economy v3 and the Grand Commission. Inspect the full seeded map before drafting; valid seed edits change the preview, while invalid text leaves the last valid map intact. Sandbox remains a separate explicit choice. Loading or retrying preserves the saved run's original rules.

## One harbor work surface

Open Harbor from the town's visible action or by selecting a ship and right-clicking a town. Its paired modes are **Market ↔ Ship**, **Market ↔ Store** and **Store ↔ Ship**. Set an order quantity and use a commodity arrow. Read **Buys now** and the net proceeds before selling. The buy arrow shows the next marginal ask. Arrow tooltips show the exact payment or gross, fee and net receipt. Selecting the commodity opens its breakdown and cross-town comparison. The detailed **Inspect** scope is independent of the physical order destination. A remote ship is visible for information but cannot trade or transfer here. Company stock can trade locally while ships are away. NPC cargo remains read-only.

- **Buy / Sell** follows Market → Ship or Ship → Market, or Market → Warehouse or Warehouse → Market for company stock. The commodity tooltip lists the theoretical marginal bid before fees. Expand the calculation for the order’s first and last prices and average.
- **Load / Unload** follows Warehouse → Ship or Ship → Warehouse at the actual dock. No cash changes and no economic day passes. Material FIFO slices retain their acquisition intervals.
- Ship orders use whole cargo units. Local stock purchases/sales can use fractional quantities. Presets edit a proposal; they do not execute it. Confirming uses the current authoritative snapshot, so a stale proposal must be refreshed.
- Read **Buys now** before committing. A town may want fewer units than you carry. **For** quotes a sample delivery when you have no transferable draft. **Try** shows a smaller sale from your holdings with its net proceeds after fees. A dash on the arrow means your exact order cannot execute. When the town wants zero crates the row explains why. Enter that quantity or choose **Max sell** for the selected good, then recheck the amount and submit the order.

Industry constructs facilities and controls each factory's enabled state, operating rate and priority through one Apply/Cancel draft. A missing-input action opens this paid warehouse exchange and returns to the same factory. **Warehouse automation** in Harbor opens the same town-wide Buy/Sell controls as Industry's Warehouse rules tab. Valid warehouse policy edits autosave; invalid drafts leave the applied policy unchanged. This policy autosave does not write a local save slot. Each local facility uses the same company stock and one trading policy.

New v3 runs also link the selected owned ship to [Fleet → Route planner](AUTOMATION.md#ordered-cargo-itineraries). Plan ordered market buys/sales and company-stock loads/unloads through two to four actual towns while retaining mixed cargo. Harbor still handles ordinary manual transactions; choose **Manual control** before submitting ship orders. Pausing the route retains its cursor, voyage and cargo. Planner **Inspect harbor** returns to this same transaction surface; remote information never grants transfer permission.

## Why a town stops buying

The breakdown shows the current quantity the town can take from a ship or warehouse. It considers household budgets and substitutes, industry, municipal use, local bills, current stock and committed supply. Recurring needs use a ten-day outlook by default. This is separate from the twelve-day production comparison. Private inventory remains yours until sold.

A positive bid gives a price per unit. It can coexist with zero demand. For instance, households may need only 0.4444 crates of Pottery. A ship can deliver one whole crate if it fits. A warehouse sale stops at the remaining fraction. Shipping a whole crate leaves extra stock that also competes with Soap and Clothing. A second seller cannot round up a covered need again.

When a run includes local income, the ten-day outlook counts each expected credit once. Residents cannot spend tomorrow’s money today. The civic fund helps pay for food relief. Public facilities hire for feasible work with a reachable use. Their wages and ordinary purchases are independent of the civic balance. A loaded schema 12 run keeps its original cash limits on market purchases and public wages.

## Read a commodity's local role

Every commodity row keeps its artwork and shows **Produces**, **Uses**, **Makes + uses** or **Trade only**, current scoped stock, local ship cargo, current buying limit, net sale proceeds and marginal ask, and signed production, use and net. The common window is **the next 12 economic days**, from tomorrow through day +12 inclusive. Quantities retain fractional precision. Quotes remain public market prices in either inspection scope.

| Inspect scope | Production | Inputs and needs | Excluded |
| --- | --- | --- | --- |
| Town market | Public facilities | Public recipe inputs, eligible household needs and municipal own-use | Private output and private recipe inputs |
| Company warehouse | Your operational local facilities | Those facilities' recipe inputs | Public production, households and other owners |

Forecasts estimate the selected daily recipe and its input needs. Compare the last settlement, labour and actual inventory before committing.

Household needs hold current population and luxury eligibility fixed and carry the exact saved demand remainder through the window. Need is not a completed purchase. The breakdown separately shows the next current-state stock/affordability preview and **Last actual** consumed, desired, paid and unmet amounts; before an observation it says so. Input usage and household need are additive when both use a good. Municipal own-use remains a separate consumption rule with no retail payment.

**Net = enabled potential output − recipe inputs − consumption needs.** It indicates a conditional local dependency or surplus, not future stock or guaranteed profit. The window excludes market trades, automatic procurement/sales, ship transfers/voyages, contracts and Mint operations. **Stock < need** compares current stock with gross window needs; intervening production or imports may cover the gap. Eligible construction stays in Industry.

## Compare possible destinations

Select a commodity and open **compare towns**. Each town shows whole crates wanted now, net proceeds for one ship crate, public stock, marginal ask and travel days from the selected ship’s current dock when applicable. When even one crate cannot sell, the net column shows a dash and the row explains why. A row opens that town's Harbor while keeping the commodity selected. Comparison is read-only and never permits remote ship trading.

An ask/bid spread is only an opportunity to investigate. Bulk order totals change along inventory edges, ordinary sales pay handling fees, a rival can fill the same need first, and conditions can change during a real voyage. Use the actual trade preview at the destination to determine an executable amount. No future price or profit is promised.

## Shared stock rules, version 2

One company owns one physical store and one FIFO account at each town where it has a private facility or completed Trading Depot. Public market stock, other companies' stocks, other towns and ship holds remain separate. A warehouse adapter validates the named facility's owner and port before resolving this store; industrial shipping uses the same adapter and real voyages.

Capacity is the checked sum of local owned facilities' authored warehouse capacities and completed Trading Depot capacity. Granted and paid pending sites contribute storage immediately. Their warehouse may buy/sell independently, while pending factories skip production including on their completion day. They first become production-eligible one full interval after completion. A completed Trading Depot provides independent company storage without a facility; both require real investment.

The shared output ceiling for a recipe is the sum of the output limits of operational local facilities with that exact recipe. Installed but disabled facilities still contribute capacity; pending facilities do not contribute output ceilings. Multiple Mills therefore provide additional throughput and output headroom. A recipe without an output ceiling still respects finite aggregate warehouse capacity.

Production reads fresh shared stock in town, priority and stable facility order. The selected recipe and optional policy determine which inputs can be used.

One town warehouse policy controls all goods, including shipping-only stock. Buy rules fill toward a target before production; Sell rules sell above a reserve afterward. Each configured good gets at most one ordinary exact trade per phase. When both directions are enabled, target must not exceed reserve. Rules respect finite stock, space, company cash reserve, local demand and marginal limits. Set reserves for materials or shipping stock explicitly. New warehouses have all rules off; disabling a factory leaves warehouse rules intact.

Facilities retain separate identities, settings and per-mode work even at the same pool. The pool alone holds and trades the goods.

## Identity and saves

New games use Model C with schema 13, storage2, itinerary1 and economic rules1. The codec validates one owned pool per company/town, derived capacity, zero duplicate facility inventory, FIFO agreement and itinerary progress before replacing a session. Retry preserves the original identity. See [save policy](SAVES.md).

## Completion and diagnostic export

The authoritative winning operation freezes the economy immediately. The host acknowledges completion and offers **View results** without requiring another day or a timed animation. The frozen map, Journal and save remain inspectable.

Development builds and the Editor expose **Export Run Report** on diagnostic surfaces. It creates a raw portable save plus a human-readable report under `Application.persistentDataPath/Exports`, displaying the actual paths. Unique safe filenames prevent accidental replacement; size limits bound output. Export neither changes the world nor uses a save slot.

Reports separate civic funds, households, companies, treasury and finite outside money; list physical stores/FIFO, ships, facilities, input/payroll/output status, prices/targets and objective conditions. Recent host events are explicitly **partial bounded history**, not a complete lifetime transaction ledger. Exporting a difficult economy does not repair its finances or stock. Keep private playtest saves out of published documentation.

## Modern sale handling fees

Economic rules1 Harbor previews show the gross market payment, exact port service fee, net company receipts and civic and worker shares. The company pays 2% on successful ordinary sales from either ships or local stock. Buying and private transfers are exempt. A fee is withheld from sale proceeds; no upfront seller cash is needed. Only accepted sales pay the fee. Fractional orders and split sales retain exact cumulative rounding. [Town and Ledger explanations](ECONOMIC_CIRCULATION_REVIEW.md#commercial-handling) keep these expenses separate from FIFO and wages.
