using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SaltAndLedger.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace SaltAndLedger.UnityHost
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class ArchipelagoLabController : MonoBehaviour
    {
        private readonly List<string> goodIds = new List<string>();
        private readonly List<string> portIds = new List<string>();
        private readonly List<string> shipIds = new List<string>();
        private string status;
        private bool statusIsError;

        public ArchipelagoLabSession Session { get; private set; }
        public VisualElement Root { get; private set; }
        public ArchipelagoMap Map { get; private set; }
        public ArchipelagoTextScale TextScale { get; private set; }

        private void Start()
        {
            Root = GetComponent<UIDocument>().rootVisualElement;
            TextScale = new ArchipelagoTextScale(Root);
            try
            {
                var canonical = Resources.Load<TextAsset>("CanonicalContent");
                if (canonical == null)
                    throw new InvalidOperationException("Canonical content is missing. Run python tools/prepare_unity.py.");
                var generationAsset = Resources.Load<TextAsset>("WorldGeneration");
                if (generationAsset == null)
                    throw new InvalidOperationException("World generation configuration is missing. Run python tools/prepare_unity.py.");
                defaultGenerationConfiguration = WorldGenerationConfiguration.Parse(generationAsset.text);
                setupConfiguration = defaultGenerationConfiguration;
                Session = new ArchipelagoLabSession(ContentLoader.Load(canonical.text), defaultGenerationConfiguration);
                Map = new ArchipelagoMap();
                Element<VisualElement>("mapContainer").Add(Map);
                Map.PortSelected += SelectCommandPort;
                Map.ShipSelected += SelectCommandShip;
                Map.PortTradeRequested += OpenTrade;
                Bind();
                BindRunExperience();
                BuildCommandDeck();
                Refresh();
                ShowScreen(ArchipelagoScreen.MainMenu);
                Debug.Log("Salt & Ledger Archipelago Lab ready: day 0, " + Session.Snapshot.Ports.Count + " ports, " + Session.Snapshot.Ships.Count + " ships.");
            }
            catch (Exception exception) { ReportException(exception); }
        }

        private void Update()
        {
            if (Session == null || Map == null) return;
            try
            {
                if (Session.AdvancePlayback(Time.unscaledDeltaTime) > 0)
                {
                    status = Session.LastStatus;
                    Refresh();
                }
                Map.AdvanceVisual(Time.unscaledDeltaTime, Session.IsPlaying && SmoothMovement);
            }
            catch (Exception exception)
            {
                Session.Pause();
                ReportException(exception);
            }
        }

        private void Bind()
        {
            var goods = Session.Content.Goods.Where(good => Session.Snapshot.Ports.Values.First().Quotes.ContainsKey(good.Id))
                .OrderBy(good => good.Id, StringComparer.Ordinal).ToArray();
            goodIds.AddRange(goods.Select(good => good.Id));
            portIds.AddRange(Session.Snapshot.Ports.Keys.OrderBy(id => id, StringComparer.Ordinal));
            shipIds.AddRange(Session.Snapshot.Ships.Keys.OrderBy(id => id, StringComparer.Ordinal));
            SetChoices("shipPicker", new[] { "Inspect ship…" }.Concat(shipIds.Select(id => ShipChoice(Session.Snapshot.Ships[id]))).ToList());
            Element<DropdownField>("shipPicker").RegisterValueChangedCallback(_ =>
            {
                var index = Element<DropdownField>("shipPicker").index;
                if (index > 0) SelectCommandShip(shipIds[index - 1]);
            });
            var goodNames = goods.Select(good => good.Name).ToList();
            SetChoices("goodDropdown", goodNames);
            SetChoices("speedDropdown", new List<string> { "1×", "3×", "10×" });
            Element<DropdownField>("speedDropdown").RegisterValueChangedCallback(_ =>
                Run(() => Session.SetPlaybackSpeed(new[] { 1, 3, 10 }[Math.Max(0, Element<DropdownField>("speedDropdown").index)])));
            Element<DropdownField>("goodDropdown").RegisterValueChangedCallback(_ => Run(RefreshPreviews, false));
            Element<TextField>("quantityField").RegisterValueChangedCallback(_ => Run(RefreshPreviews, false));
            Click("playButton", () => Run(Session.Play));
            Click("pauseButton", () => Run(Session.Pause));
            Click("nextDayButton", () => Run(() => Session.NextDay()));
            Click("playerShipButton", () => SelectCommandShip(Session.Player.Id));
            Click("resetButton", RequestRestart);
            Click("sailButton", () => Run(() => Session.Sail()));
            Click("buyButton", () => Trade(TradeDirection.Buy));
            Click("sellButton", () => Trade(TradeDirection.Sell));
            BindOverlays();
            SetIndex("goodDropdown", goodIds.IndexOf("logs"));
        }

        private void SetChoices(string name, List<string> choices)
        {
            var field = Element<DropdownField>(name);
            field.choices = choices;
            field.SetValueWithoutNotify(choices[0]);
        }




        private void SetIndex(string name, int index)
        {
            var field = Element<DropdownField>(name);
            field.SetValueWithoutNotify(field.choices[Math.Max(0, index)]);
        }



        private long ReadLong(string name, string label, bool allowZero)
        {
            if (!long.TryParse(Element<TextField>(name).value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ||
                value < (allowZero ? 0 : 1))
                throw new ArgumentException(label + " must be a " + (allowZero ? "nonnegative" : "positive") + " whole number.");
            return value;
        }

        private void Trade(TradeDirection direction)
        {
            Run(() =>
            {
                var amount = ReadIndustryQuantity("quantityField", "Quantity", false);
                if (HarborUsesLocalStock)
                {
                    if (harborFacilityId == null) throw new InvalidOperationException("Construct a local facility to create company storage.");
                    Session.WarehouseTrade(harborFacilityId, direction, SelectedGoodId(), amount, tradeSnapshot);
                }
                else
                {
                    if (tradeShipId != Session.Player.Id) throw new InvalidOperationException("Select an owned ship to trade its cargo.");
                    if (amount % Session.Snapshot.QuantityScale != 0) throw new ArgumentException("Ship orders require whole goods. Use company local stock for fractional trades.");
                    Session.Trade(direction, SelectedGoodId(), amount, tradeSnapshot);
                }
            });
            RefreshTradeOverlay();
        }

        private void Refresh()
        {
            RefreshRunChoices();
            var snapshot = Session.Snapshot;
            var player = Session.Player;
            SetText("dayLabel", "DAY " + Number(snapshot.Day));
            SetText("cashLabel", "Cash " + Money(player.Cash) + "  ·  cargo " + Q(player.CargoUnits) + "/" + Q(player.CargoCapacity));
            if (snapshot.Economy != null)
            {
                var value = snapshot.CompanyValue(player.OwnerId);
                SetText("cashLabel", "Cash " + Money(player.Cash) + " · Value " + Money(value.Total));
                Element<Label>("cashLabel").tooltip = "Reference Company Value; not liquidation proceeds. Change " + SignedMoney(value.Change) +
                    " · surplus after wages" + (snapshot.Circulation == null ? " " : " and fees ") +
                    SignedMoney(snapshot.Circulation == null ? snapshot.Accounting.Companies[player.OwnerId].OperatingSurplusAfterWages :
                        snapshot.Accounting.Companies[player.OwnerId].OperatingSurplusAfterExpenses) + ". Open Company or Ledger for the breakdown.";
            }
            else Element<Label>("cashLabel").tooltip = "";
            SetText("playbackLabel", Session.IsPlaying ? "Playing " + Session.PlaybackSpeed + "×" : "Paused");
            Element<Button>("playButton").SetEnabled(!Session.IsPlaying && !Session.IsChallengeEnded);
            Element<Button>("nextDayButton").SetEnabled(!Session.IsChallengeEnded);
            Element<Button>("pauseButton").SetEnabled(Session.IsPlaying);
            Map.Present(snapshot, Presentation.HasSelection ? Session.SelectedPortId : null,
                Presentation.HasSelection ? Session.SelectedShipId : null, Session.IsPlaying && SmoothMovement, Session.PlaybackInterval);
            Map.AdvanceVisual(0, Session.IsPlaying && SmoothMovement);
            SetIndex("shipPicker", Session.SelectedShipId == null ? 0 : shipIds.IndexOf(Session.SelectedShipId) + 1);
            SetText("mapHint", Session.NavigationArmed
                ? "Your ship selected · right-click a town to trade; left-click to plan a voyage."
                : "Select an island to inspect its economy. Select a ship to inspect cargo and voyages.");
            var isShip = Session.SelectedShipId != null;
            Element<VisualElement>("portContext").EnableInClassList("hidden", isShip);
            Element<VisualElement>("shipContext").EnableInClassList("hidden", !isShip);

            RefreshPort();
            if (isShip) RefreshShip(snapshot.Ships[Session.SelectedShipId]);
            // Opening Harbor performs this same refresh against the current
            // snapshot. Avoid rebuilding 39 hidden rows on every day advance.
            if (TradeIsOpen) RefreshPreviews();
            RefreshIndustry();
            RefreshChallenge();
            RefreshNavigation();
            RefreshActivity();
            SetText("statusLabel", status ?? Session.LastStatus);
            Element<Label>("statusLabel").EnableInClassList("error", statusIsError);
            RefreshModalStatus();
            RefreshRunExperience();
            RefreshCityEconomy();
            RefreshContextLayout();
            RefreshDevelopment();
            RefreshOpportunities();
            RefreshCommandDeck();
        }

        private void RefreshNavigation()
        {
            var ship = Session.Player;
            var destination = Session.PendingDestinationId;
            var text = ship.DockedPortId != null ? "Your ship: docked at " + PortName(ship.DockedPortId) :
                "Your ship: sailing to " + PortName(ship.DestinationPortId) + " · " +
                ship.RemainingTravelDays + "/" + ship.VoyageDurationDays + " days remain";
            if (destination != null && ship.DockedPortId != null)
            {
                var route = Session.Snapshot.GetPath(ship.DockedPortId, destination, ship.Configuration.Speed);
                text += "\nProposed: " + PortName(destination) + " · " + route.Distance + " distance units · " +
                    route.DurationDays + " days at speed " + ship.Configuration.Speed +
                    (route.Legs.Count > 1 ? ". Via " + string.Join(" → ", route.PortIds.Skip(1).Take(route.PortIds.Count - 2).Select(PortName)) + ". Transit does not dock." : ".");
            }
            SetText("voyageLabel", text);
            var sail = Element<Button>("sailButton");
            sail.text = destination == null ? "Confirm voyage" : "Sail to " + PortName(destination);
            sail.SetEnabled(destination != null && ship.DockedPortId != null &&
                destination != ship.DockedPortId && !ship.AutomationEnabled && !Session.IsChallengeEnded);
            sail.EnableInClassList("hidden", destination == null);
        }

        private void RefreshPort()
        {
            var port = Session.Snapshot.Ports[Session.SelectedPortId];
            SetText("selectionTitle", port.Name);
            SetText("selectionSubtitle", port.Role);
            SetText("marketCashLabel", TownAccount + " " + Money(port.MarketCash));
            SetText("marketSaleHeader", UsesLocalDemand ? "NET / 1" : "SELL");
            SetText("marketTerms", UsesLocalDemand ?
                "Net for one ship crate after fees. Remote estimates can change before arrival. Buy shows the first marginal ask." :
                "Prices are the next marginal unit, from your perspective.");
            var rows = Element<VisualElement>("marketRows");
            rows.Clear();
            foreach (var goodId in goodIds)
            {
                var price = Session.Snapshot.GetMarketQuote(port.Id, goodId);
                var row = new VisualElement();
                row.AddToClassList("commodity-row");
                var name = new Label(Session.Content.GetGood(goodId).Name) { tooltip = Session.Content.GetGood(goodId).Description };
                name.AddToClassList("commodity-name");
                row.Add(name);
                AddCell(row, Q(port.Inventory[goodId]));
                if (UsesLocalDemand)
                {
                    var sale = UnitOffer(Session.Snapshot, port.Id, goodId);
                    name.text += "\nBuys now · " + Q(sale.Demand.Value.WholeLimit) + (sale.Accepted == 0 ? "\n" + sale.Reason : "");
                    name.tooltip = TheoreticalBid(price.Bid) + "\n" + name.tooltip;
                    AddCell(row, NetOffer(sale));
                }
                else AddCell(row, price.Bid.HasValue ? Number(price.Bid.Value) : "—");
                AddCell(row, price.Ask.HasValue ? Number(price.Ask.Value) : "—");
                rows.Add(row);
            }
            var docked = Session.Snapshot.Ships.Values.Where(ship => ship.DockedPortId == port.Id).ToArray();
            SetText("dockedLabel", docked.Length == 0 ? "No ships docked." : "Docked: " +
                string.Join(", ", docked.Select(ship => ship.Name + (ship.IsPlayer ? " (you)" : " (NPC)"))));
            var industries = new List<string>();
            foreach (var facility in port.Facilities)
            {
                var configuration = facility.Configuration;
                var building = configuration.Instance;
                var recipe = Session.Content.GetRecipe(building.RecipeId);
                var inputs = recipe.Inputs.Count == 0 ? "Natural extraction; no tradeable inputs" : Quantities(recipe.Inputs);
                var availability = recipe.Inputs.Count == 0 ? "" : "\nInputs now: " +
                    string.Join(", ", recipe.Inputs.Select(input => Q(port.Inventory[input.GoodId]) + "/" + input.Quantity +
                        " " + Session.Content.GetGood(input.GoodId).Name));
                industries.Add(Session.Content.GetBuilding(building.BuildingId).Name + " · " + recipe.Name + "\n" +
                    inputs + " → " + Quantities(recipe.Outputs) + "\nEvery " + configuration.IntervalDays +
                    " days · " + (facility.NextDueDay <= Session.Snapshot.Day
                        ? "due since day " + facility.NextDueDay + "; retries on the next day when enabled"
                        : "next opportunity day " + facility.NextDueDay) +
                    (configuration.OutputStockLimit.HasValue ? " · output ceiling " + Q(configuration.OutputStockLimit.Value) : "") +
                    "\n" + (facility.Enabled ? ArchipelagoLabSession.FacilityStatus(facility.LastOutcome) : "Disabled") + LastSiteWork(building.Id) + availability);
            }
            SetText("productionLabel", industries.Count == 0 ? "No production facilities." : string.Join("\n\n", industries));
            var consumption = port.Consumption.Select(rule => Q(rule.Configuration.PreviewDemand(port.City?.Population ?? 0, rule.DemandRemainder).Quantity) + " " +
                Session.Content.GetGood(rule.Configuration.GoodId).Name + " every " + rule.Configuration.IntervalDays +
                " days · next day " + rule.NextDueDay + "\nLast unmet " + Q(rule.LastUnmetQuantity) +
                " · cumulative unmet " + Q(rule.TotalUnmetQuantity)).ToArray();
            SetText("consumptionLabel", consumption.Length == 0 ? "No recurring local consumption." : string.Join("\n\n", consumption) +
                (port.City == null ? "\nHistorical physical consumption removes stock; household payments are not modeled."
                    : "\nHouseholds can substitute goods within each basket. Municipal own-use removes market stock without self-payment. Inspect Needs & coverage for exact amounts and causes."));
            SetText("economySummaryLabel", port.Facilities.Count + " public industries · " +
                Session.Snapshot.PrivateFacilities.Values.Count(f => f.OwnerId == Session.Player.OwnerId && f.PortId == port.Id) +
                " private industries · " + port.Consumption.Count +
                " consumption rules" + (port.Consumption.Any(rule => rule.LastUnmetQuantity > 0) ? "\nRecent demand unmet. Inspect economy details." : ""));
            SetText("pricingLabel", string.Join("\n\n", port.Quotes.Values.Select(quote =>
            {
                var pricing = quote.Pricing;
                return Session.Content.GetGood(quote.GoodId).Name + (pricing == null ? ": fixed quotes" :
                    ": " + pricing.Model + ", reference " + pricing.ReferencePrice + ", target stock " + Q(pricing.TargetStock) +
                    ", sensitivity " + pricing.Sensitivity + ", bounds " + pricing.MinPrice + "–" + pricing.MaxPrice +
                    ", spread " + pricing.Spread);
            })) + "\nTarget stock is a pricing parameter. It does not refill the market.");
            var deliveries = Session.Activity.Where(item => item.PortId == port.Id && item.ShipId != null).Take(3).ToArray();
            SetText("deliveriesLabel", deliveries.Length == 0 ? "No recent ship activity here." :
                string.Join("\n", deliveries.Select(item => "D" + item.Day + " · " + item.Message)));
        }

        private void RefreshShip(RegionalShipSnapshot ship)
        {
            SetText("selectionTitle", ship.Name);
            SetText("selectionSubtitle", ship.IsPlayer ? "Player ship · " + ship.OwnerId :
                "NPC company · " + Session.Snapshot.Companies[ship.OwnerId].Name);
            SetText("shipStateLabel", ship.DockedPortId != null ? "Docked at " + PortName(ship.DockedPortId) :
                "Sailing " + PortName(ship.OriginPortId) + " → " + PortName(ship.DestinationPortId) +
                "\n" + ship.RemainingTravelDays + " of " + ship.VoyageDurationDays + " days remaining");
            SetText("shipCargoLabel", "Cargo " + Q(ship.CargoUnits) + "/" + Q(ship.CargoCapacity) + "\n" +
                string.Join(", ", goodIds.Select(id => Q(ship.Cargo[id]) + " " + Session.Content.GetGood(id).Name)) +
                "\nShared company cash " + Money(ship.Cash));
            var policy = ship.Policy;
            SetText("shipPolicyLabel", policy == null ? "No route policy." : PortName(policy.OriginPortId) + " → " +
                PortName(policy.DestinationPortId) + "\nOutbound " + LegText(policy.Outbound) +
                "\nReturn " + (policy.ReturnLeg == null ? "none" : LegText(policy.ReturnLeg)) +
                "\nMinimum source stock: " + Q(ship.Configuration.MinimumOriginStock) +
                "; return source stock: " + Q(ship.Configuration.MinimumReturnStock) +
                "\nReserve " + Money(policy.CashReserve) + (policy.AllowEmptyReturn ? " · empty return allowed" : " · loaded return only"));
            if (ship.Itinerary != null)
                SetText("shipPolicyLabel", "Ordered itinerary · " + string.Join(" → ", ship.Itinerary.Stops.Select(stop => PortName(stop.PortId))) +
                    " → loop\n" + ship.Itinerary.Stops.Sum(stop => stop.Commands.Count) +
                    (ship.IsPlayer ? " actions · open Route planner to inspect each action." : " scheduled cargo orders · company controlled."));
            else if (UsesItineraries && ship.IsPlayer) SetText("shipPolicyLabel", "No itinerary assigned. Open Fleet / Route planner to draft this ship's ordered work.");
            if (ship.IndustrialPolicy != null)
                SetText("shipPolicyLabel", "Company logistics · " + PortName(ship.IndustrialPolicy.OriginPortId) + " → " +
                    PortName(ship.IndustrialPolicy.DestinationPortId) + " · " + ship.IndustrialStage);
            var decision = Session.DecisionFor(ship.Id);
            SetText("shipDecisionLabel", DecisionText(decision));
            SetText("shipControlLabel", ship.IsPlayer ? "You may disable your route and trade or plan a voyage manually." :
                CompanyInspection(ship.OwnerId));
        }

        private string CompanyInspection(string ownerId)
        {
            var world = Session.Snapshot;
            var company = world.Companies[ownerId];
            var fleet = world.Ships.Values.Where(s => s.OwnerId == ownerId).OrderBy(s => s.Id, StringComparer.Ordinal);
            var sites = world.PrivateFacilities.Values.Where(f => f.OwnerId == ownerId).OrderBy(f => f.Id, StringComparer.Ordinal);
            var orders = world.Economy?.ShipOrders.Where(o => o.OwnerId == ownerId).ToArray() ?? Array.Empty<ShipConstructionOrder>();
            return "Inspection only · " + company.Name +
                "\nFleet: " + string.Join(", ", fleet.Select(s => s.Name + " (" +
                    (s.DockedPortId == null ? "sailing to " + PortName(s.DestinationPortId) : PortName(s.DockedPortId)) + ")" +
                    (s.Policy == null ? "" : " · " + PortName(s.Policy.OriginPortId) + " → " + PortName(s.Policy.DestinationPortId)) +
                    (s.IndustrialPolicy == null ? "" : " · company logistics to " + PortName(s.IndustrialPolicy.DestinationPortId)) +
                    (s.Itinerary == null ? "" : " · " + string.Join(" → ", s.Itinerary.Stops.Select(stop => PortName(stop.PortId)))))) +
                "\nIndustries: " + (sites.Any() ? string.Join(", ", sites.Select(f => Session.Content.GetBuilding(f.Blueprint.BuildingId).Name +
                    " at " + PortName(f.PortId) + " · " + (f.ConstructionStatus == FacilityConstructionStatus.UnderConstruction
                        ? "completes day " + f.ConstructionCompletionDay : f.Enabled ? "operating rate " + f.OperatingRate + "%" : "suspended") +
                    " · " + f.BatchesProduced + " production days")) : "none") +
                "\nWarehouses: " + world.CompanyStockpiles.Values.Count(w => w.OwnerId == ownerId) +
                "\nShips under construction: " + (orders.Length == 0 ? "none" : string.Join(", ", orders.Select(o =>
                    PortName(o.PortId) + " · completes day " + o.CompletionDay)));
        }

        private void RefreshPreviews() => RefreshTradeOverlay();


        private void RefreshActivity()
        {
            SetText("latestEventLabel", Session.Activity.Count == 0 ? "" : "D" + Session.Activity[0].Day + " · " + Session.Activity[0].Message);
            var container = Element<VisualElement>("activityEntries");
            container.Clear();
            foreach (var entry in Session.Activity)
            {
                var label = new Label("D" + entry.Day + " · " + entry.Message);
                label.AddToClassList("activity-entry");
                container.Add(label);
            }
        }

        private string DecisionText(RegionalDecision decision)
        {
            var actor = decision.Before.Ships[decision.ShipId];
            if (UsesItineraries && actor.IsPlayer && actor.Itinerary == null) return "Manual control · no itinerary assigned. Draft one in Fleet / Route planner.";
            if (decision.ItineraryDetail != null)
                return "Itinerary · " + decision.ItineraryDetail.Kind + "\n" + decision.Reason;
            if (decision.IndustrialDetail != null)
                return actor.IndustrialStage + " · " + decision.IndustrialDetail.Action + "\n" + decision.Reason;
            var text = !actor.AutomationEnabled
                ? (actor.IsPlayer ? "Manual control" : "Automation disabled") + "\n" + decision.Reason
                : EconomicText.Stage(decision.Stage) + " · " + EconomicText.Action(decision.Action) + "\n" + decision.Reason;
            if (decision.Preview != null)
                text += "\n" + Q(decision.SelectedQuantity) + " " + Session.Content.GetGood(decision.Preview.GoodId).Name +
                    " · " + PreviewText(decision.Preview) + "\n" + QuantityExplanation(decision);
            if (decision.Detail?.Departure != null)
                text += "\nDestination: " + PortName(decision.Detail.Departure.DestinationPortId) + ".";
            return text;
        }

        private string QuantityExplanation(RegionalDecision decision)
        {
            var ship = decision.Before.Ships[decision.ShipId];
            var preview = decision.Preview;
            if (ship.Policy == null || preview == null || decision.Detail?.Trade == null) return "";
            var leg = decision.Stage == AutomationStage.ReturnLoading || decision.Stage == AutomationStage.ReturnSale
                ? ship.Policy.ReturnLeg : ship.Policy.Outbound;
            if (leg == null) return "";
            var portId = decision.Detail.Trade.PortId;
            var port = decision.Before.Ports[portId];
            if (preview.Direction == TradeDirection.Buy)
            {
                if (preview.Quantity + (long)ship.Cargo[preview.GoodId] >= leg.MaxPurchaseQuantity)
                    return "This fills the configured shipment target.";
                if (preview.Quantity >= ship.CargoCapacity - ship.CargoUnits)
                    return "A larger purchase would exceed free cargo capacity.";
                if (preview.Quantity >= port.Inventory[preview.GoodId])
                    return "This uses all currently available source stock.";
            }
            else if (preview.Quantity >= ship.Cargo[preview.GoodId])
                return "This sells all carried units of this commodity.";
            if (preview.Quantity > int.MaxValue - Session.Snapshot.QuantityScale) return "The public quantity bound has been reached.";
            // Explain one larger proposal using the authoritative preview, never a price formula.
            var larger = decision.Before.PreviewTrade(ship.Id, portId,
                new TradeCommand(preview.Direction, preview.GoodId, preview.Quantity + Session.Snapshot.QuantityScale));
            if (larger.Price != null)
            {
                if (preview.Direction == TradeDirection.Buy && larger.Price.LastMarginalPrice > leg.MaxBuyPrice)
                    return "One more unit would cost up to " + Number(larger.Price.LastMarginalPrice) +
                        ", above the buy limit " + Number(leg.MaxBuyPrice) + ".";
                if (preview.Direction == TradeDirection.Sell && larger.Price.LastMarginalPrice < leg.MinSellPrice)
                    return "One more unit would lower the final bid to " + Number(larger.Price.LastMarginalPrice) +
                        ", below the sell limit " + Number(leg.MinSellPrice) + ".";
                if (preview.Direction == TradeDirection.Buy && larger.TotalAmount > leg.MaxPurchaseExpenditure)
                    return "One more unit would exceed the total purchase expenditure cap.";
                if (preview.Direction == TradeDirection.Buy && larger.TotalAmount > Math.Max(0, ship.Cash - ship.Policy.CashReserve))
                    return "One more unit would exceed cash available after the reserve.";
            }
            return larger.Outcome == TradeOutcome.Traded ? "The route uses the largest qualifying exact order." :
                "A larger order is blocked: " + EconomicText.Outcome(larger.Outcome) + ".";
        }

        private string LegText(RouteLeg leg) => Session.Content.GetGood(leg.GoodId).Name + " " +
            Q(leg.MinShipmentQuantity) + "–" + Q(leg.MaxPurchaseQuantity) + " · buy ≤ " + leg.MaxBuyPrice +
            " · sell ≥ " + leg.MinSellPrice + (leg.MaxPurchaseExpenditure == long.MaxValue ? "" : " · spend ≤ " + Money(leg.MaxPurchaseExpenditure));
        private string Quantities(IEnumerable<RecipeQuantity> values) =>
            string.Join(", ", values.Select(value => value.Quantity + " " + Session.Content.GetGood(value.GoodId).Name));
        private string PreviewText(TradeAttempt preview) => preview.Price == null ?
            EconomicText.Outcome(preview.Outcome) + "." :
            "Exact total " + Money(preview.TotalAmount) + " · first " + Number(preview.Price.FirstMarginalPrice) +
            " / last " + Number(preview.Price.LastMarginalPrice) +
            (preview.Outcome == TradeOutcome.Traded ? "" : "\n" + EconomicText.Outcome(preview.Outcome));
        private string SelectedGoodId() => goodIds[Math.Max(0, Element<DropdownField>("goodDropdown").index)];
        private string ShipChoice(RegionalShipSnapshot ship) => ship.Name + (ship.IsPlayer ? " (you)" : " · " + Session.Snapshot.Companies[ship.OwnerId].Name);
        private string PortName(string id) => Session.Snapshot.Ports[id].Name;
        private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
        private static string Signed(long value) => (value > 0 ? "+" : "") + Number(value);
        private string Q(long value) => Session.Quantity(value);
        private string Money(long value) => Session.Coins(value);
        private string Money(System.Numerics.BigInteger value) => ((decimal)value / Session.Snapshot.MoneyScale).ToString("0.####", CultureInfo.InvariantCulture);
        private string SignedMoney(long value) => (value > 0 ? "+" : "") + Money(value);
        private T Element<T>(string name) where T : VisualElement => Root.Q<T>(name) ??
            throw new InvalidOperationException("Archipelago UI element missing: " + name);
        private void SetText(string name, string value) => Element<Label>(name).text = value;
        private void Click(string name, Action action) => Element<Button>(name).clicked += action;
        private static void AddCell(VisualElement row, string value)
        {
            var cell = new Label(value);
            cell.AddToClassList("commodity-cell");
            row.Add(cell);
        }

        private void Run(Action action, bool useSessionStatus = true)
        {
            try
            {
                action();
                if (useSessionStatus) { status = Session.LastStatus; statusIsError = false; }
                Refresh();
            }
            catch (ArgumentException exception) { Validation(exception.Message); }
            catch (InvalidOperationException exception) { Validation(exception.Message); }
            catch (Exception exception) when (exception is WorldSaveException || exception is System.IO.IOException ||
                exception is UnauthorizedAccessException || exception is OverflowException) { Validation(exception.Message); }
            catch (Exception exception) { ReportException(exception); }
        }

        private void Validation(string message)
        {
            status = message;
            statusIsError = true;
            SetText("statusLabel", message);
            Element<Label>("statusLabel").AddToClassList("error");
            RefreshModalStatus();
        }

        private void ReportException(Exception exception)
        {
            status = "Action failed: " + exception.Message;
            statusIsError = true;
            var label = Root?.Q<Label>("statusLabel");
            if (label != null) { label.text = status; label.AddToClassList("error"); }
            if (Root != null) RefreshModalStatus();
            Debug.LogException(exception, this);
        }
    }
}
