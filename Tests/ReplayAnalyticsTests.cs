using System.Text.Json;
using melee_tracker_capstone.Services;

namespace MeleeTracker.Tests;

// ReplayAnalytics reads one processed replay ({ settings, stats, frames }) for the analytics page.
// Includes the proposal's Unit Test 4: "Validate statistics calculation" (Win, Loss, Win -> 66%).
[TestClass]
public class ReplayAnalyticsTests
{
    // A small fake processed replay: Fox (player 1) vs Falco (player 2) on Battlefield.
    // The last frame's stocks and percents decide who won.
    private static JsonElement BuildGame(string p1Code, string p2Code, int p1Stocks, int p2Stocks, int p1Percent = 0, int p2Percent = 0)
    {
        string json = $$"""
        {
          "settings": {
            "stageId": 31,
            "players": [
              { "playerIndex": 0, "characterId": 2, "connectCode": "{{p1Code}}" },
              { "playerIndex": 1, "characterId": 20, "connectCode": "{{p2Code}}" }
            ]
          },
          "stats": [
            {
              "playerIndex": 0, "totalDamage": 250.5, "killCount": 3,
              "neutralWinRatio": { "count": 11, "total": 20, "ratio": 0.55 },
              "openingsPerKill": { "count": 10, "total": 3, "ratio": 3.3 },
              "damagePerOpening": { "count": 250, "total": 10, "ratio": 25.0 }
            },
            {
              "playerIndex": 1, "totalDamage": 180, "killCount": 2,
              "neutralWinRatio": { "count": 9, "total": 20, "ratio": 0.45 }
            }
          ],
          "frames": [
            { "frame": 0, "players": [ { "stocksRemaining": 4, "percent": 0 }, { "stocksRemaining": 4, "percent": 0 } ] },
            { "frame": 1, "players": [ { "stocksRemaining": {{p1Stocks}}, "percent": {{p1Percent}} }, { "stocksRemaining": {{p2Stocks}}, "percent": {{p2Percent}} } ] }
          ]
        }
        """;

        return JsonDocument.Parse(json).RootElement.Clone();
    }

    [TestMethod]
    public void ReadGame_FindsTheUserByConnectCode_IgnoringCapitals()
    {
        var game = BuildGame("ZED#123", "PHIL#591", 2, 0);

        var result = ReplayAnalytics.ReadGame(game, "zed#123");

        Assert.IsNotNull(result);
        Assert.AreEqual("Fox", result.Character);
        Assert.AreEqual("Falco", result.OpponentCharacter);
        Assert.AreEqual("Battlefield", result.Stage);
    }

    [TestMethod]
    public void ReadGame_WorksWhenTheUserIsPlayerTwo()
    {
        var game = BuildGame("PHIL#591", "ZED#123", 2, 0);

        var result = ReplayAnalytics.ReadGame(game, "ZED#123");

        Assert.IsNotNull(result);
        Assert.AreEqual("Falco", result.Character);
        Assert.AreEqual("Fox", result.OpponentCharacter);
        Assert.AreEqual(180.0, result.Damage);
        Assert.AreEqual(2, result.Kills);
        Assert.IsFalse(result.Won); // player 1 had more stocks left
    }

    [TestMethod]
    public void ReadGame_ReturnsNull_WhenTheConnectCodeIsNotInTheGame()
    {
        var game = BuildGame("AAA#111", "BBB#222", 2, 0);

        var result = ReplayAnalytics.ReadGame(game, "ZED#123");

        Assert.IsNull(result);
    }

    [TestMethod]
    public void ReadGame_MoreStocksLeft_IsAWin()
    {
        var result = ReplayAnalytics.ReadGame(BuildGame("ZED#123", "PHIL#591", 2, 0), "ZED#123");
        Assert.IsTrue(result!.Won);
    }

    [TestMethod]
    public void ReadGame_Timeout_LowerPercentWins()
    {
        // Same stocks left, so the lower percent wins
        var result = ReplayAnalytics.ReadGame(BuildGame("ZED#123", "PHIL#591", 2, 2, 40, 90), "ZED#123");
        Assert.IsTrue(result!.Won);
    }

    [TestMethod]
    public void ReadGame_UsesTheUsersOwnStats()
    {
        var result = ReplayAnalytics.ReadGame(BuildGame("ZED#123", "PHIL#591", 2, 0), "ZED#123");

        Assert.AreEqual(250.5, result!.Damage);
        Assert.AreEqual(3, result.Kills);
        Assert.AreEqual(0.55, result.NeutralWinRate);
        Assert.AreEqual(3.3, result.OpeningsPerKill);
        Assert.AreEqual(25.0, result.DamagePerOpening);
    }

    [TestMethod]
    public void Percent_WinLossWin_Is66Point7()
    {
        // 2 wins out of 3 games
        Assert.AreEqual(66.7, ReplayAnalytics.Percent(2, 3));
    }

    [TestMethod]
    public void Percent_NoGames_IsZero()
    {
        Assert.AreEqual(0.0, ReplayAnalytics.Percent(0, 0));
    }

    [TestMethod]
    public void CharacterAndStageNames_AreLookedUpById()
    {
        Assert.AreEqual("Fox", ReplayAnalytics.CharacterName(2));
        Assert.AreEqual("Unknown", ReplayAnalytics.CharacterName(null));
        Assert.AreEqual("Unknown", ReplayAnalytics.CharacterName(99));
        Assert.AreEqual("Final Destination", ReplayAnalytics.StageName(32));
        Assert.AreEqual("Stage 999", ReplayAnalytics.StageName(999));
    }

    [TestMethod]
    public void WeekOf_StartsOnMonday()
    {
        // Wednesday December 9, 2026 is in the week starting Monday December 7
        var (start, label) = ReplayAnalytics.WeekOf(new DateTime(2026, 12, 9));

        Assert.AreEqual(new DateTime(2026, 12, 7), start);
        Assert.AreEqual("Dec 7", label);
    }
}
