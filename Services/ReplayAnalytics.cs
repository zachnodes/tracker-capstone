using System.Globalization;
using System.Text.Json;
using melee_tracker_capstone.DTOs;

namespace melee_tracker_capstone.Services
{
    // Reads one processed replay file ({ settings, stats, frames }) and works out
    // the numbers analytics needs for the user's side of the game.
    public class ReplayGameResult
    {
        public string Character { get; set; } = "Unknown";
        public string OpponentCharacter { get; set; } = "Unknown";
        public string Stage { get; set; } = "Unknown";
        public bool? Won { get; set; } // null when the winner can't be worked out
        public double Damage { get; set; }
        public int Kills { get; set; }
        public double? NeutralWinRate { get; set; }
        public double? OpeningsPerKill { get; set; }
        public double? DamagePerOpening { get; set; }
    }

    public static class ReplayAnalytics
    {
        // Slippi external character IDs, in order (0 = Captain Falcon ... 25 = Ganondorf)
        private static readonly string[] CharacterNames =
        {
            "Captain Falcon", "Donkey Kong", "Fox", "Mr. Game & Watch", "Kirby", "Bowser",
            "Link", "Luigi", "Mario", "Marth", "Mewtwo", "Ness", "Peach", "Pikachu",
            "Ice Climbers", "Jigglypuff", "Samus", "Yoshi", "Zelda", "Sheik", "Falco",
            "Young Link", "Dr. Mario", "Roy", "Pichu", "Ganondorf",
        };

        private static readonly Dictionary<int, string> StageNames = new()
        {
            { 2, "Fountain of Dreams" },
            { 3, "Pokémon Stadium" },
            { 8, "Yoshi's Story" },
            { 28, "Dream Land N64" },
            { 31, "Battlefield" },
            { 32, "Final Destination" },
        };

        public static string CharacterName(int? id)
        {
            if (id == null || id < 0 || id >= CharacterNames.Length) return "Unknown";
            return CharacterNames[id.Value];
        }

        public static string StageName(int? id)
        {
            if (id == null) return "Unknown";
            return StageNames.TryGetValue(id.Value, out var name) ? name : $"Stage {id}";
        }

        public static bool SameConnectCode(string? a, string? b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        // Returns null if the user's connect code isn't one of the players in this game
        public static ReplayGameResult? ReadGame(JsonElement root, string connectCode)
        {
            if (!root.TryGetProperty("settings", out var settings)) return null;
            if (!settings.TryGetProperty("players", out var players)) return null;

            // Find which slot in the players list is the user
            int userSlot = -1;
            int slot = 0;
            foreach (var player in players.EnumerateArray())
            {
                if (SameConnectCode(GetString(player, "connectCode"), connectCode))
                {
                    userSlot = slot;
                }
                slot++;
            }
            if (userSlot == -1 || slot < 2) return null;

            int opponentSlot = userSlot == 0 ? 1 : 0;
            var userPlayer = players[userSlot];
            var opponentPlayer = players[opponentSlot];
            int userPlayerIndex = GetInt(userPlayer, "playerIndex") ?? userSlot;

            var result = new ReplayGameResult
            {
                Character = CharacterName(GetInt(userPlayer, "characterId")),
                OpponentCharacter = CharacterName(GetInt(opponentPlayer, "characterId")),
                Stage = StageName(GetInt(settings, "stageId")),
                Won = WorkOutWinner(root, userSlot, opponentSlot),
            };

            // Slippi's overall stats: one entry per player, matched by playerIndex
            if (root.TryGetProperty("stats", out var stats) && stats.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in stats.EnumerateArray())
                {
                    if (GetInt(entry, "playerIndex") != userPlayerIndex) continue;

                    result.Damage = GetDouble(entry, "totalDamage") ?? 0;
                    result.Kills = GetInt(entry, "killCount") ?? 0;
                    result.NeutralWinRate = GetRatio(entry, "neutralWinRatio");
                    result.OpeningsPerKill = GetRatio(entry, "openingsPerKill");
                    result.DamagePerOpening = GetRatio(entry, "damagePerOpening");
                }
            }

            return result;
        }

        // Slippi's stats don't say who won, so use the last frame:
        // more stocks left wins; on a timeout with equal stocks, lower percent wins.
        private static bool? WorkOutWinner(JsonElement root, int userSlot, int opponentSlot)
        {
            if (!root.TryGetProperty("frames", out var frames)) return null;
            int frameCount = frames.GetArrayLength();
            if (frameCount == 0) return null;

            var lastFrame = frames[frameCount - 1];
            if (!lastFrame.TryGetProperty("players", out var framePlayers)) return null;
            if (framePlayers.GetArrayLength() <= Math.Max(userSlot, opponentSlot)) return null;

            var user = framePlayers[userSlot];
            var opponent = framePlayers[opponentSlot];
            if (user.ValueKind != JsonValueKind.Object || opponent.ValueKind != JsonValueKind.Object) return null;

            int userStocks = GetInt(user, "stocksRemaining") ?? 0;
            int opponentStocks = GetInt(opponent, "stocksRemaining") ?? 0;
            if (userStocks != opponentStocks) return userStocks > opponentStocks;

            double userPercent = GetDouble(user, "percent") ?? 0;
            double opponentPercent = GetDouble(opponent, "percent") ?? 0;
            if (userPercent != opponentPercent) return userPercent < opponentPercent;

            return null;
        }

        // Week label: the Monday the game's week starts on, e.g. "Dec 1"
        public static (DateTime start, string label) WeekOf(DateTime date)
        {
            int daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
            var start = date.Date.AddDays(-daysSinceMonday);
            return (start, start.ToString("MMM d", CultureInfo.InvariantCulture));
        }

        public static List<WinLossGroup> ToGroups(Dictionary<string, (int wins, int losses)> counts)
        {
            var groups = new List<WinLossGroup>();
            foreach (var pair in counts)
            {
                int games = pair.Value.wins + pair.Value.losses;
                groups.Add(new WinLossGroup
                {
                    Name = pair.Key,
                    Games = games,
                    Wins = pair.Value.wins,
                    Losses = pair.Value.losses,
                    WinRate = Percent(pair.Value.wins, games),
                });
            }
            return groups;
        }

        public static double Percent(int part, int total)
        {
            if (total == 0) return 0;
            return Math.Round(part * 100.0 / total, 1);
        }

        private static string? GetString(JsonElement element, string name)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                return value.GetString();
            return null;
        }

        private static int? GetInt(JsonElement element, string name)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number)
                return (int)value.GetDouble();
            return null;
        }

        private static double? GetDouble(JsonElement element, string name)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number)
                return value.GetDouble();
            return null;
        }

        private static double? GetRatio(JsonElement element, string name)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object)
                return GetDouble(value, "ratio");
            return null;
        }
    }
}
