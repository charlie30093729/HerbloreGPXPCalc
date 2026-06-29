using System;
using System.Collections.Generic;
using HerbloreCalculator.Models;
using HerbloreCalculator.Utils;

namespace HerbloreCalculator.Services
{
    public static class FrostDragon
    {
        // ---------- Config ----------
        public static int KillsPerHour = 148;
        public static bool IsUsingTomeOfFire = true;
        public static int AccountsRun = 1;

        //supplies
        private const int PrayerRegnenPot4Id = 30125; // "Prayer Regen(4)" 
        private const int PrayerPot4Id = 2434; // Prayer potion(4)
        private const int GoadingPot4Id = 30317; // "Goading(4)"
        private const int ExtendedSuperAntifire4Id = 22209; // "Extended super antifire(4)"
        private const int WrathRuneId = 21880; // "Wrath rune"
        private const int BurntPageId = 20718; // "Burnt page"
        //per hour
        private const int PrayerPotionsPerHr = 8;
        private const int PrayerRegenPotionsPerHr = 4;
        private const int GoadingPotionsPerHr = 4;
        private const int ExtendedSuperAntifirePotionsPerHr = 4;
        private const int CastsPerHour = 1100;


        // Tracked drop item IDs
        private const int DragonMetalSheetId = 31996;
        private const int DragonNailsId = 31406;
        private const int RuneCannonballsId = 31914;
        private const int DragonCannonballsId = 31916;
        private const int RuniteOreId = 451;


        // ---------- Drop rates (p per kill, avg qty) ----------
        // Tweak as desired to match your preferred source.
        private static readonly Dictionary<int, Drop> Drops = new()
        {
            { DragonMetalSheetId,new Drop("Dragon metal sheet",1.0/200.0, 1) },
            { DragonNailsId,     new Drop("Dragon nails",1.0/65.0, 8) },
            { RuneCannonballsId, new Drop("Rune cannonball",1.0/32.5, 27) },
            { DragonCannonballsId,new Drop("Dragon cannonball",1.0/65.0, 16) },
            { RuniteOreId,       new Drop("Runite ore",1.0/43.3, 1) },
        };

        private record Drop(string Name, double ProbabilityPerKill, int AvgQuantity);

        public static void DisplayReport(Dictionary<int, PriceData> prices)
        {
            // ---------- 1) EV from drops ----------
            double evPerKill = 0;
            foreach (var (id, d) in Drops)
            {
                double price = TryMidPrice(prices, id);
                if (price <= 0) continue;

                evPerKill += d.ProbabilityPerKill * d.AvgQuantity * price;
            }
            double dropsGpPerHourGross = evPerKill * KillsPerHour;

            // ---------- 2) Supplies per hour ----------
            // Per-item prices
            double prayerRegenPrice = TryMidPrice(prices, PrayerRegnenPot4Id);
            double prayerPotPrice = TryMidPrice(prices, PrayerPot4Id);
            double goadingPrice = TryMidPrice(prices, GoadingPot4Id);
            double extendedSuperAntifirePrice = TryMidPrice(prices, ExtendedSuperAntifire4Id);
            double wrathRunePrice = TryMidPrice(prices, WrathRuneId);
            double burntPagePrice = TryMidPrice(prices, BurntPageId);

            // Burnt pages: 20 charges per page, 1 charge per cast
            double pagesPerHour = CastsPerHour / 20.0;
            double suppliesPerHour;
            if (IsUsingTomeOfFire)
            {
                suppliesPerHour =
                        (prayerRegenPrice * PrayerRegenPotionsPerHr) +
                        (prayerPotPrice * PrayerPotionsPerHr) +
                        (goadingPrice * GoadingPotionsPerHr) +
                        (extendedSuperAntifirePrice * ExtendedSuperAntifirePotionsPerHr) +
                        (wrathRunePrice * CastsPerHour) +
                        (burntPagePrice * pagesPerHour);
            }
            else
            {
                suppliesPerHour =
                        (prayerRegenPrice * PrayerRegenPotionsPerHr) +
                        (prayerPotPrice * PrayerPotionsPerHr) +
                        (goadingPrice * GoadingPotionsPerHr) +
                        (extendedSuperAntifirePrice * ExtendedSuperAntifirePotionsPerHr) +
                        (wrathRunePrice * CastsPerHour);
            }


                // ---------- 3) Profit ----------
                const double geTax = 0.02; // apply to drop revenue only
            double dropsAfterTaxPerAcct = dropsGpPerHourGross * (1 - geTax);
            double profitPerAccount = dropsAfterTaxPerAcct - suppliesPerHour;
            double profitAllAccounts = profitPerAccount * AccountsRun;

            // ---------- 4) Neat aligned printout (label | op | value) ----------
            const int labelW = 28; // left column width
            const int opW = 3;  // " - " / spaces
            const int valueW = 15; // right-aligned number width

            string L(string s) => s.PadRight(labelW);
            string OP(bool minus) => minus ? " - " : new string(' ', opW);
            string GP(double v) => $"{v,valueW:N0} gp";
            string NUM(double v) => $"{v,valueW:N0}";

            Console.WriteLine("=== Frost Dragons ===");
            Console.WriteLine($"{L("Kills per hour:")}{OP(false)}{NUM(KillsPerHour)}");
            Console.WriteLine($"{L("Accounts played:")}{OP(false)}{NUM(AccountsRun)}");
            Console.WriteLine();

            Console.WriteLine($"{L("Supplies/hour:")}{OP(true)}{GP(suppliesPerHour)}");
            Console.WriteLine(new string('-', labelW + opW + valueW + 3));

            ConsoleHelper.SetColor(profitPerAccount);
            Console.WriteLine($"{L("Profit/hour per account:")}{OP(false)}{GP(profitPerAccount)}");
            Console.ResetColor();
            Console.WriteLine();
        }

        // Mid-price helper (avg of high & low). Returns 0 if not found.
        private static double TryMidPrice(Dictionary<int, PriceData> prices, int id)
        {
            if (id <= 0) return 0;
            if (!prices.TryGetValue(id, out var p)) return 0;
            return (p.High + p.Low) / 2.0;
        }
    }
}
