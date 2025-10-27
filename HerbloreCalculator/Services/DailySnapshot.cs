using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using HerbloreCalculator.Models;

namespace HerbloreCalculator.Services
{
    /// <summary>
    /// Handles saving and loading one daily snapshot of selected item prices.
    /// The snapshot stores one price per day for each tracked item ID in JSON format.
    /// </summary>
    public static class DailySnapshot
    {
        private const string SnapshotPath = "daily_price_snapshots.json";

        /// <summary>
        /// Returns today's date in Perth timezone for consistency.
        /// </summary>
        private static DateTime TodayPerth()
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById("W. Australia Standard Time");
                return TimeZoneInfo.ConvertTime(DateTime.Now, tz).Date;
            }
            catch
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById("Australia/Perth");
                return TimeZoneInfo.ConvertTime(DateTime.Now, tz).Date;
            }
        }

        private static Dictionary<string, Dictionary<int, double>> LoadSnapshots()
        {
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, Dictionary<int, double>>>(
                    File.ReadAllText(SnapshotPath)) ?? new();
            }
            catch
            {
                return new();
            }
        }

        private static void SaveSnapshots(Dictionary<string, Dictionary<int, double>> data)
        {
            var tmp = SnapshotPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, SnapshotPath, true);
        }

        public static void SaveTodayIfMissing(
            IReadOnlyDictionary<int, PriceData> prices,
            IEnumerable<(int Id, string Name)> trackedItems,
            int keepDays = 60
        )
        {
            var todayKey = TodayPerth().ToString("yyyy-MM-dd");
            var snapshots = LoadSnapshots();

            if (!snapshots.TryGetValue(todayKey, out var todayMap))
            {
                todayMap = new Dictionary<int, double>();
                snapshots[todayKey] = todayMap;
            }

            foreach (var (id, _) in trackedItems)
            {
                if (todayMap.ContainsKey(id)) continue;
                if (!prices.TryGetValue(id, out var p)) continue;

                var mid = (p.High + p.Low) / 2.0;
                todayMap[id] = mid;
            }

            // prune old entries
            if (keepDays > 0 && snapshots.Count > keepDays)
            {
                var keys = snapshots.Keys
                    .Select(k => DateTime.TryParse(k, out var date)
                        ? (Key: k, Date: date)
                        : (Key: k, Date: DateTime.MinValue))
                    .OrderByDescending(x => x.Date)
                    .Select(x => x.Key)
                    .ToList();

                foreach (var k in keys.Skip(keepDays))
                    snapshots.Remove(k);
            }

            SaveSnapshots(snapshots);
        }

        public static double? GetTodayBaseline(int itemId)
        {
            var todayKey = TodayPerth().ToString("yyyy-MM-dd");
            var snapshots = LoadSnapshots();
            return snapshots.TryGetValue(todayKey, out var map) &&
                   map.TryGetValue(itemId, out var v)
                ? v
                : (double?)null;
        }

        public static IReadOnlyList<(DateTime Date, double Price)> GetHistory(int itemId, int maxDays = 30)
        {
            var snapshots = LoadSnapshots();
            var list = new List<(DateTime Date, double Price)>(maxDays);

            foreach (var kv in snapshots)
            {
                if (!DateTime.TryParse(kv.Key, out var date)) continue;
                if (kv.Value != null && kv.Value.TryGetValue(itemId, out var price))
                    list.Add((Date: date, Price: price)); // 👈 named tuple elements
            }

            list.Sort((a, b) => b.Date.CompareTo(a.Date)); // now works fine

            if (list.Count > maxDays)
                list = list.GetRange(0, maxDays);

            return list;
        }

    }
}
