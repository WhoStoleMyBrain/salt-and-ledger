using System;
using System.Collections.Generic;

namespace SaltAndLedger.Simulation
{
    /// <summary>Canonical existing economic specifications, independent of distribution configuration.</summary>
    internal static class GenerationEconomics
    {
        internal sealed class IndustrySpec
        {
            internal int Cost { get; }
            internal int Interval { get; }
            internal int Capacity { get; }
            internal int OutputLimit { get; }
            internal int Wages { get; }
            internal int PublicWages { get; }
            internal IndustrySpec(int cost, int interval, int capacity, int outputLimit, int wages, int publicWages)
            { Cost = cost; Interval = interval; Capacity = capacity; OutputLimit = outputLimit; Wages = wages; PublicWages = publicWages; }
        }
        internal sealed class GoodSpec
        {
            internal int Reference { get; }
            internal int Target { get; }
            internal int Sensitivity { get; }
            internal int Maximum { get; }
            internal GoodSpec(int reference, int target, int sensitivity, int maximum)
            { Reference = reference; Target = target; Sensitivity = sensitivity; Maximum = maximum; }
        }
        internal static IndustrySpec Industry(BuildingDefinition building)
        {
            // Preserve existing ceilings and warehouse space. New workshops use the Mill envelope.
            var limit = building.Id switch
            {
                "farm" => 48, "lumber_camp" => 36, "sawmill" => 20, "bakery" => 30,
                "furniture_workshop" => 15, "silver_mine" => 8, _ => 24
            };
            return new IndustrySpec(building.Cash, 1, building.Id == "farm" ? 60 : building.Id == "silver_mine" ? 20 : 40,
                limit, 0, 0);
        }

        internal static GoodSpec Good(GoodDefinition good)
        {
            var p = good.Price;
            return good.Id switch
            {
                "logs" => new GoodSpec(p, 16, 6, 60), "planks" => new GoodSpec(p, 8, 8, 70),
                "grain" => new GoodSpec(p, 16, 4, 30), "flour" => new GoodSpec(p, 8, 6, 50),
                "bread" => new GoodSpec(p, 8, 8, 80), "furniture" => new GoodSpec(p, 4, 12, 120),
                "silver" => new GoodSpec(p, 4, 10, 100),
                _ => new GoodSpec(p, 4, Math.Max(1, p / 4), checked(p * 2))
            };
        }
    }
}
