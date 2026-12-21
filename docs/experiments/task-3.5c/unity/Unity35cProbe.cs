// Verification only. Copy into the Runtime folder of an isolated staging copy.
// The normal project and the normal build never compile or ship this component.
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using SaltAndLedger.UnityHost;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public sealed class Unity35cProbe : MonoBehaviour
{
    private ArchipelagoLabController controller;
    private VisualElement root;
    private string folder, label;
    private RenderTexture surface;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> concerns = new List<string>();
    private readonly List<string> errors = new List<string>();
    private readonly Dictionary<string, object> observed = new Dictionary<string, object>();
    private readonly List<object> results = new List<object>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartChecks()
    {
        if (!Debug.isDebugBuild) return;
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, "-check35c");
        if (i < 0 || i + 1 >= args.Length || FindAnyObjectByType<Unity35cProbe>()) return;
        var go = new GameObject("Standalone acceptance");
        DontDestroyOnLoad(go);
        go.AddComponent<Unity35cProbe>().folder = Path.GetFullPath(args[i + 1]);
    }

    private IEnumerator Start()
    {
        Directory.CreateDirectory(folder);
        Application.runInBackground = true;
        Application.logMessageReceived += (msg, stack, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                errors.Add(msg + "\n" + stack);
        };
        var anyFailure = false;
        foreach (ArchipelagoUiScale size in Enum.GetValues(typeof(ArchipelagoUiScale)))
        {
            label = Screen.width + "x" + Screen.height + "-" + size;
            if (results.Count != 0) yield return SceneManager.LoadSceneAsync("ArchipelagoLab", LoadSceneMode.Single);
            yield return null;
            yield return null;
            checks.Clear();
            observed.Clear();
            concerns.Clear();
            var stage = Run(size);
            string failure = null;
            while (true)
            {
                bool more;
                try { more = stage.MoveNext(); }
                catch (Exception ex) { failure = ex.ToString(); break; }
                if (!more) break;
                yield return stage.Current;
            }
            yield return null;
            if (failure != null || errors.Count > 0)
            {
                anyFailure = true;
                if (surface != null) Capture("failure");
                yield return null;
                yield return null;
            }
            results.Add(new {
                label, width = Screen.width, height = Screen.height,
                scale = size.ToString(), checks = checks.ToArray(), concerns = concerns.ToArray(),
                measurements = new Dictionary<string, object>(observed), errors = errors.ToArray(), failure
            });
            File.WriteAllText(Path.Combine(folder, "checks.json"), JsonConvert.SerializeObject(results, Formatting.Indented));
            errors.Clear();
            if (anyFailure && Array.IndexOf(Environment.GetCommandLineArgs(), "-stopOnFailure35c") >= 0) break;
        }
        yield return null;
        yield return null;
        Application.Quit(anyFailure ? 1 : 0);
    }

    private void Check(bool ok, string id)
    {
        if (!ok) throw new InvalidOperationException("Failed " + id);
        Debug.Log(label + " OK " + id);
        checks.Add(id);
    }

    // Hidden player windows can have a black or unavailable swap chain.
    // Read the real rendered UI Toolkit panel at the player's pixel dimensions.
    private void Capture(string page) => StartCoroutine(CapturePanel(
        Path.Combine(folder, label + "-" + page + ".png")));

    private IEnumerator CapturePanel(string file)
    {
        yield return null;
        var previous = RenderTexture.active;
        var pixels = new Texture2D(surface.width, surface.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = surface;
            pixels.ReadPixels(new Rect(0, 0, surface.width, surface.height), 0, 0, false);
            pixels.Apply(false);
            File.WriteAllBytes(file, pixels.EncodeToPNG());
            var data = pixels.GetPixels32();
            if (data.All(c => c.Equals(data[0]))) errors.Add("Blank capture " + Path.GetFileName(file));
        }
        finally
        {
            RenderTexture.active = previous;
            Destroy(pixels);
        }
    }
    private VisualElement El(string name) => root.Q(name) ?? throw new InvalidOperationException("Missing " + name);

    private void Press(string name) => Press(root.Q<Button>(name), name);
    private void Press(Button control, string name)
    {
        if (control == null || !control.enabledInHierarchy || control.ClassListContains("hidden"))
            throw new InvalidOperationException("Unavailable control " + name);
        using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = control; control.SendEvent(submit); }
    }

    private void Cancel()
    {
        var target = root.focusController.focusedElement as VisualElement ?? root;
        using (var cancel = NavigationCancelEvent.GetPooled()) { cancel.target = target; target.SendEvent(cancel); }
    }

    private void Layout(string page, params VisualElement[] controls)
    {
        var viewport = root.worldBound;
        for (var i = 0; i < controls.Length; i++)
        {
            var a = controls[i];
            var b = a.worldBound;
            if (float.IsNaN(b.width) || b.width <= 0 || b.height <= 0 || b.xMin < viewport.xMin - 1 ||
                b.xMax > viewport.xMax + 1 || b.yMin < viewport.yMin - 1 || b.yMax > viewport.yMax + 1)
                concerns.Add(page + " " + a.name + " outside viewport " + b);
            var picked = root.panel.Pick(b.center);
            if (a is Button && picked != a && (picked == null || !a.Contains(picked)))
                concerns.Add(page + " " + a.name + " centre covered by " + picked?.name);
            for (var j = 0; j < i; j++)
            {
                var other = controls[j].worldBound;
                if (Math.Min(b.xMax, other.xMax) - Math.Max(b.xMin, other.xMin) > 1 &&
                    Math.Min(b.yMax, other.yMax) - Math.Max(b.yMin, other.yMin) > 1)
                    concerns.Add(page + " " + a.name + " overlaps " + controls[j].name);
            }
        }
        Capture(page);
    }

    private IEnumerator Run(ArchipelagoUiScale scale)
    {
        controller = FindAnyObjectByType<ArchipelagoLabController>();
        root = controller.Root;
        if (surface == null)
        {
            surface = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            surface.Create();
        }
        var panelSettings = FindAnyObjectByType<UIDocument>().panelSettings;
        panelSettings.targetTexture = surface;
        panelSettings.clearColor = true;
        yield return null;
        // A unique store keeps these real slot callbacks away from personal saves.
        var dir = Path.Combine(folder, "slots-" + scale + "-" + Guid.NewGuid().ToString("N"));
        typeof(ArchipelagoLabController).GetField("saveStore", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(controller, new LocalRunSaveStore(dir));
        controller.TextScale.Apply(scale, false);
        yield return null;
        observed["unity"] = Application.unityVersion;
        observed["platform"] = Application.platform.ToString();
        observed["graphics"] = SystemInfo.graphicsDeviceType.ToString();
        Check(controller.Screen == ArchipelagoScreen.MainMenu, "main menu");
        Press("newRunButton");
        root.Q<TextField>("seedField").value = "42";
        root.Q<DropdownField>("charterPicker").value = RunScenario.GetCharter(RunScenario.IndustrialCharter).Name;
        root.Q<DropdownField>("challengePicker").value = "Unlimited sandbox";
        Press("startRunButton");
        yield return null;
        yield return null;
        var s = controller.Session;
        Check(s.Snapshot.Model == SettlementModel.C && s.Identity.ReplenishmentDays == 10, "new games use ten-day demand");
        Check(controller.Screen == ArchipelagoScreen.Gameplay && s.Snapshot.Day == 0 &&
            s.Snapshot.PrivateFacilities.ContainsKey(RunScenario.StarterBakery), "start Industrial Sandbox");
        var rate = s.Identity.LocalIncomeRate;
        var residents = s.Snapshot.Ports[s.Player.DockedPortId].City.Population;
        observed["dailyRate"] = rate;
        Check(rate == RunIdentity.DefaultLocalIncomeRate && s.Snapshot.Ports.Values.All(p => p.Flows.LocalIncome == 0),
            "default rate without an opening grant");
        var body = El("playButton").resolvedStyle.fontSize;
        observed["playFont"] = body;
        observed["panelWidth"] = root.worldBound.width;
        observed["panelHeight"] = root.worldBound.height;
        Check(controller.TextScale.Current == scale &&
            Math.Abs(body - new[] { 14f, 17f, 21f, 25f }[(int)scale]) < .1f, "computed text size");
        Layout("map", El("playButton"), El("nextDayButton"), El("menuButton"),
            El("modeEconomy"), El("approvedFleetAlert"), El("approvedGoalAlert"));
        foreach (var name in new[] { "approvedFleetAlert", "approvedGoalAlert" })
        {
            var card = El(name);
            var line = card.Q<Label>(className: "ux-copy");
            Check(line.worldBound.height >= line.resolvedStyle.fontSize &&
                line.worldBound.yMax <= card.worldBound.yMax + 1, name + " body visible");
        }
        yield return null;
        Press("nextDayButton");
        Press("menuButton");
        yield return null;
        Check(!s.IsPlaying && s.Snapshot.Day == 1, "day and pause");
        var saved = s.SaveText();
        Press("pauseSavesButton"); Press("saveSlot1");
        Check(!s.HasUnsavedChanges && File.Exists(Path.Combine(dir, "slot-1.json")), "save slot");
        Press("loadSlot1");
        Check(s.SaveText() == saved && !s.IsPlaying, "exact reload");
        var dock = s.Player.DockedPortId;
        Press("port_" + dock);
        Press("modeEconomy");
        var households = s.Snapshot.Ports[dock].City;
        var summary = root.Q<Label>("economyHouseholds");
        var income = s.Snapshot.Towns[dock].LocalIncome;
        observed["income"] = new { residents, income, households.LastWagesReceived, households.LastRetailSpend,
            households.HouseholdCash, summary = summary.text };
        Check(income == (long)rate * residents && s.Snapshot.Ports[dock].Flows.LocalIncome == income &&
            summary.text.Contains("Local income " + s.Coins(income)) &&
            summary.text.Contains("Earned wages " + s.Coins(households.LastWagesReceived)) &&
            summary.text.Contains("Spent " + s.Coins(households.LastRetailSpend)) &&
            summary.text.Contains("Savings " + s.Coins(households.HouseholdCash)) &&
            summary.text.Contains("Industrial employment"), "latest income, wages, outlay, savings and jobs match accounts");
        yield return null;
        yield return null;
        summary.GetFirstAncestorOfType<ScrollView>().ScrollTo(summary);
        yield return null;
        Layout("income", summary);
        yield return null;
        var employers = s.Snapshot.Ports[dock].Facilities.Select(f => f.Configuration.Instance.Id).ToArray();
        var cards = employers.Select(id => El("productionSignal_" + id)).ToArray();
        Check(cards.Length > 0 && cards.All(c => c.Query<Label>().ToList().Any(l => l.text.Contains("Last day · hired"))),
            "jobs shown beside public sites");
        var idle = employers.FirstOrDefault(id => s.Snapshot.Sites[id].BaseTicks == 0);
        if (idle != null)
        {
            var limit = s.Snapshot.Sites[idle].Limit;
            observed["inactive"] = new { idle, limit };
            Check(El("productionSignal_" + idle).Query<Label>().ToList().Any(l => l.text.Contains(limit)),
                "inactive public site explains why");
        }
        Press("economyDetailsButton");
        Check(root.Q<Label>("cityAccountTitle").text == "CIVIC FUND" &&
            root.Q<Label>("cityCashFlows").text.Contains(s.Coins(s.Snapshot.Ports[dock].City.LastWagesReceived)) &&
            root.Q<Label>("cityCashFlows").text.Contains(s.Coins(s.Snapshot.Ports[dock].City.LastRetailSpend)),
            "civic account distinct from household wages and purchases");
        Press("cityNeedsTab");
        yield return null;
        var everyday = s.Snapshot.Towns[dock].Baskets.Single(b => b.Category.ToString() == "Everyday");
        Check(controller.Screen == ArchipelagoScreen.CityEconomy && everyday.StockGap > 0 &&
            root.Q<Label>("cityNeedsDetail").text.Contains("Stock gap " + s.Coins(everyday.StockGap)) &&
            root.Q<Label>("cityNeedsDetail").text.Contains("unaffordable " + s.Coins(everyday.CashGap)) &&
            root.Q<Label>("cityNeedsDetail").text.Contains("Everyday"), "stock and affordability gaps are distinct");
        Check(root.Q<Label>("cityCoverageDetail").text.Contains("REFERENCE COVERAGE FOR PRICING"),
            "reference coverage distinct from baskets");
        Layout("needs", El("cityNeedsTab"), El("cityEconomyBackButton"));
        yield return null;
        Press("cityEconomyBackButton"); Press("modeMap");
        observed["household"] = s.Snapshot.Towns[dock].Baskets.Select(b =>
            new { basket = b.Category.ToString(), b.Basic, b.Floor, b.StockGap, b.CashGap, b.Paid }).ToArray();
        var frozen = s.Snapshot;
        Press("openTradeButton");
        yield return null;
        yield return null;
        var overlay = El("tradeBackdrop");
        var hit = root.panel.Pick(root.worldBound.center);
        Check(controller.TradeIsOpen && !s.IsPlaying && !El("nextDayButton").enabledInHierarchy &&
            (hit == overlay || overlay.Contains(hit)), "trade blocks map");
        var rows = El("tradeGoodsRows");
        var scroll = rows.GetFirstAncestorOfType<ScrollView>();
        Check(scroll != null && rows.childCount == 39, "39 goods");
        var first = rows.ElementAt(0);
        var last = rows.ElementAt(38);
        Layout("harbor", first.Q<Button>("leftArrow"), first.Q<Button>("good"), first.Q<Button>("rightArrow"), El("closeTradeButton"));
        yield return null;
        var seen = 0;
        foreach (var row in rows.Children().ToArray())
        {
            var button = row.Q<Button>("good");
            scroll.ScrollTo(button);
            yield return null;
            var picked = root.panel.Pick(button.worldBound.center);
            if (!scroll.contentViewport.worldBound.Contains(button.worldBound.center) ||
                picked != button && (picked == null || !button.Contains(picked)))
                concerns.Add("Harbor scroll " + row.name);
            Press(button, row.name);
            if (root.Q<DropdownField>("goodDropdown").value == row.Q<Label>("name").text) seen++;
        }
        observed["goodsSelected"] = seen;
        observed["scrollY"] = scroll.scrollOffset.y;
        Check(seen == 39 && scroll.scrollOffset.y > 0 && s.Snapshot == frozen, "scroll and select 39 goods passively");
        root.Q<Foldout>("approvedTradeDetails").value = false;
        scroll.ScrollTo(last);
        yield return null;
        yield return null;
        Layout("last", last.Q<Button>("leftArrow"), last.Q<Button>("good"), last.Q<Button>("rightArrow"));
        yield return null;
        Press("pairMarketWarehouse");
        var quantity = root.Q<TextField>("quantityField");
        quantity.Focus(); quantity.value = "0.8";
        yield return null;
        Check(overlay.Contains(root.focusController.focusedElement as VisualElement), "trade focus");
        Press(El("tradeGood_grain").Q<Button>("rightArrow"), "buy 0.8 Grain");
        var stock = s.Snapshot.GetFacilityStorage(RunScenario.StarterBakery).Inventory["grain"];
        var paid = frozen.Companies[s.Player.OwnerId].Cash - s.Player.Cash;
        observed["stockSubunits"] = stock;
        observed["purchaseCost"] = paid;
        var purchase = frozen.PreviewWarehouseTrade(s.Player.OwnerId, RunScenario.StarterBakery,
            new TradeCommand(TradeDirection.Buy, "grain", 8000));
        Check(stock == 8000 && paid > 0 && paid == purchase.TotalAmount, "paid fractional stock");
        Press("pairWarehouseShip");
        quantity.value = "1";
        Check(!El("tradeGood_grain").Q<Button>("rightArrow").enabledInHierarchy, "whole load blocked");
        Cancel();
        yield return null;
        Check(!controller.TradeIsOpen && controller.Screen == ArchipelagoScreen.Gameplay, "modal cancel");
        Cancel();
        yield return null;
        Check(controller.Screen == ArchipelagoScreen.Pause, "next cancel pauses");
        Cancel();
        yield return null;
        Press("openIndustryButton");
        yield return null;
        yield return null;
        var blocked = El("industryBuildRows").Query<Button>().ToList().First(b => b.name.StartsWith("construct_"));
        var bill = s.Snapshot.PreviewBill(s.Player.OwnerId, dock, blocked.name.Substring("construct_".Length));
        observed["kit"] = new { blocked.name, bill.Kit, bill.Cash, bill.Lines };
        observed["missingTools"] = bill.Lines.Single(l => l.Good == "tools").Missing;
        observed["buildRejection"] = blocked.text;
        Check(!bill.Available && !blocked.enabledInHierarchy && blocked.text.Contains("Missing"), "insufficient kit rejected");
        Layout("industry", El("closeIndustryButton"), El("industryFactoriesTab"), El("industryWarehouseTab"));
        yield return null;
        Press("closeIndustryButton");
        frozen = s.Snapshot;
        Press("routePlannerButton");
        Press("itineraryAddStop"); Press("routeOrdersButton"); Press("routeStopTab1");
        Press("itineraryQuantity1_grain_" + (int)CargoItineraryCommandKind.SellToMarket);
        var earlyOffer = root.Q<Label>("routeInlineValidation").text;
        observed["earlyOffer"] = earlyOffer;
        Check(earlyOffer.Contains("Buys now") && earlyOffer.Contains("Rivals") &&
            (earlyOffer.Contains("—") || earlyOffer.Contains("net ")),
            "route warns that demand can change before other stops are complete");
        Press("routeSaveOrder"); Press("routeStopTab0");
        Press("itineraryQuantity0_grain_" + (int)CargoItineraryCommandKind.LoadFromCompanyTownStock);
        var editor = El("routeInlineEditor");
        editor.Query<DropdownField>().ToList().Single(f => f.name.StartsWith("itineraryKind")).index =
            (int)CargoItineraryCommandKind.LoadWithMarketTopUp;
        editor.Query<TextField>().ToList().Single(f => f.name.StartsWith("itineraryMax")).value = "2";
        root.Q<Foldout>("routeTechnicalLimits").value = true;
        yield return null;
        yield return null;
        var quote = root.Q<Label>("routeCurrentQuote");
        observed["topUp"] = quote.text;
        Check(quote.text.Contains("owned") && quote.text.Contains("bought") && s.Snapshot == frozen, "paid top-up preview");
        quote.GetFirstAncestorOfType<ScrollView>().ScrollTo(quote);
        yield return null;
        Layout("route", El("routeWorkspaceTitle"), quote);
        yield return null;
        Press("routeSaveOrder");
        Press("routeReviewButton"); Press("itineraryApplyButton");
        Check(s.Player.Itinerary.Stops[0].Commands.Single().Kind == CargoItineraryCommandKind.LoadWithMarketTopUp,
            "applied top-up order");
        Press("routeStartButton"); Press("itineraryRunButton");
        observed["cargo"] = s.Player.Cargo["grain"];
        var topUpCost = frozen.Companies[s.Player.OwnerId].Cash - s.Player.Cash;
        observed["topUpCost"] = topUpCost;
        Check(s.Player.Cargo["grain"] == 20000 && topUpCost > 0, "whole cargo executed");
        // A genuine rival delivery. Follow an unedited Industrial world and inspect
        // the first seller whose cargo covers the previously open town need.
        controller.BeginRun(new RunIdentity(null, RunScenario.IndustrialCharter, seed: 42));
        RegionalTrade rival = null;
        var priorLimit = 0;
        for (var d = 0; d < 40 && rival == null; d++)
        {
            var step = s.NextDay();
            rival = step.Trades.FirstOrDefault(t => !step.After.Ships[t.ShipId].IsPlayer &&
                t.Trade.Direction == TradeDirection.Sell && t.Trade.Outcome == TradeOutcome.Traded &&
                (priorLimit = step.Before.PurchaseDemandAt(t.PortId, t.Trade.GoodId).WholeLimit) > 0 &&
                priorLimit <= t.Trade.ExecutedQuantity &&
                step.After.PurchaseDemandAt(t.PortId, t.Trade.GoodId).WholeLimit == 0);
            yield return null;
        }
        Check(rival != null, "rival supplied a whole open need");
        var rivalGood = rival.Trade.GoodId;
        controller.OpenTrade(rival.PortId); Press("pairMarketShip");
        var rivalRow = El("tradeGood_" + rivalGood);
        var rivalText = rivalRow.Q<Label>("townOffer").text;
        observed["rival"] = new { s.Snapshot.Day, rival.ShipId, rival.PortId, rivalGood, priorLimit,
            rival.Trade.ExecutedQuantity, rivalText };
        Check(rivalText.Contains("Buys now · 0") && rivalText.Contains("—") &&
            rivalRow.Q<Button>("leftArrow").text == "—" && !rivalText.Contains("net ") &&
            rivalRow.Q<Button>("good").tooltip.Contains("Theoretical marginal bid") &&
            rivalText.Contains(s.Snapshot.PurchaseDemandAt(rival.PortId, rivalGood).Reason),
            "rival saturation visible in Harbor");
        yield return null;
        scroll.ScrollTo(rivalRow);
        yield return null;
        Capture("rival");
        yield return null;
        Press("closeTradeButton");

        // Ordinary Sandbox starts. No grant, inventory or policy overrides.
        // Compare a single crate with a larger draft before committing cash.
        controller.BeginRun(new RunIdentity(null, RunScenario.MerchantCharter, seed: 42));
        dock = s.Player.DockedPortId;
        Check(dock == "town_001" && s.Snapshot.Ports[dock].Name == "Alderhaven", "Merchant 42 opening dock");
        for (var day = 0; day < 4; day++) { Press("nextDayButton"); yield return null; }
        controller.OpenTrade(dock); Press("pairMarketShip");
        var planks = El("tradeGood_planks");
        quantity.value = "1";
        Press(planks.Q<Button>("good"), "inspect Planks");
        root.Q<Foldout>("harborComparison").value = true;
        var target = "town_002";
        var rivalPort = "town_008";
        var comparison = El("compareTown_" + target);
        var single = s.Snapshot.QuoteSale(s.Player.OwnerId, target, "planks", 10000, true);
        var more = s.Snapshot.QuoteSale(s.Player.OwnerId, target, "planks", 20000, true);
        var cost = s.Snapshot.PreviewTrade(s.Player.Id, dock, new TradeCommand(TradeDirection.Buy, "planks", 10000)).TotalAmount;
        var bulk = s.Snapshot.PreviewTrade(s.Player.Id, dock, new TradeCommand(TradeDirection.Buy, "planks", 20000)).TotalAmount;
        var competing = s.Snapshot.QuoteSale(s.Player.OwnerId, rivalPort, "planks", 10000, true);
        Check(single.Net > cost && more.Net < bulk && comparison.Q<Label>("bid").text == s.Coins(single.Net) &&
            comparison.Q<Label>("cashTitle").text == "BUYS NOW", "one profitable Plank versus a losing two-crate quote");
        yield return null;
        yield return null;
        scroll.ScrollTo(comparison);
        yield return null;
        Layout("comparison", comparison);
        yield return null;
        root.Q<Foldout>("approvedTradeDetails").value = false;
        var openingCash = s.Player.Cash;
        Press(planks.Q<Button>("rightArrow"), "buy Plank for Brinehaven");
        Check(s.Player.Cash == openingCash - cost && s.Player.Cargo["planks"] == 10000, "paid Planks from Alderhaven");
        Press("closeTradeButton"); controller.OpenTrade(target);
        Check(!planks.Q<Button>("leftArrow").enabledInHierarchy && root.Q<Label>("tradeHeader").text.Contains("remote") &&
            planks.Q<Label>("townOffer").text.Contains("net " + s.Coins(single.Net)), "remote estimate does not sell cargo");
        Press("tradeSailButton");
        for (var day = 0; day < 4; day++) { Press("nextDayButton"); yield return null; }
        Check(s.Player.DockedPortId == target && s.Snapshot.Ports[target].Name == "Brinehaven", "Brinehaven D8 arrival");
        controller.OpenTrade(target); quantity.value = "1";
        var arrived = s.Snapshot.QuoteSale(s.Player.OwnerId, target, "planks", 10000, true);
        Press(planks.Q<Button>("leftArrow"), "sell Plank");
        Check(s.Player.Cash - openingCash == arrived.Net - cost && arrived.Net > cost && s.Player.Cargo["planks"] == 0,
            "profitable actual ship sale after fees");
        var returns = s.Snapshot.Ports[target].Inventory.Where(pair => pair.Value >= 10000)
            .Select(pair => new { good = pair.Key, net = s.Snapshot.QuoteSale(s.Player.OwnerId, dock, pair.Key, 10000, true).Net })
            .OrderBy(item => item.good, StringComparer.Ordinal).ToArray();
        observed["merchant42"] = new { dock, target, s.Snapshot.Day, cost, netAtDispatch = single.Net, bulk,
            bulkNet = more.Net, rivalPort, rivalNet = competing.Net,
            arrivalRivalNet = s.Snapshot.QuoteSale(s.Player.OwnerId, rivalPort, "planks", 10000, true).Net,
            arrived.Gross, arrived.Fee, arrived.Net, profit = s.Player.Cash - openingCash, returns };
        Press("closeTradeButton");

        controller.BeginRun(new RunIdentity(null, RunScenario.MerchantCharter, seed: 7));
        dock = s.Player.DockedPortId;
        target = "town_004";
        var potter = s.Snapshot.Ports[target].Facilities.Single(f => f.Configuration.Instance.RecipeId == "throw_pottery")
            .Configuration.Instance.Id;
        for (var day = 0; day < 2; day++) { Press("nextDayButton"); yield return null; }
        Check(dock == "town_002" && s.Snapshot.Ports[target].Name == "Dunhaven" && s.Snapshot.Sites[potter].Limit == "Input clay",
            "Merchant 7 sees Dunhaven Pottery awaiting Clay");
        openingCash = s.Player.Cash;
        controller.OpenTrade(dock); Press("pairMarketShip"); quantity.value = "3";
        Press(El("tradeGood_clay").Q<Button>("rightArrow"), "buy three Clay");
        cost = openingCash - s.Player.Cash;
        Press("closeTradeButton"); controller.OpenTrade(target); Press("tradeSailButton");
        for (var day = 0; day < 3; day++) { Press("nextDayButton"); yield return null; }
        Check(s.Player.DockedPortId == target && s.Player.Cargo["clay"] == 30000 &&
            s.Snapshot.Sites[potter].Hired == 0, "Clay arrives before Dunhaven resumes production");
        controller.OpenTrade(target); quantity.value = "3";
        var clayReceipt = s.Snapshot.QuoteSale(s.Player.OwnerId, target, "clay", 30000, true);
        Press(El("tradeGood_clay").Q<Button>("leftArrow"), "deliver Clay");
        Check(s.Player.Cargo["clay"] == 0 && s.Player.Cash - openingCash == clayReceipt.Net - cost,
            "Clay delivery at quoted proceeds");
        Press("closeTradeButton");
        Press("nextDayButton");
        var workshop = s.Snapshot.Sites[potter];
        var shelf = s.Snapshot.Ports[target];
        everyday = s.Snapshot.Towns[target].Baskets.Single(b => b.Category == "Everyday");
        Check(workshop.BaseTicks > 0 && workshop.Hired > 0 && workshop.Wage > 0 &&
            shelf.Inventory["pottery"] > 0 && everyday.Paid > 0, "Pottery resumes, employs workers and households buy Everyday");
        Press("nextDayButton");
        observed["merchant7"] = new { dock, target, cost, clayReceipt.Gross, clayReceipt.Fee, clayReceipt.Net,
            workshop.BaseTicks, workshop.Hired, workshop.Wage, clay = shelf.Inventory["clay"], logs = shelf.Inventory["logs"],
            pottery = shelf.Inventory["pottery"], everyday.Paid, nextDayLimit = s.Snapshot.Sites[potter].Limit };
        Check(s.Snapshot.Sites[potter].Limit == "Input clay", "one Clay shipment runs short again");

        controller.BeginRun(new RunIdentity(null, RunScenario.IndustrialCharter, seed: 42));
        dock = s.Player.DockedPortId;
        for (var day = 0; day < 3; day++) { Press("nextDayButton"); yield return null; }
        var bakery = RunScenario.StarterBakery;
        var stalled = s.Snapshot.Sites[bakery];
        Check(stalled.Limit == "Input flour" && stalled.BaseTicks == 0 && stalled.Wage > 0,
            "Industrial 42 Bakery pays while short of Flour on D3");
        openingCash = s.Player.Cash;
        controller.OpenTrade(dock); Press("pairMarketWarehouse"); quantity.value = "1";
        Press(El("tradeGood_flour").Q<Button>("rightArrow"), "buy Flour for Bakery");
        cost = openingCash - s.Player.Cash;
        Press("closeTradeButton"); Press("nextDayButton");
        var baked = s.Snapshot.Sites[bakery];
        var bread = s.Snapshot.GetFacilityStorage(bakery).Inventory["bread"];
        var breadOffer = s.Snapshot.QuoteSale(s.Player.OwnerId, dock, "bread", bread, false);
        observed["industrial42"] = new { dock, cost, idleWage = stalled.Wage, baked.BaseTicks,
            baked.Wage, bread, breadOffer.Accepted, breadOffer.Reason };
        Check(cost > 0 && baked.BaseTicks > 0 && bread == 30000 && breadOffer.Accepted == 0,
            "paid Flour restores Bread output but the local market is full");

        // Test a small-town order against the physical stock bought here.
        // Changes to the opening fixture never enter an ordinary player's save.
        var small = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        foreach (var idGood in new[] { "pottery", "silver" })
            small["startingInventories"][idGood] = new JObject { ["min"] = 4, ["max"] = 4 };
        small["population"] = new JObject { ["min"] = 40, ["max"] = 40 };
        var fixture = new RunIdentity(null, RunScenario.IndustrialCharter, seed: 42,
            generationConfiguration: WorldGenerationConfiguration.Parse(small.ToString()));
        controller.BeginRun(fixture);
        dock = s.Player.DockedPortId;
        controller.OpenTrade(dock); Press("pairMarketShip");
        var pottery = El("tradeGood_pottery");
        var left = pottery.Q<Button>("leftArrow");
        var right = pottery.Q<Button>("rightArrow");
        var depth = pottery.Q<Label>("townOffer");
        quantity.value = "4"; Press(right, "buy Pottery");
        var exact = s.Snapshot.QuoteSale(s.Player.OwnerId, dock, "pottery", 40000, true);
        observed["offer"] = new { exact.Gross, exact.Fee, exact.Net, exact.Accepted, depth.text };
        Check(exact.Accepted == 10000 && !left.enabledInHierarchy && depth.text.Contains("Try 1") &&
            depth.text.Contains(s.Coins(exact.Net)), "oversized manual order blocked with smaller net offer");
        yield return null;
        scroll.ScrollTo(pottery);
        yield return null;
        Layout("partial", left, right, depth);
        yield return null;
        Press("pairWarehouseShip"); quantity.value = "1";
        Press(left, "unload one");
        Press("pairMarketWarehouse"); quantity.value = "0.1";
        exact = s.Snapshot.QuoteSale(s.Player.OwnerId, dock, "pottery", 1000, false);
        var cash = s.Player.Cash;
        Check(depth.text.Contains("Buys now · 0.4444") && depth.text.Contains(s.Coins(exact.Net)), "fractional warehouse offer");
        Press(left, "warehouse sale");
        Check(s.Player.Cash == cash + exact.Net && s.Snapshot.GetFacilityStorage(RunScenario.StarterBakery).Inventory["pottery"] == 9000,
            "fractional warehouse settlement");
        Press("pairMarketShip"); quantity.value = "1";
        s.WarehouseTrade(RunScenario.StarterBakery, TradeDirection.Sell, "pottery", 100, s.Snapshot);
        frozen = s.Snapshot;
        Press(left, "stale proposal");
        Check(s.Snapshot == frozen && root.Q<Label>("tradeStatusLabel").text.Contains("stale"), "stale sale refused");
        quantity.value = "2"; quantity.value = "1";
        exact = frozen.QuoteSale(s.Player.OwnerId, dock, "pottery", 10000, true);
        cash = s.Player.Cash;
        Press(left, "sell one");
        Check(s.Player.Cash == cash + exact.Net && s.Player.Cargo["pottery"] == 20000, "dock sale at quoted net with residual cargo");
        var extra = s.Snapshot.PurchaseDemandAt(dock, "pottery");
        Check(extra.Household == 12388 && extra.Industry == 0 && extra.Stock == 11100 && extra.Remaining == 1288 &&
            depth.text.Contains("Buys now · 1"), "both floors unlock one finite discretionary residual");
        exact = s.Snapshot.QuoteSale(s.Player.OwnerId, dock, "pottery", 10000, true);
        cash = s.Player.Cash;
        Check(exact.Accepted == 10000 && depth.text.Contains(s.Coins(exact.Net)), "second whole crate has its own net offer");
        Press(left, "sell second");
        var filled = s.Snapshot.PurchaseDemandAt(dock, "pottery");
        observed["secondSale"] = new { extra, exact.Gross, exact.Fee, exact.Net, filled };
        Check(s.Player.Cash == cash + exact.Net && s.Player.Cargo["pottery"] == 10000 &&
            filled.Stock == 21100 && filled.Remaining == 0, "discretionary sale settles then saturates");
        Check(!left.enabledInHierarchy && depth.text.Contains("Buys now · 0") &&
            El("tradeGood_soap").Q<Label>("townOffer").text.Contains("Buys now · 0"), "last crate blocks competing substitute");
        yield return null;
        scroll.ScrollTo(pottery);
        yield return null;
        Layout("filled", left, right, depth);
        yield return null;
        Press("closeTradeButton");

        // Use the isolated C3 rate for the paid route and in-flight continuation.
        // The ordinary menu and all three preceding openings stay at the C0 fallback.
        controller.BeginRun(new RunIdentity(null, RunScenario.IndustrialCharter, seed: 42, localIncomeRate: 1600,
            generationConfiguration: fixture.GenerationConfiguration));
        controller.OpenTrade(dock); Press("pairMarketShip");
        quantity.value = "4"; Press(right, "buy Pottery for route");
        quantity.value = "1"; Press(El("tradeGood_silver").Q<Button>("rightArrow"), "buy Silver");
        Press("closeTradeButton");
        Press("modeFleet"); Press("fleetCompanyButton"); Press("developmentTab1");
        Check(!El("mintSilverButton").enabledInHierarchy, "remote Mint exchange blocked");
        Press("commissionMintButton");
        var mint = s.Snapshot.Economy.Configuration.MintPortId;
        Check(s.Snapshot.Economy.MintStatus == MintStatus.UnderConstruction, "commission Mint");
        Press("developmentBackButton"); Press("modeMap");
        s.ApplyItinerary(new CargoItineraryPolicy("qa_trade", new[] {
            new CargoItineraryStop(dock, new[] {
                new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "pottery", 40000) }),
            new CargoItineraryStop(mint, new[] {
                new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "pottery", 30000) })
        }));
        controller.OpenRoutePlanner(s.Player.Id);
        cash = s.Player.Cash;
        exact = s.Snapshot.QuoteSale(s.Player.OwnerId, dock, "pottery", 40000, true);
        Press("routeStartButton"); Press("itineraryRunButton");
        Check(s.Player.DestinationPortId == mint && s.Player.Cargo["pottery"] == 30000 &&
            s.Player.Cash == cash + exact.Net, "route sells one of four then sails with three");
        observed["routeNet"] = exact.Net;
        root.Q<Toggle>("itineraryManualToggle").value = true;
        Press("itineraryBackButton"); Press("modeMap");
        Press("nextDayButton");
        var credit = s.Snapshot.Ports[dock].Flows.LocalIncome;
        Press("port_" + dock);
        Press("modeEconomy");
        var trialIncome = root.Q<Label>("economyHouseholds");
        observed["trialIncome"] = new { s.Identity.LocalIncomeRate, credit, displayed = trialIncome.text };
        Check(credit == 64000 && s.Player.Itinerary != null && s.Player.DestinationPortId == mint &&
            trialIncome.text.Contains("Local income 6.4"), "C3 accrued income after paid trade with itinerary in flight");
        yield return null;
        yield return null;
        trialIncome.GetFirstAncestorOfType<ScrollView>().ScrollTo(trialIncome);
        yield return null;
        Layout("trial-income", trialIncome);
        yield return null;
        Press("modeMap");
        saved = s.SaveText();
        Press("menuButton"); Press("pauseSavesButton"); Press("saveSlot2"); Press("loadSlot2");
        Check(s.SaveText() == saved && !s.Player.AutomationEnabled && s.Identity.LocalIncomeRate == 1600 &&
            s.Snapshot.Ports[dock].Flows.LocalIncome == credit, "route, voyage and income reload exactly");
        for (var day = 0; day < 40 && (s.Player.DockedPortId != mint || day < 4); day++)
        {
            Press("nextDayButton");
            yield return null;
        }
        Check(s.Player.DockedPortId == mint && s.Player.Cargo["silver"] == 10000 &&
            s.Player.Cargo["pottery"] == 30000, "continued voyage retains unsold load and Silver");
        Press("modeFleet"); Press("fleetCompanyButton"); Press("developmentTab1");
        cash = s.Player.Cash;
        var treasury = s.Snapshot.Economy.TreasuryCash;
        Press("mintSilverButton");
        observed["mint"] = new { s.Snapshot.Economy.MintedCurrency, s.Snapshot.Day, mint };
        Check(s.Player.Cash == cash + 950000 && s.Snapshot.Economy.TreasuryCash == treasury + 250000 &&
            s.Player.Cargo["silver"] == 0 && !El("mintSilverButton").enabledInHierarchy &&
            root.Q<Label>("mintSummary").text.Contains("95"), "limited Silver exchange pays both recipients once");
        yield return null;
        Capture("mint");
        yield return null;
        Press("developmentBackButton"); Press("modeMap");
        // Separate explicit stocked case. Use ordinary paid construction, then
        // change one real owned Tailor. No fixture inventory enters a normal run.
        var settings = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        foreach (var good in new[] { "tools", "bricks", "planks" })
            settings["startingInventories"][good] = new JObject { ["min"] = 20, ["max"] = 20 };
        controller.BeginRun(new RunIdentity(null, RunScenario.MerchantCharter, seed: 42,
            generationConfiguration: WorldGenerationConfiguration.Parse(settings.ToString())));
        var bp = s.Snapshot.IndustryBlueprints.Values.Single(b => b.BuildingId == "tailor");
        Press("port_" + bp.EligiblePortIds[0]);
        Press("openIndustryButton");
        Press("construct_" + bp.Id);
        yield return null;
        yield return null;
        var id = s.Snapshot.PrivateFacilities.Values.Single(f => f.OwnerId == s.Player.OwnerId).Id;
        var mode = El("dailyMode");
        mode.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(mode);
        yield return null;
        Check(root.Q<Label>("factoryRecipeRateState").text == "DAILY RATE", "daily rate identified");
        Layout("tailor", mode, El("closeIndustryButton"));
        yield return null;
        Press("dailyMode");
        var pending = s.Snapshot.Sites[id].NextMode;
        observed["modeBefore"] = s.Snapshot.Sites[id].Mode;
        observed["modePending"] = pending;
        Check(pending != null && pending != s.Snapshot.Sites[id].Mode && s.Snapshot.Day == 0, "queued recipe");
        Press("closeIndustryButton"); Press("nextDayButton");
        observed["modeAfter"] = s.Snapshot.Sites[id].Mode;
        Check(s.Snapshot.Sites[id].Mode == pending && s.Snapshot.Sites[id].NextMode == null && s.Snapshot.Day == 1,
            "next-day switch");
    }
}
#endif