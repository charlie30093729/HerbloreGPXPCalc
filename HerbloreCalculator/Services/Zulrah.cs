using System;
using System.Collections.Generic;
using HerbloreCalculator.Models;
using HerbloreCalculator.Utils;

namespace HerbloreCalculator.Services
{
    /// <summary>
    /// Zulrah EV tracker (clean, aligned printout):
    /// - Live prices via PriceFetcher (pass the price map in)
    /// - Subtracts hourly supplies 
    /// - KPH and number of accounts adjustable below
    /// - Drop rates are constants (easy to tweak to your preferred source)
    /// </summary>
    public static class Zulrah
    {
        // ---------- Config ----------
        public static int KillsPerHour = 31 ;  // typical wiki example; set what you actually do
        public static int AccountsRun = 1;

        // Supplies per hour (edit to taste; swap to Antivenom+/Ranging/etc. if you prefer)
        private const int PrayerPot4Id = 2434;  // Prayer potion(4)
        private const int SuperCombat4Id = 23685; // Divine Super combat potion(4)
        private const int PrayerPotionsPerHr = 16;
        private const int SuperCombatsPerHr = 3;
        private const int ZulandraTeleportsPerHr = 7;
        private const int AnglerfishId = 13441; 
        private const int AnglerfishPerHr = 112;

        // ---------- Item IDs ----------
        private const int ZulScalesId = 12934;
        private const int TanzaniteFangId = 12922;
        private const int MagicFangId = 12932;
        private const int SerpVisageId = 12927;

        // A few common resources (add more as you like)
        private const int DeathRuneId = 560;
        private const int ChaosRuneId = 562;
        private const int LawRuneId = 563;
        private const int RuniteOreId = 451;
        private const int AdamantBarId = 2361;
        private const int SnakeskinId = 6289;
        private const int FlaxId = 1779;
        private const int MagicLogsId = 1513;
        private const int DragonBonesId = 536;
        private const int MahoganyPlankId = 8782;
        private const int SwampTarId = 1939;
        private const int ZulAndraTeleId = 12938;

        // ---------- Drop rates: per-kill probability + avg quantity ----------
        // IMPORTANT: These are editable constants. Adjust to your trusted source.
        // Scales: 100% drop; quantity ~100–300 → use 200 average by default.
        // Uniques: set conservatively here; change to your preferred rates.
        private static readonly Dictionary<int, Drop> Drops = new()
        {
            // Core uniques
            { TanzaniteFangId, new Drop("Tanzanite fang",      1.0/512.0, 1) }, 
            { MagicFangId,     new Drop("Magic fang",          1.0/512.0, 1) }, 
            { SerpVisageId,    new Drop("Serpentine visage",   1.0/512.0, 1) }, 

            // Guaranteed scales (expected quantity per kill)
            { ZulScalesId,     new Drop("Zulrah's scales",     1.0,        200) }, // avg 200 / kill (100–300)

            // A handful of common resource drops (quantities/rates are placeholders; edit as needed)
            { DeathRuneId,     new Drop("Death rune",          1.0/4.0,    300) }, // example
            { ChaosRuneId,     new Drop("Chaos rune",          1.0/4.0,    500) },
            { LawRuneId,       new Drop("Law rune",            1.0/6.0,    200) },
            { RuniteOreId,     new Drop("Runite ore",          1.0/10.0,     8) },
            { AdamantBarId,    new Drop("Adamantite bar",      1.0/8.0,     25) },
            { SnakeskinId,     new Drop("Snakeskin",           1.0/6.0,     35) },
            { FlaxId,          new Drop("Flax",                1.0/6.0,   1000) },
            { MagicLogsId,     new Drop("Magic logs",          1.0/10.0,   100) },
            { DragonBonesId,   new Drop("Dragon bones",        1.0/8.0,     30) },
            { MahoganyPlankId, new Drop("Mahogany plank",      1.0/10.0,    50) },
            { SwampTarId,      new Drop("Swamp tar",           1.0/6.0,   1000) },
            { ZulAndraTeleId,  new Drop("Zul-andra teleport",  1.0/3.0,      1) },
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
            double scPrice = Mid(prices, SuperCombat4Id);
            double zulTelePrice = Mid(prices, ZulAndraTeleId);
            double anglerPrice = Mid(prices, AnglerfishId);
            double suppliesPerHour =
                (prayerPrice * PrayerPotionsPerHr) +
                (scPrice * SuperCombatsPerHr) +
                (zulTelePrice * ZulandraTeleportsPerHr) +
                (anglerPrice * AnglerfishPerHr);

            // ---------- 3) Profit ----------
            const double geTax = 0.02; // apply to drop revenue only
            double dropsAfterTaxPerAcct = dropsGpPerHourGross * (1 - geTax);
            double profitPerAccount = dropsAfterTaxPerAcct - suppliesPerHour;
            double profitAllAccounts = profitPerAccount * AccountsRun;

            // ---------- 4) Aligned printout (label | op | value) ----------
            const int labelW = 28;
            const int opW = 3;
            const int valueW = 15;

            string L(string s) => s.PadRight(labelW);
            string OP(bool minus) => minus ? " - " : new string(' ', opW);
            string GP(double v) => $"{v,valueW:N0} gp";
            string NUM(double v) => $"{v,valueW:N0}";

            Console.WriteLine("=== Zulrah ===");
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

        // Mid-price helper (avg of high & low). Returns 0 if not found.
        private static double Mid(Dictionary<int, PriceData> prices, int id)
        {
            if (id <= 0) return 0;
            if (!prices.TryGetValue(id, out var p)) return 0;
            return (p.High + p.Low) / 2.0;
        }
    }
}
