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

            var set = new Set
            {
                UserId = userId,
                OpponentId = opponent.Id,
                RoundName = request.RoundName,
                BracketType = request.BracketType,
                ScoreUser = request.ScoreUser,
                ScoreOpponent = request.ScoreOpponent,
                Result = request.ScoreUser > request.ScoreOpponent ? ResultType.Win : ResultType.Loss,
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
