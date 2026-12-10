using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;
using melee_tracker_capstone.Services;

namespace MeleeTracker.Tests;

// Admin features (proposal F4.4: moderate or remove match records; deleting users).
// These users have no replays, so no S3 calls are made and the S3 client can be left out.
[TestClass]
public class AdminServiceTests
{
    private static AdminService CreateService(melee_tracker_capstone.Data.AppDbContext db)
    {
        return new AdminService(db, TestHelpers.CreateConfig(), null!, new SetService(db));
    }

    [TestMethod]
    public async Task DeleteUser_RemovesTheUserAndEverythingTheyOwn()
    {
        using var db = TestHelpers.CreateDb();
        var target = TestHelpers.AddUser(db, "delete-me@test.com");
        var other = TestHelpers.AddUser(db, "keep-me@test.com");
        TestHelpers.AddSet(db, target.Id, "Mango", DateTime.UtcNow, tournamentName: "Genesis");
        TestHelpers.AddSet(db, other.Id, "Zain", DateTime.UtcNow);

        var deleted = await CreateService(db).DeleteUserAsync(target.Id);

        Assert.IsTrue(deleted);
        Assert.IsFalse(db.Users.Any(u => u.Id == target.Id));
        Assert.IsFalse(db.Sets.Any(s => s.UserId == target.Id));
        Assert.IsFalse(db.Opponents.Any(o => o.UserId == target.Id));
        Assert.IsFalse(db.Tournaments.Any(t => t.UserId == target.Id));

        // The other user's data is untouched
        Assert.IsTrue(db.Users.Any(u => u.Id == other.Id));
        Assert.AreEqual(1, db.Sets.Count(s => s.UserId == other.Id));
    }

    [TestMethod]
    public async Task DeleteUser_UnknownUser_ReturnsFalse()
    {
        using var db = TestHelpers.CreateDb();

        var deleted = await CreateService(db).DeleteUserAsync(Guid.NewGuid());

        Assert.IsFalse(deleted);
    }

    [TestMethod]
    public async Task UpdateSet_ChangesTheSetsDetails()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var set = TestHelpers.AddSet(db, user.Id, "Mango", DateTime.UtcNow, ResultType.Win, 3, 1);

        var updated = await CreateService(db).UpdateSetAsync(set.Id, new UpdateSetRequest
        {
            OpponentTag = "Zain",
            TournamentName = "Genesis X2",
            RoundName = "Top 8",
            Result = ResultType.Loss,
            ScoreUser = 1,
            ScoreOpponent = 3,
            PlayedAt = new DateTime(2026, 3, 30, 12, 0, 0, DateTimeKind.Utc),
        });

        Assert.IsTrue(updated);
        var saved = db.Sets.Single(s => s.Id == set.Id);
        Assert.AreEqual(ResultType.Loss, saved.Result);
        Assert.AreEqual(1, saved.ScoreUser);
        Assert.AreEqual(3, saved.ScoreOpponent);
        Assert.AreEqual("Top 8", saved.RoundName);
        Assert.AreEqual("Zain", db.Opponents.Single(o => o.Id == saved.OpponentId).Tag);
        Assert.AreEqual("Genesis X2", db.Tournaments.Single(t => t.Id == saved.TournamentId).Name);
    }

    [TestMethod]
    public async Task UpdateSet_EmptyTournament_RemovesTheTournament()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var set = TestHelpers.AddSet(db, user.Id, "Mango", DateTime.UtcNow, tournamentName: "Genesis");

        await CreateService(db).UpdateSetAsync(set.Id, new UpdateSetRequest
        {
            OpponentTag = "Mango",
            TournamentName = "",
            PlayedAt = DateTime.UtcNow,
        });

        Assert.IsNull(db.Sets.Single(s => s.Id == set.Id).TournamentId);
    }

    [TestMethod]
    public async Task DeleteSet_RemovesOnlyThatSet()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var toDelete = TestHelpers.AddSet(db, user.Id, "Mango", DateTime.UtcNow);
        TestHelpers.AddSet(db, user.Id, "Zain", DateTime.UtcNow);

        var deleted = await CreateService(db).DeleteSetAsync(toDelete.Id);

        Assert.IsTrue(deleted);
        Assert.IsFalse(db.Sets.Any(s => s.Id == toDelete.Id));
        Assert.AreEqual(1, db.Sets.Count());
    }

    [TestMethod]
    public async Task DeleteSet_UnknownSet_ReturnsFalse()
    {
        using var db = TestHelpers.CreateDb();

        var deleted = await CreateService(db).DeleteSetAsync(Guid.NewGuid());

        Assert.IsFalse(deleted);
    }

    [TestMethod]
    public async Task GetUsers_IncludesEachUsersSetCount()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        TestHelpers.AddSet(db, user.Id, "Mango", DateTime.UtcNow);
        TestHelpers.AddSet(db, user.Id, "Zain", DateTime.UtcNow);

        var users = await CreateService(db).GetUsersAsync();

        Assert.AreEqual(1, users.Count);
        Assert.AreEqual(2, users[0].SetCount);
        Assert.AreEqual("User", users[0].Role);
    }
}
