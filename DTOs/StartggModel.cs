namespace melee_tracker_capstone.DTOs
{

    public class GqlResponse<T> { public T? Data { get; set; } }

    public class UserData { public UserNode? User { get; set; } }
    public class UserNode { public PlayerRef? Player { get; set; } }

    public class PlayerData { public PlayerNode? Player { get; set; } }
    public class PlayerNode { public SetConnection? Sets { get; set; } }
    public class SetConnection
    {
        public PageInfo? PageInfo { get; set; }
        public List<SetNode>? Nodes { get; set; }
    }
    public class PageInfo { public int TotalPages { get; set; } }

    public class SetNode
    {
        public long Id { get; set; }
        public string? FullRoundText { get; set; }
        public long? CompletedAt { get; set; }
        public EventNode? Event { get; set; }
        public List<SlotNode>? Slots { get; set; }
    }
    public class EventNode
    {
        public VideogameNode? Videogame { get; set; }
        public TournamentNode? Tournament { get; set; }
    }
    public class VideogameNode { public int Id { get; set; } }
    public class TournamentNode
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public long? StartAt { get; set; }
    }
    public class SlotNode
    {
        public EntrantNode? Entrant { get; set; }
        public StandingNode? Standing { get; set; }
    }
    public class EntrantNode
    {
        public long Id { get; set; }
        public List<ParticipantNode>? Participants { get; set; }
    }
    public class ParticipantNode { public PlayerRef? Player { get; set; } }
    public class PlayerRef
    {
        public long Id { get; set; }
        public string? GamerTag { get; set; }
    }
    public class StandingNode { public StatsNode? Stats { get; set; } }
    public class StatsNode { public ScoreNode? Score { get; set; } }
    public class ScoreNode { public int? Value { get; set; } }

    public class LinkStartggRequest { public string ProfileUrl { get; set; } = ""; }
    public class SyncResult
    {
        public int Imported { get; set; }
        public int Skipped { get; set; }
    }
}
