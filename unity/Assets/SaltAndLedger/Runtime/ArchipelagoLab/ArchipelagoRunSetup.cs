using System;
using System.Globalization;
using System.IO;
using System.Linq;
using SaltAndLedger.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace SaltAndLedger.UnityHost
{
    public sealed partial class ArchipelagoLabController
    {
        private RunIdentity setupIdentity;
        private WorldGenerationConfiguration defaultGenerationConfiguration;
        private WorldGenerationConfiguration setupConfiguration;
        private string setupConfigurationError;
        private string setupConfigurationSource = "bundled default";
        public string GenerationConfigurationPath => Path.Combine(Application.persistentDataPath, "world-generation.json");
        public RunIdentity SetupIdentity => setupIdentity;

        private void BuildRunSetup()
        {
            var screen = CreateScreen(ArchipelagoScreen.Setup, "Chart your course",
                "Choose your company, inspect the map, then begin.");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "setupScroll" };
            scroll.AddToClassList("run-content-scroll");
            screen.Add(scroll);
            var worldRow = Panel(scroll, null, "run-columns");
            var world = Panel(worldRow, null, "run-column run-card");
            Text(world, null, "YOUR WORLD", "run-eyebrow");
            Text(world, "setupModeHeadline", "PROCEDURAL ARCHIPELAGO · Shared company stock", "run-objective");
            var seed = new TextField("Seed") { name = "seedField", value = "42" };
            world.Add(seed);
            var seedActions = Panel(world, null, "row run-actions");
            Button(seedActions, "randomizeSeedButton", "Randomize seed", RandomizeSetupSeed);
            Button(seedActions, "copySeedButton", "Copy seed", () => CopySeed(setupIdentity));
            Text(world, "seedValidation", "", "run-copy error");
            var difficulty = new DropdownField("Difficulty", new System.Collections.Generic.List<string>
                { "Ascension 0: Normal", "Ascension 1: Slow Foundations" }, 0) { name = "difficultyPicker" };
            world.Add(difficulty);
            var rules = new Foldout { name = "setupRulesFoldout", text = "Construction and economy details", value = false };
            world.Add(rules);
            Text(rules, "setupDifficulty", "", "run-copy");
            var pricing = new DropdownField("Pricing", new System.Collections.Generic.List<string>
                { "Stock-sensitive baseline", "Coverage target hypothesis" }, 0) { name = "livingPricingPicker" };
            world.Add(pricing);
            Text(rules, "setupEconomyDescription", "", "run-footnote");
            Text(rules, "setupConfigurationSource", "", "run-footnote");
            Button(rules, "reloadGenerationConfiguration", "Reload world configuration", () =>
            { ReloadGenerationConfiguration(); RefreshSetup(); });
            seed.tooltip = "Signed 32-bit integer; optional + or − and ASCII digits, no spaces.";
            var preview = Panel(worldRow, null, "run-column run-card");
            Text(preview, null, "GEOGRAPHY PREVIEW", "run-eyebrow");
            Text(preview, "setupWorldIdentity", "", "run-objective");
            Button(preview, "previewWorldButton", "Explore full map", OpenCommissionMap, "primary");
            Text(preview, null, "Towns · stock · needs · eligible industries", "run-copy");
            var distances = new Foldout { name = "setupDistances", text = "Coordinates and exact sea distances", value = false };
            preview.Add(distances);
            Text(distances, "setupCoordinates", "", "run-copy");
            Text(distances, "setupRoutes", "", "run-copy");
            var cities = new Foldout { name = "setupCities", text = "All city economies", value = false };
            cities.AddToClassList("run-card"); scroll.Add(cities);
            Text(cities, null, "KNOWN CITY ECONOMIES", "run-eyebrow");
            Text(cities, "setupRecoveryTown", "", "run-objective");
            Panel(cities, "setupCityCards", "setup-city-cards");
            var columns = Panel(scroll, null, "run-columns");
            var objective = Panel(columns, null, "run-column run-card");
            Text(objective, null, "YOUR OBJECTIVE", "run-eyebrow");
            var challenges = new DropdownField { name = "challengePicker",
                choices = new[] { "Unlimited sandbox" }.Concat(RunScenario.Challenges.Select(c => c.Name)).ToList() };
            objective.Add(challenges);
            challenges.SetValueWithoutNotify(challenges.choices[1]);
            Text(objective, "setupObjective", "", "run-objective");
            Text(objective, "setupDeadline", "", "run-copy");
            var objectiveDetails = new Foldout { name = "setupObjectiveDetails", text = "Victory rules", value = false };
            objective.Add(objectiveDetails);
            Text(objectiveDetails, "setupChallengeDescription", "", "run-copy");
            var charter = Panel(columns, null, "run-column run-card");
            Text(charter, null, "YOUR COMPANY", "run-eyebrow");
            var charters = new DropdownField { name = "charterPicker", choices = RunScenario.Charters.Select(c => c.Name).ToList() };
            charter.Add(charters);
            charters.SetValueWithoutNotify(charters.choices[0]);
            Text(charter, "setupAssets", "", "run-objective");
            var companyDetails = new Foldout { name = "setupCompanyDetails", text = "Company tradeoffs", value = false };
            charter.Add(companyDetails);
            Text(companyDetails, "setupCharterDescription", "", "run-copy");
            Text(companyDetails, "setupTradeoff", "", "run-copy");
            Text(companyDetails, null, "Starting assets are grants. Choose one charter; advantages do not stack.", "run-footnote");
            var actions = Panel(screen, null, "run-actions row");
            Button(actions, "setupBackButton", "Main Menu", () => ShowScreen(ArchipelagoScreen.MainMenu));
            Button(actions, "setupHelpButton", "Encyclopedia", () => OpenSecondary(ArchipelagoScreen.Encyclopedia));
            Button(actions, "startRunButton", "Begin voyage", () =>
            {
                RefreshSetup();
                if (setupIdentity == null) return;
                if (SetupChallengeId() == GrandCommission.ChallengeId) OpenCommissionMap();
                else BeginRun(setupIdentity);
            }, "primary");
            seed.RegisterValueChangedCallback(_ => RefreshSetup());
            difficulty.RegisterValueChangedCallback(_ => RefreshSetup());
            pricing.RegisterValueChangedCallback(_ => RefreshSetup());
            challenges.RegisterValueChangedCallback(_ => RefreshSetup());
            charters.RegisterValueChangedCallback(_ => RefreshSetup());
        }

        private string SetupChallengeId()
        {
            var index = Math.Max(0, Element<DropdownField>("challengePicker").index);
            return index == 0 ? null : RunScenario.GetChallenges(SetupWorldMode())[index - 1].Id;
        }

        private RunWorldMode SetupWorldMode() => RunWorldMode.ExpandingEconomy;

        private void RefreshSetupChallenges()
        {
            var picker = Element<DropdownField>("challengePicker");
            var choices = new[] { "Unlimited sandbox" }.Concat(RunScenario.GetChallenges(SetupWorldMode()).Select(c => c.Name)).ToList();
            if (picker.choices.SequenceEqual(choices)) return;
            var previous = picker.value;
            picker.choices = choices;
            picker.SetValueWithoutNotify(choices.Contains(previous) ? previous : choices[1]);
        }

        private string SetupCharterId() => RunScenario.Charters[Math.Max(0, Element<DropdownField>("charterPicker").index)].Id;

        private void ReloadGenerationConfiguration()
        {
            setupConfigurationError = null;
            try
            {
                setupConfiguration = LocalWorldGenerationConfiguration.Load(GenerationConfigurationPath,
                    defaultGenerationConfiguration);
                setupConfigurationSource = File.Exists(GenerationConfigurationPath) ? GenerationConfigurationPath : "bundled default";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is InvalidOperationException)
            {
                setupConfigurationError = "World configuration: " + error.Message;
            }
        }

        private void RefreshSetup()
        {
            try { RefreshSetupCore(); }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
            {
                setupIdentity = null;
                SetText("seedValidation", error.Message);
                SetText("setupWorldIdentity", "Preview unavailable until the world configuration is valid.");
                Element<VisualElement>("setupCityCards").Clear();
                Element<Button>("startRunButton").SetEnabled(false);
                Element<Button>("previewWorldButton").SetEnabled(false);
                Root.Q<Button>("commissionBeginButton")?.SetEnabled(false);
            }
        }

        private void RefreshSetupCore()
        {
            if (setupConfigurationError != null)
                throw new InvalidOperationException(setupConfigurationError);
            SetText("setupConfigurationSource", "Configuration: " +
                setupConfigurationSource +
                " · " + setupConfiguration.Fingerprint.Substring(0, 12));
            RefreshSetupChallenges();
            var id = SetupChallengeId();
            var challenge = id == null ? null : RunScenario.GetChallenge(id);
            var charter = RunScenario.GetCharter(SetupCharterId());
            SetText("setupChallengeDescription", challenge?.Description ?? "Finite markets without a deadline or scored objective.");
            SetText("setupObjective", challenge?.Objective ?? "Explore, invest and automate at your own pace.");
            SetText("setupDeadline", challenge == null ? "No deadline." :
                "Deadline: day " + setupConfiguration.DeadlineDays + " · Minimum cash: " +
                (challenge.Configuration.MinimumCash / EconomicUnits.MoneyScale) + " coins");
            Element<Label>("setupDeadline").tooltip = "Success freezes the run immediately. Goals and cash must hold together by the deadline; otherwise the run ends in defeat.";
            var mode = SetupWorldMode();
            var difficulty = (RunDifficulty)Math.Max(0, Element<DropdownField>("difficultyPicker").index);
            var pricing = (LivingPricingMode)Math.Max(0, Element<DropdownField>("livingPricingPicker").index);
            var valid = SeededArchipelago.TryParseSeed(Element<TextField>("seedField").value, out var seed);
            var commission = id == GrandCommission.ChallengeId;
            if (commission && valid) EnsureCommissionDraft(seed);
            Element<Button>("startRunButton").text = commission ? "Reveal map & draft" : "Begin voyage";
            Element<Button>("startRunButton").SetEnabled(valid);
            Element<Button>("previewWorldButton").SetEnabled(valid);
            Element<Button>("copySeedButton").SetEnabled(valid);
            SetText("seedValidation", valid ? "" : "Enter a signed 32-bit integer using ASCII digits. No spaces, decimals or exponents.");
            SetText("setupDifficulty", difficulty == RunDifficulty.Normal
                ? "New private facilities open immediately and can produce on the next day."
                : "Pay once at order. Construction finishes after two days. The first work day follows completion. Automatic operations wait through completion day. Granted factories are already operational.");
            var plan = commission && valid ? SelectedCommission() : null;
            // An unfinished draft uses an ordinary day-zero sandbox preview; it cannot be started as a commission.
            setupIdentity = valid ? new RunIdentity(commission && plan == null ? null : id, charter.Id, mode,
                seed, difficulty, livingPricingMode: pricing, commission: plan, generationConfiguration: setupConfiguration) : null;
            Root.Q<Button>("commissionBeginButton")?.SetEnabled(commission && valid && plan != null);
            if (valid) charter = RunScenario.GetCharter(setupIdentity);
            SetText("setupCharterDescription", charter.Description);
            SetText("setupAssets", charter.Endowment);
            SetText("setupTradeoff", charter.Tradeoff);
            SetText("setupEconomyDescription", "Procedural worlds with separate public production and private construction eligibility, up to " + setupConfiguration.FleetLimit + " owned ships, finite outside trade and a public Silver-backed Mint. Towns buy only what they can use. Rivals can meet demand first. Public sites hire for useful work. Save explicitly to continue locally.");
            SetText("setupWorldIdentity", valid ? WorldIdentityText(setupIdentity) : "Preview unavailable until the seed is valid.");
            if (!valid) return;
            Element<VisualElement>("setupCityCards").Clear();
            var generated = ExpandingEconomyGeneration.Generate(setupIdentity.Seed.Value, setupIdentity.GeneratorVersion,
                setupIdentity.LivingPricingMode, setupIdentity.EconomicRulesVersion, setupIdentity.GenerationConfiguration,
                Session.CanonicalContent);
            var geography = generated.Geography;
            var names = generated.Ports.ToDictionary(port => port.Id, port => port.Name, StringComparer.Ordinal);
            SetText("setupCoordinates", string.Join("\n", geography.Positions.Values.Select(p =>
                names[p.PortId] + "  (" + p.X + ", " + p.Y + ")")));
            SetText("setupRoutes", string.Join("\n", geography.Routes.Select(route =>
                names[route.OriginPortId] + " ↔ " + names[route.DestinationPortId] + ": " +
                route.Distance + " units · " + route.DurationDays(RunScenario.StartingShipSpeed) + " days")));
            RefreshSetupCities(generated);
        }

        private void RefreshSetupCities(ExpandingEconomyGeneration v3)
        {
            var ports = v3.Ports;
            var blueprints = v3.Blueprints;
            var content = Session.CanonicalContent.ForExpandingEconomy();
            const decimal scale = 10000m;
            string Units(long amount) => (amount / scale).ToString("0.####", CultureInfo.InvariantCulture);
            SetText("setupRecoveryTown", v3.Ports.Count + " towns · " + v3.Geography.Routes.Count + " sea lanes · imported inputs connect local economies");
            Element<Label>("setupRecoveryTown").tooltip = "Recovery objectives count actual paid meals. Delivering Bread alone is not consumption.";
            foreach (var port in ports)
            {
                var card = Panel(Element<VisualElement>("setupCityCards"), "setupCity_" + port.Id, "setup-city-card");
                var allowed = blueprints.Where(b => b.EligiblePortIds.Contains(port.Id)).ToArray();
                var absent = blueprints.Where(b => !b.EligiblePortIds.Contains(port.Id)).ToArray();
                Text(card, null, port.Name + " · " + port.Role, "run-objective");
                Text(card, null, "Population " + port.Settlement.InitialPopulation + " · prosperity " + port.Settlement.InitialProsperity +
                    " / 100\nHousehold cash " + Units(port.Settlement.InitialHouseholdCash) + " · civic fund " + Units(port.Market.InitialMarketCash), "run-copy");
                Text(card, "setupCapabilities_" + port.Id, "Public: " + string.Join(", ", port.Facilities.Select(f => content.GetBuilding(f.Instance.BuildingId).Name)) +
                    "\nCan build: " + string.Join(", ", allowed.Select(b => content.GetBuilding(b.BuildingId).Name)) +
                    "\nUnavailable: " + string.Join(", ", absent.Select(b => content.GetBuilding(b.BuildingId).Name)) +
                    (port.Id == v3.MintPortId ? "\nPublic Mint" : "") +
                    (port.Id == v3.ShipyardPortId ? "\nShipwright service harbor" : ""), "run-copy");
                Text(card, null, "Needs: " + string.Join("; ", port.Consumption.Select(c =>
                    Units(LivingCityPricing.DesiredQuantity(c, port.Settlement.InitialPopulation)) + " " + content.GetGood(c.GoodId).Name +
                    " / " + NeedKind(c.Kind) + " every " + c.IntervalDays + " days" + (c.Kind == ConsumptionKind.Luxury ? " if eligible" : ""))) +
                    "\nFurniture still needs sustained eligibility and actual spending power.", "run-footnote");
            }
        }

        private void LoadSetupIdentity(RunIdentity identity)
        {
            setupConfiguration = identity.GenerationConfiguration;
            setupConfigurationSource = "saved run configuration";
            setupConfigurationError = null;
            RestoreCommissionSelection(identity);
            RefreshSetupChallenges();
            Element<DropdownField>("challengePicker").SetValueWithoutNotify(identity.ChallengeId == null ?
                "Unlimited sandbox" : RunScenario.GetChallenge(identity.ChallengeId).Name);
            Element<DropdownField>("charterPicker").SetValueWithoutNotify(RunScenario.GetCharter(identity.CharterId).Name);
            var pricing = Element<DropdownField>("livingPricingPicker");
            pricing.SetValueWithoutNotify(pricing.choices[(int)identity.LivingPricingMode]);
            if (identity.Seed.HasValue) Element<TextField>("seedField").SetValueWithoutNotify(identity.Seed.Value.ToString(CultureInfo.InvariantCulture));
            var difficulty = Element<DropdownField>("difficultyPicker");
            difficulty.SetValueWithoutNotify(difficulty.choices[identity.Ascension]);
            RefreshSetup();
        }

        private void OpenSetup(bool sandbox, bool preserveSelections = false)
        {
            if (!preserveSelections) ReloadGenerationConfiguration();
            LeaveActiveRunForSetup();
            RefreshSetupChallenges();
            var field = Element<DropdownField>("challengePicker");
            if (!preserveSelections || sandbox || field.index < 1) field.SetValueWithoutNotify(field.choices[sandbox ? 0 : 1]);
            RefreshSetup();
            ShowScreen(ArchipelagoScreen.Setup);
            Element<ScrollView>("setupScroll").scrollOffset = Vector2.zero;
            Element<TextField>("seedField").Focus();
        }

        private void LeaveActiveRunForSetup()
        {
            Session.Pause();
            if (HasActiveRun && Session.Snapshot.Challenge != null && !Session.IsChallengeEnded) Session.AbandonRun();
            HasActiveRun = false;
        }

        private void ChangeSetup()
        {
            if (Session.Identity != null) LoadSetupIdentity(Session.Identity);
            OpenSetup(Session.Identity?.ChallengeId == null, true);
        }

        private void RequestChangeSetup() => Confirm("Change Setup?",
            "Discard this run and return to its current selections. The seed changes only if you edit it or request a reroll.", ChangeSetup);

        private void RequestReroll() => Confirm("Preview a new world?",
            "Discard this run and choose a new seed. Review the new geography before confirming Begin voyage.", RerollWorld);

        private void RerollWorld()
        {
            ChangeSetup();
            RandomizeSetupSeed();
        }

        private void RandomizeSetupSeed()
        {
            // Host-only entropy. The frozen integer is the sole input to the portable generator.
            var next = BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0);
            if (SeededArchipelago.TryParseSeed(Element<TextField>("seedField").value, out var previous) && next == previous)
                next = previous == int.MaxValue ? int.MinValue : previous + 1;
            Element<TextField>("seedField").SetValueWithoutNotify(next.ToString(CultureInfo.InvariantCulture));
            RefreshSetup();
        }

        private void CopySeed(RunIdentity identity)
        {
            if (identity?.Seed == null) return;
            GUIUtility.systemCopyBuffer = identity.Seed.Value.ToString(CultureInfo.InvariantCulture);
        }

        private static string WorldIdentityText(RunIdentity identity)
        {
            if (identity == null) return "Procedural archipelago";
            return "Expanding Economy · Seed " + identity.Seed.Value.ToString(CultureInfo.InvariantCulture) +
                " · " + identity.LivingPricingMode + " pricing · Ascension " + identity.Ascension +
                (identity.Difficulty == RunDifficulty.SlowFoundations ? ": Slow Foundations" : ": Normal") +
                " · generator " + identity.GeneratorVersion + " · config " + identity.GenerationConfiguration.Fingerprint.Substring(0, 12) +
                " · shared town stock · itineraries · circulation revision " + identity.EconomicRulesVersion +
                (identity.Model == SettlementModel.C ? " · " + identity.ReplenishmentDays + "-day demand" : " · legacy market cash");
        }
    }
}
