using Amazon.S3;
using melee_tracker_capstone.Data;
using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;
using Microsoft.EntityFrameworkCore;

namespace melee_tracker_capstone.Services
{
    // Everything here is only reachable through AdminController, which is admin-only
    public class AdminService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IAmazonS3 _s3Client;
        private readonly SetService _setService;

        public AdminService(AppDbContext context, IConfiguration config, IAmazonS3 s3Client, SetService setService)
        {
            _context = context;
            _config = config;
            _s3Client = s3Client;
            _setService = setService;
        }

        // ── Users ──────────────────────────────────────────────────────────

        public async Task<List<AdminUserSummary>> GetUsersAsync()
        {
            var query = from u in _context.Users
                        orderby u.CreatedAt descending
                        select new AdminUserSummary
                        {
                            Id = u.Id,
                            Email = u.Email,
                            Role = u.Role,
                            ConnectCode = u.ConnectCode,
                            StartggPlayerId = u.StartggPlayerId,
                            CreatedAt = u.CreatedAt,
                            SetCount = u.Sets.Count,
                            ReplayCount = u.Replays.Count,
                        };

            return await query.ToListAsync();
        }

        // Deletes the user and everything that belongs to them, including their replay files in S3.
        // Returns false if the user doesn't exist.
        public async Task<bool> DeleteUserAsync(Guid userId)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return false;

            var replays = await _context.Replays.Where(r => r.UserId == userId).ToListAsync();

            // Database rows first, all-or-nothing, in an order the foreign keys allow
            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                _context.Sets.RemoveRange(_context.Sets.Where(s => s.UserId == userId));
                _context.Tournaments.RemoveRange(_context.Tournaments.Where(t => t.UserId == userId));
                _context.Opponents.RemoveRange(_context.Opponents.Where(o => o.UserId == userId));
                _context.Replays.RemoveRange(replays);
                _context.PlayerProfiles.RemoveRange(_context.PlayerProfiles.Where(p => p.UserId == userId));
                _context.Users.Remove(user);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }

            // Then the S3 files. If one fails the user is still gone; the file is just left behind.
            foreach (var replay in replays)
            {
                await DeleteReplayFilesAsync(replay);
            }

            return true;
        }

        // ── Sets ───────────────────────────────────────────────────────────

        public async Task<List<AdminSetSummary>> GetSetsAsync()
        {
            var query = from s in _context.Sets
                        orderby s.PlayedAt descending
                        select new AdminSetSummary
                        {
                            Id = s.Id,
                            UserId = s.UserId,
                            UserEmail = s.User.Email,
                            OpponentTag = s.Opponent.Tag,
                            TournamentName = s.Tournament != null ? s.Tournament.Name : null,
                            RoundName = s.RoundName,
                            ScoreUser = s.ScoreUser,
                            ScoreOpponent = s.ScoreOpponent,
                            Result = s.Result,
                            Source = s.Source,
                            PlayedAt = s.PlayedAt,
                        };

            return await query.ToListAsync();
        }

        // Returns false if the set doesn't exist
        public async Task<bool> UpdateSetAsync(Guid setId, UpdateSetRequest request)
        {
            var set = await _context.Sets.FirstOrDefaultAsync(s => s.Id == setId);
            if (set == null) return false;

            // Opponents and tournaments belong to the set's owner, not the admin
            var opponent = await _setService.GetOrCreateOpponentAsync(set.UserId, request.OpponentTag.Trim());
            set.OpponentId = opponent.Id;

            var tournament = await _setService.GetOrCreateTournamentAsync(set.UserId, request.TournamentName, request.PlayedAt);
            if (tournament == null)
            {
                set.TournamentId = null;
                set.Tournament = null;
            }
            else
            {
                set.Tournament = tournament; // EF fills in TournamentId, even for a new tournament
            }

            set.RoundName = string.IsNullOrWhiteSpace(request.RoundName) ? null : request.RoundName.Trim();
            set.ScoreUser = request.ScoreUser;
            set.ScoreOpponent = request.ScoreOpponent;
            set.Result = request.Result;
            set.PlayedAt = request.PlayedAt.ToUniversalTime();

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteSetAsync(Guid setId)
        {
            var set = await _context.Sets.FirstOrDefaultAsync(s => s.Id == setId);
            if (set == null) return false;

            _context.Sets.Remove(set);
            await _context.SaveChangesAsync();
            return true;
        }

        // ── Replays ────────────────────────────────────────────────────────

        public async Task<List<AdminReplaySummary>> GetReplaysAsync()
        {
            var query = from r in _context.Replays
                        orderby r.UploadedAt descending
                        select new AdminReplaySummary
                        {
                            Id = r.Id,
                            UserId = r.UserId,
                            UserEmail = r.User.Email,
                            Status = r.Status,
                            StageId = r.StageId,
                            PlayedAt = r.PlayedAt,
                            UploadedAt = r.UploadedAt,
                            FailureReason = r.FailureReason,
                        };

            return await query.ToListAsync();
        }

        public async Task<bool> DeleteReplayAsync(Guid replayId)
        {
            var replay = await _context.Replays.FirstOrDefaultAsync(r => r.Id == replayId);
            if (replay == null) return false;

            _context.Replays.Remove(replay);
            await _context.SaveChangesAsync();

            await DeleteReplayFilesAsync(replay);
            return true;
        }

        // Removes both the raw .slp and the processed JSON from S3
        private async Task DeleteReplayFilesAsync(Replay replay)
        {
            var bucket = _config["AWS:BucketName"];
            var keys = new List<string?> { replay.S3Key, replay.ProcessedS3Key };

            foreach (var key in keys)
            {
                if (string.IsNullOrEmpty(key)) continue;
                try
                {
                    await _s3Client.DeleteObjectAsync(bucket, key);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Admin: could not delete S3 object {key}: {ex.Message}");
                }
            }
        }
    }
}
