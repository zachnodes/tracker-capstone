using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.Services;

namespace MeleeTracker.Tests;

// SetService.ValidateSet checks a manually added or edited set before it's saved.
// Replaces the proposal's password-rule unit tests (Unit Tests 1-2), since that rule was dropped.
[TestClass]
public class SetValidationTests
{
    [TestMethod]
    public void ValidWinWithScore_IsAccepted()
    {
        var error = SetService.ValidateSet("Mango", 3, 1, ResultType.Win);
        Assert.IsNull(error);
    }

    [TestMethod]
    public void FriendlyWithNoResultAndNoScore_IsAccepted()
    {
        var error = SetService.ValidateSet("Mango", null, null, null);
        Assert.IsNull(error);
    }

    [TestMethod]
    public void TiedScoreWithNoResult_IsAccepted()
    {
        var error = SetService.ValidateSet("Mango", 2, 2, null);
        Assert.IsNull(error);
    }

    [TestMethod]
    public void MissingOpponentTag_IsRejected()
    {
        var error = SetService.ValidateSet("   ", 3, 1, ResultType.Win);
        Assert.IsNotNull(error);
    }

    [TestMethod]
    public void OnlyOneScore_IsRejected()
    {
        var error = SetService.ValidateSet("Mango", 3, null, ResultType.Win);
        Assert.IsNotNull(error);
    }

    [TestMethod]
    public void NegativeScore_IsRejected()
    {
        var error = SetService.ValidateSet("Mango", -1, 2, ResultType.Loss);
        Assert.IsNotNull(error);
    }

    [TestMethod]
    public void TiedScoreWithAResult_IsRejected()
    {
        var error = SetService.ValidateSet("Mango", 2, 2, ResultType.Win);
        Assert.IsNotNull(error);
    }

    [TestMethod]
    public void ResultThatContradictsTheScore_IsRejected()
    {
        // 1-3 is a loss, so "Win" doesn't match
        var error = SetService.ValidateSet("Mango", 1, 3, ResultType.Win);
        Assert.IsNotNull(error);
    }
}
