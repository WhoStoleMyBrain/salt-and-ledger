// Verification only. Copy into the Runtime folder of an isolated staging copy.
// The normal project and the normal build never compile or ship this component.
#if UNITY_STANDALONE_WIN && DEVELOPMENT_BUILD && !UNITY_EDITOR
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

public sealed class Unity35aProbe : MonoBehaviour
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
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, "-check35a");
        if (i < 0 || i + 1 >= args.Length || FindAnyObjectByType<Unity35aProbe>()) return;
        var go = new GameObject("Standalone acceptance");
        DontDestroyOnLoad(go);
        go.AddComponent<Unity35aProbe>().folder = Path.GetFullPath(args[i + 1]);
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
            if (anyFailure && Array.IndexOf(Environment.GetCommandLineArgs(), "-stopOnFailure35a") >= 0) break;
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
        Check(controller.Screen == ArchipelagoScreen.Gameplay && s.Snapshot.Day == 0 &&
            s.Snapshot.PrivateFacilities.ContainsKey(RunScenario.StarterBakery), "start Industrial Sandbox");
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
        Press("modeEconomy"); Press("economyDetailsButton"); Press("cityNeedsTab");
        yield return null;
        var everyday = s.Snapshot.Towns[dock].Baskets.Single(b => b.Category.ToString() == "Everyday");
        Check(controller.Screen == ArchipelagoScreen.CityEconomy && everyday.StockGap > 0 &&
            root.Q<Label>("cityNeedsDetail").text.Contains("Stock gap " + s.Coins(everyday.StockGap)) &&
            root.Q<Label>("cityNeedsDetail").text.Contains("Everyday"), "household gaps");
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