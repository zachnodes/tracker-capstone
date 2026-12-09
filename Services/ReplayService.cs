using Amazon.S3;
using Amazon.S3.Model;
using melee_tracker_capstone.Data;
using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;
using Microsoft.EntityFrameworkCore;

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

        public async Task<Stream> GetProcessedReplay(Guid replayId, Guid userId)
        {
            var replay = await _context.Replays
                .FirstOrDefaultAsync(r => r.Id == replayId && r.UserId == userId);

            if (replay == null || replay.ProcessedS3Key == null) return null;

            var response = await _s3Client.GetObjectAsync(_config["AWS:BucketName"], replay.ProcessedS3Key);
            return response.ResponseStream;
        }


    }
}
