using System.Text.Json;
using System.Text.Json.Serialization;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Table;
using Serilog;

namespace NTRSimulator.GameServer.Services
{
    /// <summary>
    /// Shape of <c>activity.json</c> that sits next to NTRSimulator.exe.
    /// </summary>
    public sealed class ActivityScheduleConfig
    {
        /// <summary>
        /// always  - everything runs until 2099 (default)
        /// live    - exact official schedule from ActivityListData
        /// shift   - shift the whole schedule so that <see cref="Anchor"/> is "today"
        /// rolling - play the list in turns, <see cref="RollingDays"/> days each
        /// </summary>
        [JsonPropertyName("mode")]
        public string Mode { get; set; } = "always";

        /// <summary>Anchor date for shift mode, e.g. "2026-05-25".</summary>
        [JsonPropertyName("anchor")]
        public string? Anchor { get; set; }

        [JsonPropertyName("rollingDays")]
        public int RollingDays { get; set; } = 21;

        /// <summary>Activity ids to publish. Empty = the built-in set that the client knows how to render.</summary>
        [JsonPropertyName("ids")]
        public List<uint> Ids { get; set; } = new();
    }

    public sealed record ActivityWindow(uint Id, long OpenTime, long CloseTime, IReadOnlyList<uint> Args);

    /// <summary>
    /// Turns the client's own <c>ActivityListData</c> table into the open/close windows
    /// that <c>SC_PlanActivity</c> hands to the game.
    /// </summary>
    public sealed class ActivityScheduleService(ITableService tableService)
    {
        private const long Permanent = 4102415999L; // 2099-12-31
        private const long DefaultOpen = 1600000000L; // 2020-09-13

        /// <summary>
        /// The activities the client already renders correctly with the current handlers.
        /// Used when activity.json does not list any ids.
        /// </summary>
        public static readonly uint[] DefaultActivityIds =
        [
            63409, 69992, 60015, 63301, 63410, 63402, 60003,
            63401, 69999, 69997, 63408, 69993, 69995,
        ];

        private readonly Dictionary<uint, (long Open, long Close, List<uint> Args)> rowCache = new();

        public ActivityScheduleConfig LoadConfig()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "activity.json");

            if (!File.Exists(path))
            {
                var defaults = new ActivityScheduleConfig();
                TryWriteDefault(path, defaults);
                return defaults;
            }

            try
            {
                var json = File.ReadAllText(path);
                return JsonSerializer.Deserialize<ActivityScheduleConfig>(json) ?? new ActivityScheduleConfig();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "activity.json is malformed, falling back to defaults");
                return new ActivityScheduleConfig();
            }
        }

        private static void TryWriteDefault(string path, ActivityScheduleConfig config)
        {
            try
            {
                var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, json);
                Log.Information("Wrote default activity schedule to {Path}", path);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not write default activity.json");
            }
        }

        public List<ActivityWindow> Build()
        {
            ActivityScheduleConfig config = LoadConfig();
            var ids = (config.Ids is { Count: > 0 } ? config.Ids : DefaultActivityIds.ToList())
                .Distinct()
                .ToList();

            if (rowCache.Count == 0)
                LoadRows();

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string mode = (config.Mode ?? "always").Trim().ToLowerInvariant();

            var windows = new List<ActivityWindow>(ids.Count);

            switch (mode)
            {
                case "live":
                {
                    foreach (uint id in ids)
                    {
                        var row = GetRow(id);
                        windows.Add(new ActivityWindow(
                            id,
                            row.Open > 0 ? row.Open : DefaultOpen,
                            row.Close > 0 ? row.Close : Permanent,
                            row.Args));
                    }
                    break;
                }

                case "shift":
                {
                    long anchor = ParseAnchor(config.Anchor, now);
                    long reference = ReferenceTimestamp(ids);
                    long delta = anchor - reference;

                    foreach (uint id in ids)
                    {
                        var row = GetRow(id);
                        long open = (row.Open > 0 ? row.Open : DefaultOpen) + delta;
                        long close = (row.Close > 0 && row.Close < Permanent ? row.Close : row.Open + 21 * 86400) + delta;
                        if (close <= open) close = open + 21 * 86400;
                        windows.Add(new ActivityWindow(id, open, close, row.Args));
                    }
                    break;
                }

                case "rolling":
                {
                    int span = Math.Max(1, config.RollingDays) * 86400;
                    int count = ids.Count;

                    // The last activity in the list is the one open right now; earlier
                    // entries are rewound one period at a time so they can be revisited.
                    long newestStart = now - span;

                    for (int i = 0; i < count; i++)
                    {
                        uint id = ids[i];
                        var row = GetRow(id);
                        long open = newestStart - (long)(count - 1 - i) * span;
                        windows.Add(new ActivityWindow(id, open, open + span, row.Args));
                    }
                    break;
                }

                default: // always
                {
                    foreach (uint id in ids)
                    {
                        var row = GetRow(id);
                        windows.Add(new ActivityWindow(
                            id,
                            row.Open > 0 && row.Open < Permanent ? Math.Min(row.Open, now) : DefaultOpen,
                            Permanent,
                            row.Args));
                    }
                    break;
                }
            }

            Log.Information(
                "Activity schedule: mode={Mode}, {Count} activities, {Open} open now",
                mode, windows.Count, windows.Count(w => w.OpenTime <= now && now <= w.CloseTime));

            return windows;
        }

        public static bool IsOpen(ActivityWindow window, long now)
            => window.OpenTime <= now && now <= window.CloseTime;

        private (long Open, long Close, List<uint> Args) GetRow(uint id)
        {
            if (rowCache.TryGetValue(id, out var cached))
                return cached;

            Log.Warning("Activity {Id} is not present in ActivityListData", id);
            return (0, 0, []);
        }

        private void LoadRows()
        {
            try
            {
                foreach (ActivityListData row in tableService.GetTable<ActivityListData>())
                {
                    if (row.Id == 0) continue;
                    rowCache[row.Id] = (row.OpenTime, row.CloseTime, row.Args.ToList());
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not read ActivityListData; activity times fall back to defaults");
            }
        }

        /// <summary>Newest official close time among the published activities.</summary>
        private long ReferenceTimestamp(List<uint> ids)
        {
            long max = 0;
            foreach (uint id in ids)
            {
                if (!rowCache.TryGetValue(id, out var row)) continue;
                if (row.Close <= 0 || row.Close >= Permanent) continue;
                if (row.Close > max) max = row.Close;
            }

            return max > 0 ? max : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        private static long ParseAnchor(string? anchor, long fallback)
        {
            if (string.IsNullOrWhiteSpace(anchor))
                return fallback;

            if (DateTimeOffset.TryParse(anchor, out var parsed))
                return parsed.ToUnixTimeSeconds();

            Log.Warning("activity.json anchor '{Anchor}' is not a valid date", anchor);
            return fallback;
        }
    }
}
