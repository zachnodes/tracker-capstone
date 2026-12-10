using melee_tracker_capstone.Data;
using melee_tracker_capstone.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace MeleeTracker.Tests;

// Shared setup for the tests: a fresh in-memory database per test, and quick ways to add rows to it.
public static class TestHelpers
{
    // Each call gets its own empty database, so tests can't affect each other
    public static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            // The in-memory database doesn't support transactions; AdminService uses one, so ignore that warning
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AppDbContext(options);
    }

    public static IConfiguration CreateConfig()
    {
        var settings = new Dictionary<string, string?>
        {
            { "Jwt:Secret", "test-secret-that-is-long-enough-for-hmac-sha256-signing" },
            { "Jwt:Issuer", "test-issuer" },
            { "Jwt:Audience", "test-audience" },
            { "Jwt:ExpiryMinutes", "60" },
            { "AWS:BucketName", "test-bucket" },
        };

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

    public static User AddUser(AppDbContext db, string email, string? connectCode = null)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = "not-a-real-hash",
            CreatedAt = DateTime.UtcNow,
            ConnectCode = connectCode,
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    public static Set AddSet(AppDbContext db, Guid userId, string opponentTag, DateTime playedAt,
        ResultType? result = ResultType.Win, int? scoreUser = 3, int? scoreOpponent = 1, string? tournamentName = null)
    {
        var opponent = db.Opponents.FirstOrDefault(o => o.UserId == userId && o.Tag == opponentTag);
        if (opponent == null)
        {
            opponent = new Opponent { Id = Guid.NewGuid(), UserId = userId, Tag = opponentTag };
            db.Opponents.Add(opponent);
        }

        Tournament? tournament = null;
        if (tournamentName != null)
        {
            tournament = new Tournament
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = tournamentName,
                EventDate = DateOnly.FromDateTime(playedAt),
                Source = SourceType.Manual,
            };
            db.Tournaments.Add(tournament);
        }

        var set = new Set
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OpponentId = opponent.Id,
            Tournament = tournament,
            Result = result,
            ScoreUser = scoreUser,
            ScoreOpponent = scoreOpponent,
            PlayedAt = playedAt,
            Source = SourceType.Manual,
        };
        db.Sets.Add(set);
        db.SaveChanges();
        return set;
    }
}
