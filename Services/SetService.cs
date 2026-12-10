using melee_tracker_capstone.Data;
using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;
using Microsoft.EntityFrameworkCore;

namespace melee_tracker_capstone.Services
{
    public class SetService
    {
        private readonly AppDbContext _context;

        public SetService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<SetSummary>> GetSetsAsync(Guid userId)
        {
            var query = from s in _context.Sets
                        where s.UserId == userId
                        orderby s.PlayedAt descending
                        select new SetSummary
                        {
                            Id = s.Id,
                            OpponentTag = s.Opponent.Tag,
                            TournamentName = s.Tournament != null ? s.Tournament.Name : null,
                            RoundName = s.RoundName,
                            ScoreUser = s.ScoreUser,
                            ScoreOpponent = s.ScoreOpponent,
                            Result = s.Result,
                            Source = s.Source,
                            PlayedAt = s.PlayedAt
                        };

            return await query.ToListAsync();
        }

        public async Task<Guid> CreateManualSetAsync(Guid userId, CreateSetRequest request)
        {
            var tag = request.OpponentTag.Trim();

            var opponent = await GetOrCreateOpponentAsync(userId, tag);
            var tournament = await GetOrCreateTournamentAsync(userId, request.TournamentName, request.PlayedAt);

            var set = new Set
            {
                UserId = userId,
                OpponentId = opponent.Id,
                Tournament = tournament,
                RoundName = string.IsNullOrWhiteSpace(request.RoundName) ? null : request.RoundName.Trim(),
                BracketType = request.BracketType,
                ScoreUser = request.ScoreUser,
                ScoreOpponent = request.ScoreOpponent,
                Result = request.Result,
                UserCharacterId = request.UserCharacterId,
                OpponentCharacterId = request.OpponentCharacterId,
                PlayedAt = request.PlayedAt.ToUniversalTime(),
                Source = SourceType.Manual,
                Notes = request.Notes
            };

            _context.Sets.Add(set);
            await _context.SaveChangesAsync();
            return set.Id;
        }

        // Checks a manually entered or edited set. Returns null if it's fine, or a message for the user.
        public static string? ValidateSet(string? opponentTag, int? scoreUser, int? scoreOpponent, ResultType? result)
        {
            if (string.IsNullOrWhiteSpace(opponentTag))
                return "Opponent tag is required.";

            if (scoreUser.HasValue != scoreOpponent.HasValue)
                return "Enter both scores, or leave both empty.";

            if (scoreUser < 0 || scoreOpponent < 0)
                return "Scores can't be negative.";

            if (scoreUser.HasValue && result.HasValue)
            {
                if (scoreUser == scoreOpponent)
                    return "A set with a result can't be tied. Choose \"No result\" for a tie.";
                bool scoreSaysWin = scoreUser > scoreOpponent;
                if (scoreSaysWin != (result == ResultType.Win))
                    return "The result doesn't match the score.";
            }

            return null;
        }

        // Finds the user's tournament by name, or creates a manual one. Empty name = no tournament.
        public async Task<Tournament?> GetOrCreateTournamentAsync(Guid userId, string? name, DateTime playedAt)
        {
            var tournamentName = name?.Trim();
            if (string.IsNullOrEmpty(tournamentName)) return null;

            var tournament = await _context.Tournaments
                .FirstOrDefaultAsync(t => t.UserId == userId && t.Name == tournamentName);
            if (tournament != null) return tournament;

            tournament = new Tournament
            {
                UserId = userId,
                Name = tournamentName,
                EventDate = DateOnly.FromDateTime(playedAt),
                Source = SourceType.Manual,
            };
            _context.Tournaments.Add(tournament);
            return tournament;
        }

        public async Task<Opponent> GetOrCreateOpponentAsync(Guid userId, string tag)
        {
            var query = from o in _context.Opponents
                        where o.UserId == userId && o.Tag == tag
                        select o;

            var opponent = await query.FirstOrDefaultAsync();
            if (opponent != null) return opponent;

            opponent = new Opponent { UserId = userId, Tag = tag };
            _context.Opponents.Add(opponent);
            await _context.SaveChangesAsync();
            return opponent;
        }
    }
}
