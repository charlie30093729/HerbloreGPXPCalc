using System;
using System.Collections.Generic;
using HerbloreCalculator.Models;
using HerbloreCalculator.Utils;

namespace HerbloreCalculator.Services
{
    /// <summary>
    /// Vorkath EV tracker:
    /// - Uses a curated subset of Vorkath's unique + regular drops
    /// - Prices fetched via PriceFetcher (pass latest price map in)
    /// - Subtracts an hourly supply loadout tuned for a dragon hunter lance melee setup
    /// - KPH and account count configurable from consumers
    /// </summary>
    public static class Vorkath
    {
        // ---------- Config ----------
        public static int KillsPerHour = 32; // dragon hunter lance pace (adjust to your preference)
        public static int AccountsRun = 1;

        // Supplies per hour tuned for a dragon hunter lance melee setup
        private const int PrayerPot4Id = 2434;                 // Prayer potion(4)
        private const int SuperRestore4Id = 3024;              // Super restore(4)
        private const int DivineSuperCombat4Id = 23685;        // Divine super combat potion(4)
        private const int StaminaPotion4Id = 12625;            // Stamina potion(4)
        private const int ExtendedSuperAntifire4Id = 22209;    // Extended super antifire(4)
        private const int SaradominBrew4Id = 6685;             // Saradomin brew(4)

        private const int PrayerPotionsPerHr = 7;
        private const int SuperRestoresPerHr = 3;
        private const int DivineSuperCombatsPerHr = 2;
        private const int StaminaPotionsPerHr = 2;
        private const int AntifiresPerHr = 1;                  // 1 dose = 12 minutes, tweak if needed
        private const int SaradominBrewsPerHr = 10;

        // ---------- Item IDs ----------
        private const int SuperiorDragonBonesId = 22124;
        private const int VorkathHideId = 21982;
        private const int DragonboneNecklaceId = 22138;
        private const int JarOfDecayId = 21960;
        private const int DraconicVisageId = 11286;
        private const int SkeletalVisageId = 24266;
        private const int WrathTalismanId = 22121;
        private const int DragonBoltsUnfId = 21905;
        private const int DragonstoneBoltsEId = 9244;
        private const int OnyxBoltTipsId = 9194;
        private const int WrathRuneId = 21880;
        private const int DeathRuneId = 560;
        private const int ChaosRuneId = 562;
        private const int SoulRuneId = 566;
        private const int DragonArrowtipsId = 11237;
        private const int RuneDartId = 811;
        private const int RunePlatebodyId = 1127;
        private const int RuneKiteshieldId = 1201;
        private const int RuniteOreId = 451;
        private const int AdamantiteOreId = 447;
        private const int CoalId = 453;
        private const int MagicLogsId = 1513;
        private const int DragonBonesId = 536;
        private const int SnapdragonId = 3000;
        private const int TorstolId = 219;

        // ---------- Drop probabilities (per kill) ----------
        private static readonly Dictionary<int, Drop> Drops = new()
        {
            // Guaranteed materials
            { SuperiorDragonBonesId, new Drop("Superior dragon bones", 1.0, 2) },
            { VorkathHideId,         new Drop("Vorkath's dragonhide", 1.0, 2) },

            // Rare uniques
            { DragonboneNecklaceId, new Drop("Dragonbone necklace", 1.0/1000.0, 1) },
            { JarOfDecayId,         new Drop("Jar of decay",        1.0/3000.0, 1) },
            { DraconicVisageId,     new Drop("Draconic visage",     1.0/5000.0, 1) },
            { SkeletalVisageId,     new Drop("Skeletal visage",     1.0/5000.0, 1) },

            // Accessory / tertiary drops
            { WrathTalismanId,      new Drop("Wrath talisman",      TableProbability(2), 1) },
            { DragonBoltsUnfId,     new Drop("Dragon bolts (unf)",  TableProbability(3), 10) },
            { DragonstoneBoltsEId,  new Drop("Dragonstone bolts (e)",TableProbability(3), 12) },
            { OnyxBoltTipsId,       new Drop("Onyx bolt tips",      TableProbability(2), 10) },

            // Rune drops
            { WrathRuneId,          new Drop("Wrath rune",          TableProbability(3), 30) },
            { DeathRuneId,          new Drop("Death rune",          TableProbability(7), 300) },
            { ChaosRuneId,          new Drop("Chaos rune",          TableProbability(7), 300) },
            { SoulRuneId,           new Drop("Soul rune",           TableProbability(7), 150) },

            // Resources
            { RuniteOreId,          new Drop("Runite ore",          TableProbability(3), 3) },
            { AdamantiteOreId,      new Drop("Adamantite ore",      TableProbability(3), 20) },
            { CoalId,               new Drop("Coal",                TableProbability(3), 150) },
            { MagicLogsId,          new Drop("Magic logs",          TableProbability(3), 50) },
            { DragonBonesId,        new Drop("Dragon bones",        TableProbability(3), 20) },
            { SnapdragonId,         new Drop("Snapdragon",          TableProbability(3), 10) },
            { TorstolId,            new Drop("Torstol",            TableProbability(3), 10) },
            { DragonArrowtipsId,    new Drop("Dragon arrowtips",    TableProbability(3), 25) },
            { RuneDartId,           new Drop("Rune dart",           TableProbability(3), 80) },
            { RunePlatebodyId,      new Drop("Rune platebody",      TableProbability(2), 1) },
            { RuneKiteshieldId,     new Drop("Rune kiteshield",     TableProbability(2), 1) },
        };

