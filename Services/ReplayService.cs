using Amazon.S3;
using Amazon.S3.Model;
using melee_tracker_capstone.Data;
using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace melee_tracker_capstone.Services
{
    public class ReplayService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IAmazonS3 _s3Client;

        private readonly RabbitMQPublisher _rabbitMQPublisher;
        public ReplayService(AppDbContext context, IConfiguration config, IAmazonS3 s3Client, RabbitMQPublisher rabbitMQPublisher) 
        {   
            _context = context;
            _config = config;
            _s3Client = s3Client;
            _rabbitMQPublisher = rabbitMQPublisher;
        }

        public async Task<ReplayResponse> UploadReplay(IFormFile file, Guid userId)
        {
            // 1. Stream .slp replay to s3 bucket
            var bucketName = _config["AWS:BucketName"];
            var replayId = Guid.NewGuid();
            var s3Key = $"replays/{userId}/{replayId}{Path.GetExtension(file.FileName)}";

            using var stream = file.OpenReadStream();

            var putRequest = new PutObjectRequest
            {
                BucketName = bucketName,
                Key = s3Key,
                InputStream = stream,
                ContentType = file.ContentType
            };

            await _s3Client.PutObjectAsync(putRequest);

            // 2. Create replay with status=pending
            var replay = new Replay
            {
                Id = replayId,
                UserId = userId,
                S3Key = s3Key,
                Status = ReplayStatus.Pending,
                UploadedAt = DateTime.UtcNow
            };

            _context.Replays.Add(replay);
            await _context.SaveChangesAsync();

            // 3. Publish job to RabbitMQ
            await _rabbitMQPublisher.PublishReplayJob(replayId, s3Key);

            // 4. Return the response
            return new ReplayResponse
            {
                Id = replay.Id,
                Status = replay.Status.ToString(),
                UploadedAt = replay.UploadedAt
            };
        }

        public async Task<List<ReplaySummary>> GetCompletedReplays(Guid userId)
        {
            return await _context.Replays
                .Where(r => r.UserId == userId && r.Status == ReplayStatus.Complete)
                .OrderByDescending(r => r.PlayedAt ?? r.UploadedAt)
                .Select(r => new ReplaySummary
                {
                    Id = r.Id,
                    StageId = r.StageId,
                    PlayedAt = r.PlayedAt,
                    LastFrame = r.LastFrame,
                    UploadedAt = r.UploadedAt,
                })
                .ToListAsync();
        }

        public async Task<Stream?> GetProcessedReplay(Guid replayId, Guid userId)
        {
            var replay = await _context.Replays
                .FirstOrDefaultAsync(r => r.Id == replayId && r.UserId == userId);

            if (replay == null || replay.ProcessedS3Key == null) return null;

            var response = await _s3Client.GetObjectAsync(_config["AWS:BucketName"], replay.ProcessedS3Key);
            return response.ResponseStream;
        }


            public async Task<AnalyticsResponse> GetAnalytics(Guid userId)
        {
            var response = new AnalyticsResponse();

            var connectCode = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.ConnectCode)
                .FirstOrDefaultAsync();

            if (string.IsNullOrWhiteSpace(connectCode)) return response;
            response.HasConnectCode = true;

            var replays = await _context.Replays
                .Where(r => r.UserId == userId && r.Status == ReplayStatus.Complete && r.ProcessedS3Key != null)
                .OrderBy(r => r.PlayedAt ?? r.UploadedAt)
                .ToListAsync();

            var byCharacter = new Dictionary<string, (int wins, int losses)>();
            var byOpponent = new Dictionary<string, (int wins, int losses)>();
            var byStage = new Dictionary<string, (int wins, int losses)>();
            var byWeek = new SortedDictionary<DateTime, (string label, int wins, int losses)>();

            double totalDamage = 0;
            int totalKills = 0;
            var neutralRates = new List<double>();
            var openingsPerKill = new List<double>();
            var damagePerOpening = new List<double>();

            foreach (var replay in replays)
            {
                ReplayGameResult? game;
                try
                {
                    using var s3Object = await _s3Client.GetObjectAsync(_config["AWS:BucketName"], replay.ProcessedS3Key);
                    using var document = await JsonDocument.ParseAsync(s3Object.ResponseStream);
                    game = ReplayAnalytics.ReadGame(document.RootElement, connectCode);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Analytics: could not read replay {replay.Id}: {ex.Message}");
                    game = null;
                }

                if (game == null)
                {
                    response.GamesSkipped++;
                    continue;
                }

                response.GamesAnalyzed++;
                totalDamage += game.Damage;
                totalKills += game.Kills;
                if (game.NeutralWinRate != null) neutralRates.Add(game.NeutralWinRate.Value);
                if (game.OpeningsPerKill != null) openingsPerKill.Add(game.OpeningsPerKill.Value);
                if (game.DamagePerOpening != null) damagePerOpening.Add(game.DamagePerOpening.Value);

                if (game.Won == null) continue; // stats still count, but no win or loss

                bool won = game.Won.Value;
                if (won) response.Wins++; else response.Losses++;

                AddResult(byCharacter, game.Character, won);
                AddResult(byOpponent, game.OpponentCharacter, won);
                AddResult(byStage, game.Stage, won);

                var (weekStart, label) = ReplayAnalytics.WeekOf(replay.PlayedAt ?? replay.UploadedAt);
                byWeek.TryGetValue(weekStart, out var week);
                byWeek[weekStart] = (label, week.wins + (won ? 1 : 0), week.losses + (won ? 0 : 1));
            }

            int games = response.GamesAnalyzed;
            response.WinRate = ReplayAnalytics.Percent(response.Wins, response.Wins + response.Losses);
            response.AvgDamage = games == 0 ? 0 : Math.Round(totalDamage / games, 1);
            response.AvgKills = games == 0 ? 0 : Math.Round((double)totalKills / games, 2);
            response.AvgNeutralWinRate = neutralRates.Count == 0 ? 0 : Math.Round(neutralRates.Average() * 100, 1);
            response.AvgOpeningsPerKill = openingsPerKill.Count == 0 ? 0 : Math.Round(openingsPerKill.Average(), 1);
            response.AvgDamagePerOpening = damagePerOpening.Count == 0 ? 0 : Math.Round(damagePerOpening.Average(), 1);

            response.ByCharacter = ReplayAnalytics.ToGroups(byCharacter).OrderByDescending(g => g.Games).ToList();
            response.ByOpponentCharacter = ReplayAnalytics.ToGroups(byOpponent).OrderByDescending(g => g.Games).ToList();
            response.ByStage = ReplayAnalytics.ToGroups(byStage).OrderByDescending(g => g.Games).ToList();

            foreach (var week in byWeek.Values)
            {
                int weekGames = week.wins + week.losses;
                response.ByWeek.Add(new WinLossGroup
                {
                    Name = week.label,
                    Games = weekGames,
                    Wins = week.wins,
                    Losses = week.losses,
                    WinRate = ReplayAnalytics.Percent(week.wins, weekGames),
                });
            }

            return response;
        }

        private static void AddResult(Dictionary<string, (int wins, int losses)> counts, string key, bool won)
        {
            counts.TryGetValue(key, out var current);
            counts[key] = won ? (current.wins + 1, current.losses) : (current.wins, current.losses + 1);
        }
    }
}
