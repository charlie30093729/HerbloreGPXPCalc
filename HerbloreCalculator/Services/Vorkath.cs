using System;
using System.Collections.Generic;
using HerbloreCalculator.Models;
using HerbloreCalculator.Utils;

namespace HerbloreCalculator.Services
{
    /// <summary>
    /// Vorkath EV tracker:
    /// - Uses the same aligned console output helpers as the other boss reports
    /// - Pulls live prices via PriceFetcher
    /// - Includes guaranteed bones/hide, the rare unique table, and two rolls on the main loot table
    /// - Subtracts an hourly supply loadout tuned for a dragon hunter lance melee setup
    /// </summary>
    public static class Vorkath
    {
        // ---------- Config ----------
        public static int KillsPerHour = 32; // adjust to your actual pace
        public static int AccountsRun = 1;

        // Supplies per hour tuned for a melee dragon hunter lance setup
        private const int PrayerPot4Id = 2434;              // Prayer potion(4)
        private const int SuperRestore4Id = 3024;           // Super restore(4)
        private const int DivineSuperCombat4Id = 23685;     // Divine super combat potion(4)
        private const int StaminaPotion4Id = 12625;         // Stamina potion(4)
        private const int ExtendedSuperAntifire4Id = 22209; // Extended super antifire(4)
        private const int SaradominBrew4Id = 6685;          // Saradomin brew(4)

        private const int PrayerPotionsPerHr = 12;
        private const int SuperRestoresPerHr = 0;
        private const int DivineSuperCombatsPerHr = 3;
        private const int StaminaPotionsPerHr = 0;
        private const int AntifiresPerHr = 3;               // 12 minutes per dose
        private const int SaradominBrewsPerHr = 0;
        private const int AnglerfishId = 13441;
        private const int AnglerfishPerHr = 112;

        // ---------- Item IDs ----------
        private const int SuperiorDragonBonesId = 22124;
        private const int VorkathHideId = 21982;
        private const int DragonboneNecklaceId = 22138;
        private const int JarOfDecayId = 21960;
        private const int DraconicVisageId = 11286;
        private const int SkeletalVisageId = 24266;

        private const int WrathRuneId = 21880;
        private const int DeathRuneId = 560;
        private const int ChaosRuneId = 562;
        private const int SoulRuneId = 566;
        private const int BloodRuneId = 565;

        private const int DragonBoltsUnfId = 21905;
        private const int DragonstoneBoltsEId = 9244;
        private const int OnyxBoltTipsId = 9194;
        private const int DragonArrowtipsId = 11237;
        private const int RuneDartId = 811;

        private const int RuniteOreId = 451;
        private const int AdamantiteOreId = 447;
        private const int CoalId = 453;
        private const int MagicLogsId = 1513;
        private const int DragonBonesId = 536;
        private const int SnapdragonId = 3000;
        private const int TorstolId = 219;
        private const int BattlestaffId = 1391;
        private const int RunePlatebodyId = 1127;
        private const int RuneKiteshieldId = 1201;
        private const int Rune2HSwordId = 1319;
        private const int WrathTalismanId = 22121;
        private const int DragonstoneId = 1631;
        private const int RawMantaRayId = 389;
        private const int RawSharkId = 383;

        private record GuaranteedDrop(int ItemId, string Name, double AvgQuantity);
        private record RareDrop(int ItemId, string Name, double ProbabilityPerKill, double AvgQuantity);
        private record WeightedDrop(int ItemId, string Name, double AvgQuantity, double Weight);

        private static readonly GuaranteedDrop[] GuaranteedDrops =
        {
            new(SuperiorDragonBonesId, "Superior dragon bones", 2),
            new(VorkathHideId, "Vorkath's dragonhide", 2),
        };

        private static readonly RareDrop[] RareDrops =
        {
            new(DragonboneNecklaceId, "Dragonbone necklace", 1.0 / 1000.0, 1),
            new(JarOfDecayId, "Jar of decay", 1.0 / 3000.0, 1),
            new(DraconicVisageId, "Draconic visage", 1.0 / 5000.0, 1),
            new(SkeletalVisageId, "Skeletal visage", 1.0 / 5000.0, 1),
        };

