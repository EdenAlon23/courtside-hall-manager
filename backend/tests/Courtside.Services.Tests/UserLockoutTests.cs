using Courtside.Core.Entities;

namespace Courtside.Services.Tests;

public sealed class UserLockoutTests
{
    private static User NewUser() => new() { FullName = "Test", Email = "t@t.test", PasswordHash = "x" };

    [Fact]
    public void FifthFailedLogin_LocksAccount_For15Minutes()
    {
        var user = NewUser();
        var now = new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero);

        for (var i = 0; i < User.MaxFailedLogins; i++)
        {
            user.RegisterFailedLogin(now);
        }

        Assert.True(user.IsLockedOut(now));
        Assert.True(user.IsLockedOut(now.AddMinutes(14)));
        Assert.False(user.IsLockedOut(now.AddMinutes(16)));
    }

    [Fact]
    public void SuccessfulLogin_ResetsFailures()
    {
        var user = NewUser();
        var now = DateTimeOffset.UtcNow;
        user.RegisterFailedLogin(now);
        user.RegisterFailedLogin(now);

        user.RegisterSuccessfulLogin(now);

        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockoutEndUtc);
    }
}
