using melee_tracker_capstone.Data.Entities;

namespace melee_tracker_capstone.DTOs
{
    public class SetSummary
    {
        public Guid Id { get; set; }
        public string OpponentTag { get; set; } = "";
        public string? TournamentName { get; set; }
        public string? RoundName { get; set; }
        public int? ScoreUser { get; set; }
        public int? ScoreOpponent { get; set; }
        public ResultType? Result { get; set; }
        public SourceType Source { get; set; }
        public DateTime PlayedAt { get; set; }
    }
}