        private record Drop(string Name, double ProbabilityPerKill, int AvgQuantity);

        public static void DisplayReport(Dictionary<int, PriceData> prices)
        {
            // ---------- 1) EV from drops ----------
            double evPerKill = 0;
            foreach (var (id, d) in Drops)
            {
                double price = Mid(prices, id);
                if (price <= 0) continue;

                evPerKill += d.ProbabilityPerKill * d.AvgQuantity * price;
            }
            double dropsGpPerHourGross = evPerKill * KillsPerHour;

            // ---------- 2) Supplies per hour ----------
            double prayerPrice = Mid(prices, PrayerPot4Id);
            double restorePrice = Mid(prices, SuperRestore4Id);
            double combatPrice = Mid(prices, DivineSuperCombat4Id);
            double staminaPrice = Mid(prices, StaminaPotion4Id);
            double antifirePrice = Mid(prices, ExtendedSuperAntifire4Id);
            double brewPrice = Mid(prices, SaradominBrew4Id);

            double suppliesPerHour =
                (prayerPrice * PrayerPotionsPerHr) +
                (restorePrice * SuperRestoresPerHr) +
                (combatPrice * DivineSuperCombatsPerHr) +
                (staminaPrice * StaminaPotionsPerHr) +
                (antifirePrice * AntifiresPerHr) +
                (brewPrice * SaradominBrewsPerHr);

            // ---------- 3) Profit ----------
            const double geTax = 0.02; // apply to drop revenue only
            double dropsAfterTaxPerAcct = dropsGpPerHourGross * (1 - geTax);
            double profitPerAccount = dropsAfterTaxPerAcct - suppliesPerHour;
            double profitAllAccounts = profitPerAccount * AccountsRun;

            // ---------- 4) Output ----------
            const int labelW = 28;
            const int opW = 3;
            const int valueW = 15;

            string L(string s) => s.PadRight(labelW);
            string OP(bool minus) => minus ? " - " : new string(' ', opW);
            string GP(double v) => $"{v,valueW:N0} gp";
            string NUM(double v) => $"{v,valueW:N0}";

            Console.WriteLine("=== Vorkath ===");
            Console.WriteLine($"{L("Kills per hour:")}{OP(false)}{NUM(KillsPerHour)}");
            Console.WriteLine($"{L("Accounts played:")}{OP(false)}{NUM(AccountsRun)}");
            Console.WriteLine();

            Console.WriteLine($"{L("Supplies/hour:")}{OP(true)}{GP(suppliesPerHour)}");
            Console.WriteLine(new string('-', labelW + opW + valueW + 3));

            ConsoleHelper.SetColor(profitPerAccount);
            Console.WriteLine($"{L("Profit/hour per account:")}{OP(false)}{GP(profitPerAccount)}");
            Console.ResetColor();

            ConsoleHelper.SetColor(profitAllAccounts);
            Console.WriteLine($"{L("Estimated profit/hour (all):")}{OP(false)}{GP(profitAllAccounts)}");
            Console.ResetColor();

            Console.WriteLine();
        }

        private static double Mid(Dictionary<int, PriceData> prices, int id)
        {
            if (id <= 0) return 0;
            if (!prices.TryGetValue(id, out var p)) return 0;
            return (p.High + p.Low) / 2.0;
        }

        private static double TableProbability(int weight, int rolls = 2, double totalWeight = 128.0)
        {
            if (weight <= 0) return 0;
            double single = weight / totalWeight;
            return 1 - Math.Pow(1 - single, rolls);
        }
    }
}
