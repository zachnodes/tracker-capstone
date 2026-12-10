using melee_tracker_capstone.Data.Entities;

namespace melee_tracker_capstone.DTOs
{
    public class CreateSetRequest
    {
        public string OpponentTag { get; set; } = "";
        public string? TournamentName { get; set; } // empty = no tournament
        public ResultType? Result { get; set; }     // null = no result (friendlies)
        public int? ScoreUser { get; set; }         // both scores, or neither
        public int? ScoreOpponent { get; set; }
        public Guid? UserCharacterId { get; set; }
        public Guid? OpponentCharacterId { get; set; }
        public string? RoundName { get; set; }
        public BracketType? BracketType { get; set; }
        public string? Notes { get; set; }
        public DateTime PlayedAt { get; set; }
    }
}
