using melee_tracker_capstone.Data.Entities;

namespace melee_tracker_capstone.DTOs
{
    public class AdminUserSummary
    {
        public Guid Id { get; set; }
        public string Email { get; set; } = "";
        public string Role { get; set; } = "User";
        public string? ConnectCode { get; set; }
        public string? StartggPlayerId { get; set; }
        public DateTime CreatedAt { get; set; }
        public int SetCount { get; set; }
        public int ReplayCount { get; set; }
    }

    public class AdminSetSummary
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string UserEmail { get; set; } = "";
        public string OpponentTag { get; set; } = "";
        public string? TournamentName { get; set; }
        public string? RoundName { get; set; }
        public int? ScoreUser { get; set; }
        public int? ScoreOpponent { get; set; }
        public ResultType? Result { get; set; }
        public SourceType Source { get; set; }
        public DateTime PlayedAt { get; set; }
    }

    public class AdminReplaySummary
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string UserEmail { get; set; } = "";
        public ReplayStatus Status { get; set; }
        public int? StageId { get; set; }
        public DateTime? PlayedAt { get; set; }
        public DateTime UploadedAt { get; set; }
        public string? FailureReason { get; set; }
    }

    public class UpdateSetRequest
    {
        public string OpponentTag { get; set; } = "";
        public string? TournamentName { get; set; } // empty = no tournament
        public string? RoundName { get; set; }
        public ResultType? Result { get; set; }     // null = no result (friendlies)
        public int? ScoreUser { get; set; }         // both scores, or neither
        public int? ScoreOpponent { get; set; }
        public DateTime PlayedAt { get; set; }
    }
}
