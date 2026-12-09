namespace melee_tracker_capstone.DTOs
{
    public class AnalyticsResponse
    {
        // False when the user has no connect code saved, so no replays could be matched to them
        public bool HasConnectCode { get; set; }

        public int GamesAnalyzed { get; set; }
        public int GamesSkipped { get; set; } // replays the user's connect code wasn't found in
        public int Wins { get; set; }
        public int Losses { get; set; }
        public double WinRate { get; set; }

        // Averages per game, from the user's side of Slippi's stats
        public double AvgDamage { get; set; }
        public double AvgKills { get; set; }
        public double AvgNeutralWinRate { get; set; } // 0-100
        public double AvgOpeningsPerKill { get; set; }
        public double AvgDamagePerOpening { get; set; }

        public List<WinLossGroup> ByCharacter { get; set; } = new();
        public List<WinLossGroup> ByOpponentCharacter { get; set; } = new();
        public List<WinLossGroup> ByStage { get; set; } = new();
        public List<WinLossGroup> ByWeek { get; set; } = new();
    }

    public class WinLossGroup
    {
        public string Name { get; set; } = "";
        public int Games { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public double WinRate { get; set; }
    }
}
