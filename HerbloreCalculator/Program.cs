using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HerbloreCalculator.Models;
using HerbloreCalculator.Services;

namespace HerbloreCalculator
{
    class Program
    {
        private const string Rsn = "bottleo";
        private const double TargetXp = 200_000_000;
        private const int RefreshSeconds = 60;
        private const int ChemAmuletId = 21163;
        private const int VyreDefaultKillsPerHour = 102;
        private const int FrostKphWithTome = 148;
        private const int FrostKphWithoutTome = 136;


        private static readonly List<(int Id, string Name)> TrackedItems = new()
        {
            (24777, "Blood shard"),
            (12922, "Tanzanite Fang"),
            (31996,"Dragon Metal Sheet"),
            (31406,"Dragon Nails"),
            (31916,"Dragon cannonball"),
            (20718,"Burnt page")
    };

        private static readonly List<Potion> Potions = new()
        {
            new Potion("Saradomin brew(3)", 3002, 6693, 6687, 6685, 180.0),
            new Potion("Super restore(4)", 3004, 223, 3026, 3024, 142.5)
        };

        static async Task Main(string[] args)
        {
            InitConsole();
            Calculator.Mode = FlowMode.Normal;

            while (true)
            {
                ClearScreen();
                Console.WriteLine($"Bottleos Herb Calculator - {DateTime.Now}");
                Console.WriteLine($"Mode: {Calculator.Mode}   (1 = Flow / 2 = Normal / 3 = Fast | G = History | R = Refresh | Q = Quit)");
                Console.WriteLine();

                // show Frost Dragon Tome status
                Console.WriteLine(
                    "Frost dragon Tome of Fire: " +
                    (FrostDragon.IsUsingTomeOfFire
                        ? "ON (" + FrostKphWithTome + " kph)"
                        : "OFF (" + FrostKphWithoutTome + " kph)") +
                    "   (T = toggle)\n");
                // 1) Hiscore XP
                var currentXp = await HiscoreFetcher.GetHerbloreXpAsync(Rsn);
                double remainingXp = TargetXp;
                if (currentXp.HasValue)
                {
                    remainingXp = Math.Max(0, TargetXp - currentXp.Value);
                    Console.WriteLine($"{Rsn} current Herblore XP: {currentXp:N0}, remaining: {remainingXp:N0}\n");
                }
                else Console.WriteLine($"Could not fetch XP for {Rsn}, assuming target from 0 XP.\n");

                Console.WriteLine(" Worst = Buy high, sell low (impatient)");
                Console.WriteLine(" Average = Average....");
                Console.WriteLine(" Best = Buy inputs low, sell high.\n");

                // 2) Prices
                var prices = await PriceFetcher.GetLatestPricesAsync();
                prices.TryGetValue(ChemAmuletId, out var chemAmmyPrice);

                // 3) Potions
                foreach (var potion in Potions)
                {
                    Calculator.DisplayPotionReport(potion, prices, remainingXp > 0 ? remainingXp : TargetXp, chemAmmyPrice);
                    Console.WriteLine();
                }

                // 4) Save one daily snapshot
                DailySnapshot.SaveTodayIfMissing(prices, TrackedItems);

                // 5) Item Tracker
                Console.WriteLine();
                Console.WriteLine("=== Item Tracker ===\n");
                foreach (var (Id, Name) in TrackedItems)
                {
                    if (prices.TryGetValue(Id, out var p))
                    {
                        var mid = (p.High + p.Low) / 2.0;
                        var baseline = DailySnapshot.GetTodayBaseline(Id);

                        double delta = 0;
                        string deltaColour = "\x1b[37m"; // grey
                        string deltaSign = "";

                        if (baseline.HasValue)
                        {
                            delta = mid - baseline.Value;
                            if (delta > 0) { deltaColour = "\x1b[32m"; deltaSign = "+"; } // green
                            else if (delta < 0) deltaColour = "\x1b[31m"; // red
                        }

                        string reset = "\x1b[0m";
                        string suffix = baseline.HasValue
                            ? $"  ({deltaColour}Δ today: {deltaSign}{delta:N0}{reset})"
                            : "  (no baseline yet)";
                        Console.WriteLine($"{Name,-22} {mid,15:N0} gp{suffix}");
                    }
                    else
                        Console.WriteLine($"{Name,-22} {"n/a",15}   (no price)");
                }
                Console.WriteLine();
                // turned off
                //FrostDragon.KillsPerHour = FrostDragon.IsUsingTomeOfFire ? FrostKphWithTome : FrostKphWithoutTome;
                //FrostDragon.DisplayReport(prices);

                // 6) Vyrewatch / Zulrah
                Vyrewatch.KillsPerHour = VyreDefaultKillsPerHour;
                Vyrewatch.DisplayReport(prices);

                Zulrah.KillsPerHour = 33;
                Zulrah.DisplayReport(prices);

                Console.WriteLine($"Next update in {RefreshSeconds} seconds...  (press 1/2/3/G/R/Q)");
                if (!await WaitWithHotkeysAsync(TimeSpan.FromSeconds(RefreshSeconds))) break;
            }
        }

