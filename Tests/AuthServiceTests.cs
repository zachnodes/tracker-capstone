using System.IdentityModel.Tokens.Jwt;
using melee_tracker_capstone.DTOs;
using melee_tracker_capstone.Services;

namespace MeleeTracker.Tests;

// Registration, login and connect codes.
// Includes the proposal's Security Test 3 idea: passwords are stored hashed, never as plain text.
[TestClass]
public class AuthServiceTests
{
    private const string Password = "Password1!";

    [TestMethod]
    public async Task Register_StoresAHashedPassword_NotThePlainText()
    {
        using var db = TestHelpers.CreateDb();
        var service = new AuthService(db, TestHelpers.CreateConfig());

        await service.Register(new RegisterRequest { Email = "new@test.com", Password = Password });

        var user = db.Users.Single(u => u.Email == "new@test.com");
        Assert.AreNotEqual(Password, user.PasswordHash);
        Assert.IsTrue(BCrypt.Net.BCrypt.Verify(Password, user.PasswordHash));
    }

    [TestMethod]
    public async Task Register_NewAccountsGetTheUserRole()
    {
        using var db = TestHelpers.CreateDb();
        var service = new AuthService(db, TestHelpers.CreateConfig());

        var result = await service.Register(new RegisterRequest { Email = "new@test.com", Password = Password });

        Assert.AreEqual("User", db.Users.Single().Role);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        Assert.AreEqual("User", token.Claims.Single(c => c.Type == "role").Value);
    }

    [TestMethod]
    public async Task Register_DuplicateEmail_ReturnsNull()
    {
        using var db = TestHelpers.CreateDb();
        var service = new AuthService(db, TestHelpers.CreateConfig());
        await service.Register(new RegisterRequest { Email = "taken@test.com", Password = Password });

        var second = await service.Register(new RegisterRequest { Email = "taken@test.com", Password = Password });

        Assert.IsNull(second);
        Assert.AreEqual(1, db.Users.Count());
    }

    [TestMethod]
    public async Task Login_CorrectPassword_ReturnsAToken()
    {
        using var db = TestHelpers.CreateDb();
        var service = new AuthService(db, TestHelpers.CreateConfig());
        await service.Register(new RegisterRequest { Email = "player@test.com", Password = Password });

        var result = await service.Login(new LoginRequest { Email = "player@test.com", Password = Password });

        Assert.IsNotNull(result);
        Assert.IsFalse(string.IsNullOrEmpty(result.Token));
    }

    [TestMethod]
    public async Task Login_WrongPassword_ReturnsNull()
    {
        using var db = TestHelpers.CreateDb();
        var service = new AuthService(db, TestHelpers.CreateConfig());
        await service.Register(new RegisterRequest { Email = "player@test.com", Password = Password });

        var result = await service.Login(new LoginRequest { Email = "player@test.com", Password = "Password" });

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task SetConnectCode_SavesItInCapitals()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var service = new AuthService(db, TestHelpers.CreateConfig());

        var error = await service.SetConnectCodeAsync(user.Id, "zed#123");

        Assert.IsNull(error);
        Assert.AreEqual("ZED#123", db.Users.Single().ConnectCode);
    }

    [TestMethod]
    public async Task SetConnectCode_BadFormat_IsRejected()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com");
        var service = new AuthService(db, TestHelpers.CreateConfig());

        var error = await service.SetConnectCodeAsync(user.Id, "not a code");

        Assert.IsNotNull(error);
        Assert.IsNull(db.Users.Single().ConnectCode);
    }

    [TestMethod]
    public async Task SetConnectCode_UsedByAnotherAccount_IsRejected()
    {
        using var db = TestHelpers.CreateDb();
        TestHelpers.AddUser(db, "first@test.com", connectCode: "ZED#123");
        var second = TestHelpers.AddUser(db, "second@test.com");
        var service = new AuthService(db, TestHelpers.CreateConfig());

        var error = await service.SetConnectCodeAsync(second.Id, "ZED#123");

        Assert.IsNotNull(error);
    }

    [TestMethod]
    public async Task SetConnectCode_Empty_ClearsTheCode()
    {
        using var db = TestHelpers.CreateDb();
        var user = TestHelpers.AddUser(db, "player@test.com", connectCode: "ZED#123");
        var service = new AuthService(db, TestHelpers.CreateConfig());

        var error = await service.SetConnectCodeAsync(user.Id, "");

        Assert.IsNull(error);
        Assert.IsNull(db.Users.Single().ConnectCode);
    }
}
