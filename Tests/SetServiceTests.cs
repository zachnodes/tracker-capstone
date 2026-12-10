using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;
using melee_tracker_capstone.Services;

namespace MeleeTracker.Tests;

// Proposal Unit Test 3: "Validate match creation logic"
[TestClass]
public class SetServiceTests
{
    [TestMethod]
    public async Task CreateManualSet_SavesAManualSetWithTheGivenDetails()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var service = new SetService(db);

        var request = new CreateSetRequest
        {
            OpponentTag = "  Mango  ",
            TournamentName = "Sunday Local #41",
            RoundName = "Losers Round 1",
            Result = ResultType.Win,
            ScoreUser = 3,
            ScoreOpponent = 1,
            PlayedAt = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc),
        };

        var id = await service.CreateManualSetAsync(user.Id, request);

        var set = db.Sets.Single(s => s.Id == id);
        Assert.AreEqual(SourceType.Manual, set.Source);
        Assert.AreEqual(ResultType.Win, set.Result);
        Assert.AreEqual(3, set.ScoreUser);
        Assert.AreEqual(1, set.ScoreOpponent);
        Assert.AreEqual("Losers Round 1", set.RoundName);
        Assert.AreEqual("Mango", db.Opponents.Single(o => o.Id == set.OpponentId).Tag); // tag is trimmed
        Assert.AreEqual("Sunday Local #41", db.Tournaments.Single(t => t.Id == set.TournamentId).Name);
    }

    [TestMethod]
    public async Task CreateManualSet_Friendly_SavesNoResultNoScoreAndNoTournament()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var service = new SetService(db);

        var id = await service.CreateManualSetAsync(user.Id, new CreateSetRequest
        {
            OpponentTag = "Jules",
            PlayedAt = DateTime.UtcNow,
        });

        var set = db.Sets.Single(s => s.Id == id);
        Assert.IsNull(set.Result);
        Assert.IsNull(set.ScoreUser);
        Assert.IsNull(set.ScoreOpponent);
        Assert.IsNull(set.TournamentId);
    }

    [TestMethod]
    public async Task CreateManualSet_ReusesTheSameOpponentAndTournament()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var service = new SetService(db);

        for (int i = 0; i < 2; i++)
        {
            await service.CreateManualSetAsync(user.Id, new CreateSetRequest
            {
                OpponentTag = "Mango",
                TournamentName = "Sunday Local #41",
                Result = ResultType.Loss,
                ScoreUser = 1,
                ScoreOpponent = 3,
                PlayedAt = DateTime.UtcNow,
            });
        }

        Assert.AreEqual(2, db.Sets.Count());
        Assert.AreEqual(1, db.Opponents.Count());
        Assert.AreEqual(1, db.Tournaments.Count());
    }

    [TestMethod]
    public async Task GetSets_ReturnsOnlyThatUsersSets_NewestFirst()
    {
        using var db = TestHelpers.CreateDb();
        var me = TestHelpers.AddUser(db, "me@test.com");
        var someoneElse = TestHelpers.AddUser(db, "other@test.com");
        TestHelpers.AddSet(db, me.Id, "Older", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        TestHelpers.AddSet(db, me.Id, "Newer", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        TestHelpers.AddSet(db, someoneElse.Id, "NotMine", new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc));

        var sets = await new SetService(db).GetSetsAsync(me.Id);

        Assert.AreEqual(2, sets.Count);
        Assert.AreEqual("Newer", sets[0].OpponentTag);
        Assert.AreEqual("Older", sets[1].OpponentTag);
    }
}