        private static async Task<bool> WaitWithHotkeysAsync(TimeSpan duration)
        {
            var end = DateTime.UtcNow + duration;
            while (DateTime.UtcNow < end)
            {
                for (int i = 0; i < 10; i++)
                {
                    if (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(intercept: true).Key;
                        switch (key)
                        {
                            case ConsoleKey.D1:
                            case ConsoleKey.NumPad1:
                                Calculator.Mode = FlowMode.Flow; return true;
                            case ConsoleKey.D2:
                            case ConsoleKey.NumPad2:
                                Calculator.Mode = FlowMode.Normal; return true;
                            case ConsoleKey.D3:
                            case ConsoleKey.NumPad3:
                                Calculator.Mode = FlowMode.Fast; return true;
                            case ConsoleKey.G:
                                ShowHistoryScreen(); return true;
                            case ConsoleKey.R:
                                return true;
                            case ConsoleKey.Q:
                                return false;

                            case ConsoleKey.T:
                                FrostDragon.IsUsingTomeOfFire = !FrostDragon.IsUsingTomeOfFire;
                                FrostDragon.KillsPerHour = FrostDragon.IsUsingTomeOfFire ? FrostKphWithTome : FrostKphWithoutTome;
                                return true;
                        }

                    }
                    await Task.Delay(100);
                }
            }
            return true;
        }

        private static void ShowHistoryScreen()
        {
            ClearScreen();
            Console.WriteLine("=== Tracked Items – Daily Baseline History (press any key to return) ===\n");

            foreach (var (Id, Name) in TrackedItems)
            {
                var hist = DailySnapshot.GetHistory(Id, maxDays: 30);
                if (hist.Count == 0)
                {
                    Console.WriteLine($"{Name}:\n  (no history yet)\n");
                    continue;
                }

                var leftToRight = new List<(DateTime Date, double Price)>(hist);
                leftToRight.Reverse();

                var latest = hist[0];

                Console.WriteLine($"{Name}  (latest: {latest.Price:N0} gp on {latest.Date:yyyy-MM-dd})");

                foreach (var (d, p) in hist.Take(7))
                    Console.WriteLine($"  {d:yyyy-MM-dd}  {p,12:N0} gp");
                Console.WriteLine();
            }

            Console.ReadKey(intercept: true);
        }


        private static void InitConsole()
        {
            try
            {
                int targetWidth = Math.Min(140, Console.LargestWindowWidth);
                int targetHeight = Console.LargestWindowHeight;
                Console.SetWindowSize(targetWidth, targetHeight);
                Console.SetBufferSize(targetWidth, targetHeight);
            }
            catch { }

            ClearScreen();
        }

        private static void ClearScreen()
        {
            try { Console.Write("\x1b[2J\x1b[3J\x1b[H"); }
            catch { Console.Clear(); }
        }
    }
}
