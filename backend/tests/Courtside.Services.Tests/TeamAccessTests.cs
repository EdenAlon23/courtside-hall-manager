using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Services.Teams;

namespace Courtside.Services.Tests;

/// <summary>docs/api-contracts/demo-privacy.md: for a demo account only the demo teams exist; real accounts keep their access.</summary>
public sealed class TeamAccessTests
{
    private static readonly User DemoCoach = NewUser("coach@courtside.demo");
    private static readonly User RealCoach = NewUser("coach@example.test");
    private static readonly CurrentUser DemoAdmin = new(Guid.NewGuid(), UserRole.Admin, IsSharedDemo: true);
    private static readonly CurrentUser RealAdmin = new(Guid.NewGuid(), UserRole.Admin);

    private static User NewUser(string email) => new() { Id = Guid.NewGuid(), FullName = "x", Email = email, PasswordHash = "x", Role = UserRole.Coach };

    private static Team TeamOf(User coach, bool coachLoaded = true) =>
        new() { Id = Guid.NewGuid(), Name = "x", CoachUserId = coach.Id, Coach = coachLoaded ? coach : null };

    private static Player PlayerOn(params Team[] teams)
    {
        var player = new Player { Id = Guid.NewGuid(), FullName = "x", PhoneE164 = "+972521234567" };
        foreach (var team in teams)
        {
            player.Memberships.Add(new TeamMember { TeamId = team.Id, Team = team, PlayerId = player.Id });
        }
        return player;
    }

    private static Message MessageFrom(User sender, Team? team) =>
        new() { Id = Guid.NewGuid(), Body = "x", SenderUserId = sender.Id, Sender = sender, TeamId = team?.Id, Team = team };

    [Fact]
    public void DemoAccounts_ManageOnlyDemoTeams()
    {
        Assert.True(DemoAdmin.CanManage(TeamOf(DemoCoach)));
        Assert.True(new CurrentUser(DemoCoach.Id, UserRole.Coach, IsSharedDemo: true).CanManage(TeamOf(DemoCoach)));
        Assert.False(DemoAdmin.CanManage(TeamOf(RealCoach)));
    }

    [Fact]
    public void ATeamLoadedWithoutItsCoach_IsClosedToDemoAccountsOnly()
    {
        Assert.False(DemoAdmin.CanManage(TeamOf(DemoCoach, coachLoaded: false)));
        Assert.True(RealAdmin.CanManage(TeamOf(RealCoach, coachLoaded: false)));
        Assert.True(new CurrentUser(RealCoach.Id, UserRole.Coach).CanManage(TeamOf(RealCoach, coachLoaded: false)));
    }

    [Fact]
    public void RealAccounts_KeepTheirAccess()
    {
        Assert.True(RealAdmin.CanManage(TeamOf(DemoCoach)));
        Assert.True(RealAdmin.CanReach(PlayerOn()));
        Assert.False(RealAdmin.IsContactHidden(PlayerOn()));
        Assert.False(new CurrentUser(RealCoach.Id, UserRole.Coach).CanManage(TeamOf(DemoCoach)));
        Assert.False(new CurrentUser(RealCoach.Id, UserRole.Player).CanManage(TeamOf(RealCoach)));
    }

    [Theory]
    [InlineData("+972500000101", null, null, false)]
    [InlineData("+972500000101", "+972500000103", null, false)]
    [InlineData("+972521234567", null, null, true)]
    [InlineData("+972500000101", "+972521234567", null, true)]
    [InlineData("+972500000101", null, "someone@example.test", true)]
    public void DemoAccounts_SeeOnlyFictionalContactDetails(string phone, string? guardianPhone, string? email, bool isHidden)
    {
        var player = new Player { Id = Guid.NewGuid(), FullName = "x", PhoneE164 = phone, GuardianPhoneE164 = guardianPhone, Email = email };

        Assert.Equal(isHidden, DemoAdmin.IsContactHidden(player));
        Assert.False(RealAdmin.IsContactHidden(player));
    }

    [Theory]
    [InlineData("+972500000101", null, null, null, null, true)]
    [InlineData("+972500000101", "+972500000103", "Parent", null, null, true)]
    [InlineData("+972521234567", null, null, null, null, false)]
    [InlineData("+972500000101", "+972541234567", "Parent", null, null, false)]
    [InlineData("+972500000101", null, "Parent", null, null, false)]
    [InlineData("+972500000101", null, null, "a@example.test", null, false)]
    [InlineData("+972500000101", null, null, null, "2011-03-04", false)]
    public void OnlyAPlayerWithNothingRealOnTheCard_IsOpenToDemoAccounts(
        string phone, string? guardianPhone, string? guardianName, string? email, string? birthDate, bool isOpen)
    {
        var player = new Player
        {
            FullName = "x",
            PhoneE164 = phone,
            GuardianPhoneE164 = guardianPhone,
            GuardianName = guardianName,
            Email = email,
            BirthDate = birthDate is null ? null : DateOnly.ParseExact(birthDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        };

        Assert.Equal(!isOpen, DemoAdmin.IsContactHidden(player));
        Assert.False(RealAdmin.IsContactHidden(player));
    }

    [Fact]
    public void DemoAccounts_ReachOnlyPlayersOnADemoTeam()
    {
        Assert.False(DemoAdmin.CanReach(PlayerOn()));
        Assert.False(DemoAdmin.CanReach(PlayerOn(TeamOf(RealCoach))));
        Assert.True(DemoAdmin.CanReach(PlayerOn(TeamOf(RealCoach), TeamOf(DemoCoach))));
    }

    [Fact]
    public void DemoAccounts_SeeOnlyMessagesFromDemoAccounts_NotToARealTeam()
    {
        Assert.True(DemoAdmin.CanSee(MessageFrom(DemoCoach, null)));
        Assert.True(DemoAdmin.CanSee(MessageFrom(DemoCoach, TeamOf(DemoCoach))));
        Assert.False(DemoAdmin.CanSee(MessageFrom(DemoCoach, TeamOf(RealCoach))));
        Assert.False(DemoAdmin.CanSee(MessageFrom(RealCoach, TeamOf(DemoCoach))));
        Assert.True(RealAdmin.CanSee(MessageFrom(RealCoach, TeamOf(DemoCoach))));
    }
}
