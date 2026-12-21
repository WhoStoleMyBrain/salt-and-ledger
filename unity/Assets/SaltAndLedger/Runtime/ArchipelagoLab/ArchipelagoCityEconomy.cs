using System;
using System.Linq;
using SaltAndLedger.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace SaltAndLedger.UnityHost
{
    public sealed partial class ArchipelagoLabController
    {
        private int contextTab;
        private ArchipelagoScreen cityReturnScreen;

        private void BuildCityEconomy()
        {
            var context = Element<ScrollView>("contextScroll");
            var shell = new VisualElement { name = "contextShell" };
            shell.AddToClassList("context-panel");
            shell.AddToClassList("context-shell");
            context.parent.Insert(context.parent.IndexOf(context), shell);
            shell.Add(Element<Label>("selectionTitle"));
            shell.Add(Element<Label>("selectionSubtitle"));
            var tabs = Panel(shell, "contextTabs", "row context-tabs");
            Button(tabs, "contextOverviewTab", "Overview", () => SelectContextTab(0));
            Button(tabs, "contextMarketTab", "Market", () => SelectContextTab(1));
            Button(tabs, "contextControlsTab", "Controls", () => SelectContextTab(2));
            context.RemoveFromClassList("context-panel");
            context.AddToClassList("context-body");
            shell.Add(context);
            var overview = Panel(context, "contextOverview", "context-overview");
            var city = Panel(overview, "cityPrimary", "");
            Text(city, "cityVitalsLabel", "", "city-vitals");
            Text(city, "cityFundsLabel", "", "city-funds");
            Text(city, "cityFoodLabel", "", "city-need");
            Text(city, "cityReasonLabel", "", "compact");
            Text(city, "cityProductionSummary", "", "compact");
            overview.Add(Element<VisualElement>("shipContext"));
            overview.Add(Element<Label>("dockedLabel"));
            overview.Add(Element<VisualElement>("voyageBar"));
            var controls = Panel(context, "contextControls", "hidden");
            foreach (var name in new[] { "activityFoldout", "latestEventLabel", "mapHelpFoldout",
                "runIdentityFoldout", "routePlannerButton", "gameHelpButton" })
                controls.Add(Element<VisualElement>(name));
            var actions = Root.Q(className: "context-actions");
            shell.Add(actions);
            Button(shell, "cityEconomyButton", "Economy", () => SwitchCommandMode(CommandMode.Economy));

            var screen = CreateScreen(ArchipelagoScreen.CityEconomy, "City economy",
                "Committed town accounts, paid needs and productive opportunities. Inspecting this screen spends no day.");
            Text(screen, "cityEconomyTitle", "", "run-objective");
            var cityTabs = Panel(screen, null, "row city-tabs");
            Button(cityTabs, "cityOverviewTab", "People & money", () => SelectCityTab(0));
            Button(cityTabs, "cityNeedsTab", "Needs & coverage", () => SelectCityTab(1));
            Button(cityTabs, "cityIndustryTab", "Industry & trade", () => SelectCityTab(2));
            var scroll = new ScrollView { name = "cityEconomyScroll" };
            scroll.AddToClassList("run-content-scroll");
            screen.Add(scroll);
            var people = Panel(scroll, "cityPeoplePage", "");
            Text(people, "cityPopulationDetail", "", "run-objective");
            Text(people, "cityProsperityDetail", "", "run-copy");
            var accounts = Panel(people, null, "run-columns");
            var market = Panel(accounts, null, "run-column run-card");
            Text(market, "cityAccountTitle", "", "run-eyebrow");
            Text(market, "cityMarketAccount", "", "run-objective");
            Text(market, "cityAccountPurpose", "", "run-copy");
            var households = Panel(accounts, null, "run-column run-card");
            Text(households, null, "HOUSEHOLDS", "run-eyebrow");
            Text(households, "cityHouseholdAccount", "", "run-objective");
            Text(households, null, "Hired workers earn wages even when output is blocked. Households buy Food and Everyday basics before extras. These funds cannot directly pay a merchant's sale to the market.", "run-copy");
            Text(people, "cityCashFlows", "", "run-copy");
            Text(people, "cityCirculationDetail", "", "run-copy");
            Text(people, "cityAccountExplanation", "", "run-footnote");
            var needs = Panel(scroll, "cityNeedsPage", "hidden");
            Text(needs, "cityNeedsDetail", "", "run-copy");
            Text(needs, "cityCoverageDetail", "", "run-copy");
            Text(needs, "cityPricingDetail", "", "run-footnote");
            var industry = Panel(scroll, "cityIndustryPage", "hidden");
            industry.Add(Element<Label>("economySummaryLabel"));
            Text(industry, "cityCapabilities", "", "run-copy");
            Text(industry, "cityIndustriesDetail", "", "run-copy");
            Text(industry, "cityPrivateDetail", "", "run-copy");
            Text(industry, "cityTradeConstraints", "", "run-copy");
            industry.Add(Element<Foldout>("economyFoldout"));
            industry.Add(Element<Foldout>("pricingFoldout"));
            var footer = Panel(screen, null, "row run-actions");
            Button(footer, "cityEconomyBackButton", "Back", () => ShowScreen(cityReturnScreen));
            Button(footer, "cityEconomyHelpButton", "City economy help", OpenCityEconomyHelp);
            SelectCityTab(0);
            SelectContextTab(0);
        }

        private void OpenCityEconomyHelp()
        {
            var category = Element<DropdownField>("encyclopediaCategory");
            category.SetValueWithoutNotify(category.choices[0]);
            Element<TextField>("encyclopediaSearch").SetValueWithoutNotify("");
            OpenSecondary(ArchipelagoScreen.Encyclopedia);
            if (encyclopedia != null) SelectReference("help_city_accounts", false);
        }

        private void SelectContextTab(int tab)
        {
            contextTab = tab;
            RefreshContextLayout();
            Element<ScrollView>("contextScroll").scrollOffset = Vector2.zero;
        }

        private void RefreshContextLayout()
        {
            if (Root.Q("contextOverview") == null) return;
            Element<VisualElement>("contextOverview").EnableInClassList("hidden", contextTab != 0);
            Element<VisualElement>("portContext").EnableInClassList("hidden", contextTab != 1);
            Element<VisualElement>("contextControls").EnableInClassList("hidden", contextTab != 2);
            Element<VisualElement>("cityPrimary").EnableInClassList("hidden", Session.SelectedShipId != null);
            for (var index = 0; index < 3; index++)
                Element<Button>(new[] { "contextOverviewTab", "contextMarketTab", "contextControlsTab" }[index])
                    .EnableInClassList("selected-tab", index == contextTab);
            Element<Button>("cityEconomyButton").text = "Economy";
        }

        private void SelectCityTab(int tab)
        {
            for (var index = 0; index < 3; index++)
            {
                Element<VisualElement>(new[] { "cityPeoplePage", "cityNeedsPage", "cityIndustryPage" }[index])
                    .EnableInClassList("hidden", tab != index);
                Element<Button>(new[] { "cityOverviewTab", "cityNeedsTab", "cityIndustryTab" }[index])
                    .EnableInClassList("selected-tab", tab == index);
            }
            Element<ScrollView>("cityEconomyScroll").scrollOffset = Vector2.zero;
        }

        private bool UsesLocalDemand => Session.Snapshot.Model == SettlementModel.C;
        private string TownAccount => UsesLocalDemand ? "Civic fund" : "Market cash";

        private string LastSiteWork(string facilityId)
        {
            if (!Session.Snapshot.Sites.TryGetValue(facilityId, out var day)) return "";
            return "\nLast day · hired " + (day.Hired / 1000000m).ToString("0.######") +
                " of " + (day.Requested / 1000000m).ToString("0.######") + " jobs · paid " + Money(day.Wage) +
                " · work " + (day.BaseTicks / 10000m).ToString("0.####") + "%" +
                (day.Limit == "None" ? "" : " · " + day.Limit);
        }

        private void RefreshCityEconomy()
        {
            if (Root.Q("cityEconomyTitle") == null) return;
            var snapshot = Session.Snapshot;
            var port = snapshot.Ports[Session.SelectedPortId];
            var city = port.City;
            RefreshCityCirculation(port);
            var eligible = snapshot.IndustryBlueprints.Values.Where(b => b.EligiblePortIds.Contains(port.Id))
                .OrderBy(b => b.Id, StringComparer.Ordinal).ToArray();
            var missing = snapshot.IndustryBlueprints.Values.Where(b => !b.EligiblePortIds.Contains(port.Id))
                .OrderBy(b => b.Id, StringComparer.Ordinal).ToArray();
            var producers = port.Facilities.Select(f => Session.Content.GetBuilding(f.Configuration.Instance.BuildingId).Name).ToArray();
            var privateSites = snapshot.PrivateFacilities.Values.Where(f => f.PortId == port.Id).ToArray();
            var publicGoods = port.Facilities.SelectMany(f => Session.Content.GetRecipe(f.Configuration.Instance.RecipeId).Outputs)
                .Select(q => q.GoodId).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();
            SetText("cityEconomyTitle", port.Name + " · day " + snapshot.Day + " · " + port.Role);
            SetText("cityProductionSummary", "Public: " + (producers.Length == 0 ? "none" : string.Join(", ", producers)));
            SetText("cityCapabilities", "PUBLIC PRODUCTION NOW\n" + (producers.Length == 0 ? "None" : string.Join(", ", producers)) +
                "\nProduces: " + (publicGoods.Length == 0 ? "nothing locally" : string.Join(", ", publicGoods.Select(id => Session.Content.GetGood(id).Name))) +
                "\n\nPRIVATE CONSTRUCTION ELIGIBLE\n" + (eligible.Length == 0 ? "None" : string.Join(", ", eligible.Select(b => Session.Content.GetBuilding(b.BuildingId).Name))) +
                "\n\nNOT ELIGIBLE HERE\n" + (missing.Length == 0 ? "All configured blueprints are available." : string.Join(", ", missing.Select(b => Session.Content.GetBuilding(b.BuildingId).Name))) +
                "\nEligibility is enforced by the simulation. Missing capability never prevents ordinary trade or supplies free inputs.");
            SetText("cityIndustriesDetail", "PUBLIC EMPLOYERS\n" + (port.Facilities.Count == 0 ? "None" : string.Join("\n\n", port.Facilities.Select(f =>
                Session.Content.GetBuilding(f.Configuration.Instance.BuildingId).Name + " · wage " + Money(f.Configuration.WagePerBatch) +
                " per full day; last attempt: " + ArchipelagoLabSession.FacilityStatus(f.LastOutcome) +
                "\nNext opportunity day " + f.NextDueDay + ". " + PublicInputStatus(port, f) + LastSiteWork(f.Configuration.Instance.Id)))));
            SetText("cityPrivateDetail", "PRIVATE EMPLOYERS\n" + (privateSites.Length == 0 ? "None" : string.Join("\n\n", privateSites.Select(f =>
                Session.Content.GetBuilding(f.Blueprint.BuildingId).Name + " · owner " + f.OwnerId +
                " · wage " + Money(f.Blueprint.WagePerBatch) + " per full day · paid " + Money(f.WagesPaid) +
                "\n" + IndustryStatus(f)))));
            SetText("cityTradeConstraints", "IMPORT DEPENDENCIES\n" + string.Join("\n", goodIds.Where(id => !publicGoods.Contains(id)).Select(id =>
                Session.Content.GetGood(id).Name + ": public stock " + Q(port.Inventory[id]) + "; no existing public producer.")) +
                (UsesLocalDemand ? "\n\nInspect Harbor for what the town will buy now. Another merchant may supply a substitute before you arrive." :
                    "\n\nMarket cash " + Money(port.MarketCash) + " must cover the full bill for each sale.") +
                " Shipping requires the real dock, cargo and voyage.");
            snapshot.Towns.TryGetValue(port.Id, out var work);
            var direction = city.PopulationDelta > 0 ? "growing" : city.PopulationDelta < 0 ? "declining" : "stable";
            SetText("cityVitalsLabel", "Population " + city.Population + " · " + direction + "\nProsperity " + city.Prosperity + " / 100");
            SetText("cityFundsLabel", TownAccount + "  " + Money(port.MarketCash) + "\nHousehold cash  " + Money(city.HouseholdCash));
            SetText("cityFoodLabel", work == null ? "Awaiting first purchases" :
                "Food " + work.Baskets[0].Coverage.ToString("P0") + " / Everyday " + work.Baskets[1].Coverage.ToString("P0"));
            SetText("cityReasonLabel", work == null ? "Opening wealth" :
                IndustrialEmployment(work) + " · local wage factor " + (work.Factor / 1000000m).ToString("0.###"));
            SetText("cityPopulationDetail", "Population " + city.Population + " · " + direction +
                "\nStarted with " + city.InitialPopulation + "; latest review change " + Signed(city.PopulationDelta) + " on day " + city.LastDemographicDay + ".");
            SetText("cityProsperityDetail", "Prosperity " + city.Prosperity + " / 100" +
                (work == null ? "" : "\nWealth " + (work.Wealth / 1000m) + " / 5. History " + work.Window.Count +
                " days.\nVacant jobs " + ((work.Funded - work.Hired) / 1000000m).ToString("0.##") +
                " / unfunded " + ((work.Requested - work.Funded) / 1000000m).ToString("0.##") +
                "\nDiscretionary purchasing power " + Money(work.ExtraPool) + " coins."));
            SetText("cityAccountTitle", UsesLocalDemand ? "CIVIC FUND" : "PUBLIC MARKET");
            SetText("cityAccountPurpose", UsesLocalDemand ?
                "This fund can help residents buy available food. Merchant sales depend on useful demand and storage. Public sites hire for feasible work with a local or export use." :
                "The market pays for accepted cargo and public wages from this balance.");
            SetText("cityMarketAccount", Money(port.MarketCash) + " cash");
            SetText("cityHouseholdAccount", Money(city.HouseholdCash) + " cash");
            SetText("cityCashFlows", HouseholdSummary(port) +
                (UsesLocalDemand ? "\nDaily local income per resident " + Money(snapshot.RunIdentity.LocalIncomeRate) +
                    " · total received " + Money(port.Flows.LocalIncome) : "") +
                "\nTotal wages " + Money(city.TotalWagesReceived) + " · total spending " + Money(city.TotalRetailSpend) +
                "\nPrivate employers pay from company cash. " +
                (UsesLocalDemand ? "Local income adds no jobs. Public work pays residents independently of the civic fund." :
                    "The market pays public wages and collects retail payments."));
            SetText("cityNeedsDetail", work == null ? "Awaiting first settlement." :
                "SATISFACTION AT REFERENCE PRICES\n" + string.Join("\n\n", work.Baskets.Select(b =>
                    b.Category + " / basic " + Money(b.Basic) + " of " + Money(b.Floor) +
                    (b.Covered ? " covered" : " short") + "\nTotal " + Money(b.Met) + " of " + Money(b.Target) +
                    " / paid " + Money(b.Paid) + " coins\nStock gap " + Money(b.StockGap) +
                    " · unaffordable " + Money(b.CashGap) + " · extra budget " + Money(b.Allocation))) +
                "\nStock gap means missing goods. Unaffordable goods were on the shelf but beyond the available budget.");
            SetText("cityCoverageDetail", "REFERENCE COVERAGE FOR PRICING\n" + string.Join("\n", goodIds.Select(id =>
            {
                var coverage = LivingCityPricing.HouseholdCoverageDays(port.Configuration, city, id, port.Inventory[id]);
                return Session.Content.GetGood(id).Name + ": " + (coverage.HasValue ? coverage.Value + " whole days at reference demand" : "no active reference demand");
            })) + "\nReference coverage divides current stock by mean scheduled demand. Actual household baskets, purchases and deliveries can differ. Industrial inputs and municipal use are shown separately.");
            SetText("cityPricingDetail", "Pricing experiment: " + port.Configuration.Settlement.PricingMode +
                ". Quotes, supply and actual purchasing power are separate. Prosperity is not a global price multiplier." +
                (snapshot.Circulation != null && port.Configuration.Settlement.PricingMode == LivingPricingMode.Coverage
                    ? " Luxury pricing retains at least half the authored stock target, even while demand is suspended. This does not enable purchases or grant stock." : ""));
        }

        private static string IndustrialEmployment(TownDay work) =>
            "Industrial employment " + (work.Hired / 1000000m).ToString("0.##") + " / " + work.Workers;

        private string HouseholdSummary(RegionalPortSnapshot port)
        {
            var city = port.City;
            var day = Session.Snapshot.Day;
            Session.Snapshot.Towns.TryGetValue(port.Id, out var work);
            return (day == 0 ? "Awaiting first settlement" : "Households D" + day) +
                (UsesLocalDemand ? " · Local income " + Money(work?.LocalIncome ?? 0) : "") +
                " · Earned wages " + Money(city.LastWagesReceived) + "\nSpent " + Money(city.LastRetailSpend) +
                " · Savings " + Money(city.HouseholdCash) + (work == null ? "" : " · " + IndustrialEmployment(work));
        }

        private void RefreshCityCirculation(RegionalPortSnapshot port)
        {
            var circulation = Session.Snapshot.Circulation;
            SetText("cityAccountExplanation", UsesLocalDemand ?
                "Food relief requires real stock. Residents buy Food and Everyday basics before spending on extras." : circulation == null
                ? "Historical rules: no municipal levy, food relief or port service fees. Household purchases fund the market only when funded residents buy real stock."
                : "Fees and municipal reviews transfer existing money. Food relief requires actual food stock; a levy protects twice the next food cost and funds currently feasible public employment. Missing inputs or transport can still stop recovery.");
            if (circulation == null)
            {
                SetText("cityCirculationDetail", "");
                return;
            }
            var fiscal = circulation.Towns[port.Id];
            SetText("cityCirculationDetail", "LOCAL SERVICES" +
                "\nService fees received · " + TownAccount + " " + Money(circulation.MarketFeesReceived(port.Id)) +
                " · local workers " + Money(circulation.HouseholdFeesReceived(port.Id)) +
                (UsesLocalDemand ? "\nFood relief to households " : "\nHousehold levy to market " + Money(fiscal.TotalLevy) + " · food relief to households ") + Money(fiscal.TotalRelief) +
                "\nLast review day " + fiscal.LastReviewDay + " · " + (UsesLocalDemand && fiscal.LastReason == MunicipalReviewReason.NoProductivePayroll ? "no food relief due" : MunicipalReason(fiscal.LastReason)) +
                "\nRecorded food reserve " + Money(fiscal.FoodReserve) + (UsesLocalDemand ? "" : " · productive payroll reserve " + Money(fiscal.PayrollReserve)) +
                "\nNext review day " + fiscal.NextReviewDay + ". At most 12 coins and 10% of eligible surplus; one direction per four-day review. Reserves describe that review, not a live promise.");
        }

        private static string MunicipalReason(MunicipalReviewReason reason)
        {
            switch (reason)
            {
                case MunicipalReviewReason.AwaitingReview: return "awaiting the first budget review";
                case MunicipalReviewReason.Disabled: return "municipal mechanism disabled in this diagnostic";
                case MunicipalReviewReason.PayrollLevy: return "household surplus funded due public payroll";
                case MunicipalReviewReason.FoodRelief: return "municipal surplus funded food affordability";
                case MunicipalReviewReason.NoProductivePayroll: return "no eligible productive payroll deficit";
                case MunicipalReviewReason.HouseholdFoodReserveProtected: return "household food reserve protected";
                case MunicipalReviewReason.MunicipalPayrollReserveProtected: return "public payroll reserve protected";
                case MunicipalReviewReason.NoFoodStock: return "no food available; moving cash cannot supply it";
                default: return "accounts meet the review's protected needs";
            }
        }

        private string PublicInputStatus(RegionalPortSnapshot port, ScheduledFacilitySnapshot facility)
        {
            var recipe = Session.Content.GetRecipe(facility.Configuration.Instance.RecipeId);
            if (recipe.Inputs.Count == 0) return "Natural extraction; no traded inputs.";
            return string.Join("; ", recipe.Inputs.Select(q => Session.Content.GetGood(q.GoodId).Name + " " + Q(port.Inventory[q.GoodId]) + "/" + Q(q.Units(Session.Snapshot.QuantityScale)) +
                (port.Inventory[q.GoodId] < q.Units(Session.Snapshot.QuantityScale) ? " missing input" : " in stock")));
        }

        private static string NeedKind(ConsumptionKind kind)
        {
            switch (kind)
            {
                case ConsumptionKind.Essential: return "Essential household purchase";
                case ConsumptionKind.Luxury: return "Durable household purchase";
                case ConsumptionKind.Municipal: return "Municipal own-use; no self-payment";
                default: return "Historical physical consumption";
            }
        }
    }
}