        // Main drop table → 2 rolls per kill; weights are relative and sum to 127 here.
        private const int MainTableRolls = 2;
        private static readonly WeightedDrop[] MainTableDrops =
        {
            new(DeathRuneId, "Death rune", 150, 7),
            new(ChaosRuneId, "Chaos rune", 250, 7),
            new(BloodRuneId, "Blood rune", 100, 7),
            new(SoulRuneId, "Soul rune", 150, 6),
            new(WrathRuneId, "Wrath rune", 100, 6),
            new(DragonBoltsUnfId, "Dragon bolts (unf)", 60, 6),
            new(DragonstoneBoltsEId, "Dragonstone bolts (e)", 12, 5),
            new(OnyxBoltTipsId, "Onyx bolt tips", 10, 4),
            new(DragonArrowtipsId, "Dragon arrowtips", 30, 6),
            new(RuneDartId, "Rune dart", 60, 6),
            new(RuniteOreId, "Runite ore", 3, 5),
            new(AdamantiteOreId, "Adamantite ore", 18, 6),
            new(CoalId, "Coal", 200, 6),
            new(MagicLogsId, "Magic logs", 50, 5),
            new(DragonBonesId, "Dragon bones", 30, 6),
            new(SnapdragonId, "Snapdragon", 8, 5),
            new(TorstolId, "Torstol", 6, 5),
            new(BattlestaffId, "Battlestaff", 8, 4),
            new(RunePlatebodyId, "Rune platebody", 1, 4),
            new(RuneKiteshieldId, "Rune kiteshield", 1, 4),
            new(Rune2HSwordId, "Rune 2h sword", 1, 3),
            new(WrathTalismanId, "Wrath talisman", 1, 3),
            new(DragonstoneId, "Dragonstone", 6, 3),
            new(RawMantaRayId, "Raw manta ray", 35, 4),
            new(RawSharkId, "Raw shark", 50, 4),
        };

        private record Drop(string Name, double ProbabilityPerKill, int AvgQuantity);

        public static void DisplayReport(Dictionary<int, PriceData> prices)
        {
            // ---------- 1) EV from drops ----------
            double evPerKill = 0;

            // Guaranteed drops
            foreach (var drop in GuaranteedDrops)
            {
                double price = Mid(prices, drop.ItemId);
                if (price <= 0) continue;
                evPerKill += drop.AvgQuantity * price;
            }

            // Rare unique table
            foreach (var drop in RareDrops)
            {
                double price = Mid(prices, drop.ItemId);
                if (price <= 0) continue;
                evPerKill += drop.ProbabilityPerKill * drop.AvgQuantity * price;
            }

            // Main drop table (two rolls per kill)
            double totalWeight = 0;
            foreach (var drop in MainTableDrops)
                totalWeight += drop.Weight;

            double perRollEv = 0;
            foreach (var drop in MainTableDrops)
            {
                double price = Mid(prices, drop.ItemId);
                if (price <= 0 || drop.Weight <= 0) continue;

                double chancePerRoll = drop.Weight / totalWeight;
                perRollEv += chancePerRoll * drop.AvgQuantity * price;
            }
            evPerKill += perRollEv * MainTableRolls;

            double dropsGpPerHourGross = evPerKill * KillsPerHour;

            // Supplies per hour
            double prayerPrice = Mid(prices, PrayerPot4Id);
            double restorePrice = Mid(prices, SuperRestore4Id);
            double combatPrice = Mid(prices, DivineSuperCombat4Id);
            double staminaPrice = Mid(prices, StaminaPotion4Id);
            double antifirePrice = Mid(prices, ExtendedSuperAntifire4Id);
            double brewPrice = Mid(prices, SaradominBrew4Id);
            double AnglerfishPrice = Mid(prices, AnglerfishId);

            double suppliesPerHour =
                (prayerPrice * PrayerPotionsPerHr) +
                (restorePrice * SuperRestoresPerHr) +
                (combatPrice * DivineSuperCombatsPerHr) +
                (staminaPrice * StaminaPotionsPerHr) +
                (antifirePrice * AntifiresPerHr) +
                (brewPrice * SaradominBrewsPerHr) +
                (AnglerfishPrice * AnglerfishPerHr);

            // Profit
            const double geTax = 0.02;
            double dropsAfterTaxPerAcct = dropsGpPerHourGross * (1 - geTax);
            double profitPerAccount = dropsAfterTaxPerAcct - suppliesPerHour;
            double profitAllAccounts = profitPerAccount * AccountsRun;

            // Output formatting (same layout as other boss trackers)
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
