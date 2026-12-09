using melee_tracker_capstone.Data;
using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;
using Microsoft.EntityFrameworkCore;

namespace melee_tracker_capstone.Services;

public class StartggSyncService
{
    private readonly AppDbContext _context;
    private readonly StartggClient _startgg;
    private readonly SetService _setService;

    public StartggSyncService(AppDbContext context, StartggClient startgg, SetService setService)
    {
        _context = context;
        _startgg = startgg;
        _setService = setService;
    }

    public async Task<PlayerRef?> LinkAsync(Guid userId, string profileUrl)
    {
        var slug = ExtractSlug(profileUrl);
        if (slug == null) return null;

        var player = await _startgg.GetPlayerBySlugAsync(slug);
        if (player == null) return null;

        var user = await _context.Users.FindAsync(userId);
        if (user == null) return null;

        user.StartggPlayerId = player.Id.ToString();
        await _context.SaveChangesAsync();
        return player;
    }

    public async Task<SyncResult> SyncAsync(Guid userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null || user.StartggPlayerId == null)
            throw new InvalidOperationException("No start.gg account linked.");

        var myPlayerId = user.StartggPlayerId;
        var nodes = await _startgg.GetAllSetsAsync(long.Parse(myPlayerId));

        var existingSetIdList = await (from s in _context.Sets
                                       where s.UserId == userId && s.StartggSetId != null
                                       select s.StartggSetId!).ToListAsync();
        var existingSetIds = new HashSet<string>(existingSetIdList);

        var existingTournaments = await (from t in _context.Tournaments
                                         where t.UserId == userId && t.StartggTournamentId != null
                                         select t).ToListAsync();
        var tournamentByStartggId = new Dictionary<string, Tournament>();
        foreach (var t in existingTournaments)
            tournamentByStartggId[t.StartggTournamentId!] = t;

        var result = new SyncResult();

        foreach (var node in nodes)
        {
            var setId = node.Id.ToString();
            if (existingSetIds.Contains(setId))
            {
                result.Skipped++;
                continue;
            }

            var parsed = ParseSet(node, myPlayerId);
            if (parsed == null)
            {
                result.Skipped++;
                continue;
            }

            var tournamentKey = node.Event!.Tournament!.Id.ToString();
            if (!tournamentByStartggId.TryGetValue(tournamentKey, out var tournament))
            {
                var startAt = node.Event.Tournament.StartAt ?? node.CompletedAt!.Value;
                tournament = new Tournament
                {
                    UserId = userId,
                    Name = node.Event.Tournament.Name ?? "Unknown tournament",
                    EventDate = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(startAt).UtcDateTime),
                    StartggTournamentId = tournamentKey,
                    Source = SourceType.Startgg
                };
                _context.Tournaments.Add(tournament);
                tournamentByStartggId[tournamentKey] = tournament;
            }

            var opponent = await _setService.GetOrCreateOpponentAsync(userId, parsed.OpponentTag);

            _context.Sets.Add(new Set
            {
                UserId = userId,
                Tournament = tournament,
                OpponentId = opponent.Id,
                RoundName = node.FullRoundText,
                BracketType = ParseBracket(node.FullRoundText),
                ScoreUser = parsed.ScoreUser,
                ScoreOpponent = parsed.ScoreOpponent,
                Result = parsed.ScoreUser > parsed.ScoreOpponent ? ResultType.Win : ResultType.Loss,
                PlayedAt = DateTimeOffset.FromUnixTimeSeconds(node.CompletedAt!.Value).UtcDateTime,
                Source = SourceType.Startgg,
                StartggSetId = setId
            });

            existingSetIds.Add(setId);
            result.Imported++;
        }

        user.StartggLastSyncedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return result;
    }

    private class ParsedSet
    {
        public string OpponentTag { get; set; } = "";
        public int ScoreUser { get; set; }
        public int ScoreOpponent { get; set; }
    }

    private static ParsedSet? ParseSet(SetNode node, string myPlayerId)
    {
        if (node.Event?.Videogame?.Id != 1) return null;
        if (node.Event.Tournament == null || node.CompletedAt == null) return null;
        if (node.Slots == null || node.Slots.Count != 2) return null;

        SlotNode? mine = null;
        SlotNode? theirs = null;

        foreach (var slot in node.Slots)
        {
            var participants = slot.Entrant?.Participants;
            if (participants == null || participants.Count != 1) return null; // skips doubles

            if (participants[0].Player?.Id.ToString() == myPlayerId) mine = slot;
            else theirs = slot;
        }

        if (mine == null || theirs == null) return null;

        var myScore = mine.Standing?.Stats?.Score?.Value;
        var theirScore = theirs.Standing?.Stats?.Score?.Value;
        var tag = theirs.Entrant!.Participants![0].Player?.GamerTag;

        if (myScore == null || theirScore == null) return null;
        if (myScore < 0 || theirScore < 0) return null; // DQs
        if (myScore == theirScore) return null;
        if (string.IsNullOrWhiteSpace(tag)) return null;

        return new ParsedSet
        {
            OpponentTag = tag.Trim(),
            ScoreUser = myScore.Value,
            ScoreOpponent = theirScore.Value
        };
    }

    private static BracketType? ParseBracket(string? round)
    {
        if (round == null) return null;
        if (round.StartsWith("Winners")) return BracketType.Winners;
        if (round.StartsWith("Losers")) return BracketType.Losers;
        if (round.StartsWith("Grand Final")) return BracketType.GrandFinals;
        return null;
    }

    private static string? ExtractSlug(string url)
    {
        const string marker = "user/";
        var index = url.IndexOf(marker);
        if (index < 0) return null;

        var rest = url.Substring(index + marker.Length);
        var end = rest.IndexOfAny(new[] { '/', '?', '#' });
        if (end >= 0) rest = rest.Substring(0, end);

        return rest.Length == 0 ? null : marker + rest;
    }
}