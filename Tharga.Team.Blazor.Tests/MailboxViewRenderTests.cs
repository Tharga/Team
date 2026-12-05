using Blazored.LocalStorage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Mailbox;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The team's mail address. The postmaster's view has tests of its own, in <see cref="PostmasterViewRenderTests"/>.
/// </summary>
public class MailboxViewRenderTests : BunitContext
{
    private const string TeamKey = "acme";
    private static readonly DateTime Now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);

    private static readonly TeamMailKey Primary = new() { Key = "8fjgthitwne3", Role = MailKeyRole.Primary, Address = "8fjgthitwne3-case@fortdocs.app", CreatedAt = Now };
    private static readonly TeamMailKey Fresh = new() { Key = "newkey000000", Role = MailKeyRole.Primary, Address = "newkey000000-case@example.app", CreatedAt = Now };
    private static readonly TeamMailKey Retiring = new() { Key = "oldkey000000", Role = MailKeyRole.Secondary, Address = "oldkey000000-case@fortdocs.app", CreatedAt = Now.AddDays(-200), RetiresAt = Now.AddDays(30) };

    private void Common()
    {
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.TryAddSingleton(Mock.Of<IIconResolver>());
        Services.AddSingleton(Mock.Of<ILocalStorageService>());
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", true));
    }

    private IRenderedComponent<TeamMailAddressView> RenderAddress(TeamMailAddresses addresses, out Mock<ITeamMailboxService> mailbox, bool allowChange = true)
    {
        mailbox = new Mock<ITeamMailboxService>();
        mailbox.Setup(x => x.GetAddressesAsync(TeamKey, default)).ReturnsAsync(addresses);
        mailbox.Setup(x => x.EnsureKeyAsync(TeamKey, default)).ReturnsAsync(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary });
        mailbox.Setup(x => x.RotateKeyAsync(TeamKey, default)).ReturnsAsync(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary, Secondary = Retiring });
        mailbox.Setup(x => x.RotateKeyRetiringPreviousAsync(TeamKey, default)).ReturnsAsync(new TeamMailAddresses { TeamKey = TeamKey, Primary = Fresh });

        var team = new Mock<ITeam>();
        team.SetupGet(x => x.Key).Returns(TeamKey);
        var teamState = new Mock<ITeamStateService>();
        teamState.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team.Object);

        Services.AddSingleton(mailbox.Object);
        Services.AddSingleton(teamState.Object);
        Common();

        return Render<TeamMailAddressView>(p => p.Add(x => x.AllowChange, allowChange));
    }

    [Fact]
    public void TheTeamsAddress_IsShown_WithAWayToCopyIt()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary }, out _);

        Assert.Contains("8fjgthitwne3-case@fortdocs.app", view.Markup);
        Assert.Contains("aria-label=\"Copy\"", view.Markup);
        Assert.DoesNotContain("Previous address", view.Markup);
    }

    [Fact]
    public void AnAddressBeingRetired_IsShownAsAWarning_WithWhenItStops()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary, Secondary = Retiring }, out _);

        Assert.Contains("Previous address", view.Markup);
        Assert.Contains("oldkey000000-case@fortdocs.app", view.Markup);
        Assert.Contains("Still accepted until", view.Markup);
    }

    [Fact]
    public async Task ATeamWithNoAddress_CanCreateOne()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey }, out var mailbox);

        Assert.Contains("The team has no mail address yet.", view.Markup);

        await view.InvokeAsync(() => view.FindAll("button").First(b => b.TextContent.Contains("Create address")).Click());

        mailbox.Verify(x => x.EnsureKeyAsync(TeamKey, default), Times.Once);
        Assert.Contains("8fjgthitwne3-case@fortdocs.app", view.Markup);
    }

    [Fact]
    public async Task ChangingTheAddress_AsksFirst_AndOnlyThenRotates()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary }, out var mailbox);
        var dialogs = Render<RadzenDialog>();

        await view.InvokeAsync(() => view.FindAll("button").First(b => b.TextContent.Contains("Change address")).Click());

        mailbox.Verify(x => x.RotateKeyAsync(TeamKey, default), Times.Never);
        Assert.Contains("Everyone who writes to the team must be told the new address.", dialogs.Markup);

        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Last(b => b.TextContent.Contains("Change address")).Click());

        mailbox.Verify(x => x.RotateKeyAsync(TeamKey, default), Times.Once);
        mailbox.Verify(x => x.RotateKeyRetiringPreviousAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- stopping the current address at once (Tharga/Team#563)

    [Fact]
    public async Task ChangingTheAddress_OffersToStopTheCurrentOneAtOnce_WarningOnlyWhenChosen()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary }, out _);
        var dialogs = Render<RadzenDialog>();

        await view.InvokeAsync(() => view.FindAll("button").First(b => b.TextContent.Contains("Change address")).Click());

        Assert.Contains("Stop accepting the current address at once", dialogs.Markup);
        Assert.Empty(dialogs.FindAll("[data-retire-now-warning]"));

        await dialogs.InvokeAsync(() => dialogs.FindComponent<RadzenCheckBox<bool>>().Instance.ValueChanged.InvokeAsync(true));

        Assert.Contains("will no longer reach the team", dialogs.Find("[data-retire-now-warning]").TextContent);
    }

    [Fact]
    public async Task StoppingTheCurrentAddressAtOnce_RetiresItInTheSameChange()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary }, out var mailbox);
        var dialogs = Render<RadzenDialog>();

        await view.InvokeAsync(() => view.FindAll("button").First(b => b.TextContent.Contains("Change address")).Click());
        await dialogs.InvokeAsync(() => dialogs.FindComponent<RadzenCheckBox<bool>>().Instance.ValueChanged.InvokeAsync(true));
        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Last(b => b.TextContent.Contains("Change address")).Click());

        mailbox.Verify(x => x.RotateKeyRetiringPreviousAsync(TeamKey, default), Times.Once);
        mailbox.Verify(x => x.RotateKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        view.WaitForAssertion(() =>
        {
            Assert.Contains("newkey000000-case@example.app", view.Markup);
            Assert.DoesNotContain(Primary.Address, view.Markup);
        });
    }

    [Fact]
    public async Task CancellingTheChange_ChangesNothing_EvenWithTheStopChosen()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary }, out var mailbox);
        var dialogs = Render<RadzenDialog>();

        await view.InvokeAsync(() => view.FindAll("button").First(b => b.TextContent.Contains("Change address")).Click());
        await dialogs.InvokeAsync(() => dialogs.FindComponent<RadzenCheckBox<bool>>().Instance.ValueChanged.InvokeAsync(true));
        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Last(b => b.TextContent.Contains("Cancel")).Click());

        mailbox.Verify(x => x.RotateKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        mailbox.Verify(x => x.RotateKeyRetiringPreviousAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void WithoutTheGrant_TheAddressIsRefused_NotShown()
    {
        var mailbox = new Mock<ITeamMailboxService>();
        mailbox.Setup(x => x.GetAddressesAsync(TeamKey, default)).ThrowsAsync(new UnauthorizedAccessException());
        var team = new Mock<ITeam>();
        team.SetupGet(x => x.Key).Returns(TeamKey);
        var teamState = new Mock<ITeamStateService>();
        teamState.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team.Object);
        Services.AddSingleton(mailbox.Object);
        Services.AddSingleton(teamState.Object);
        Common();

        var view = Render<TeamMailAddressView>();

        Assert.Contains("You do not have access to the team's mail address.", view.Markup);
    }

    [Fact]
    public void AReaderWhoMayNotChangeTheAddress_SeesItWithoutTheButtons()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey, Primary = Primary }, out _, allowChange: false);

        Assert.Contains("8fjgthitwne3-case@fortdocs.app", view.Markup);
        Assert.DoesNotContain(view.FindAll("button"), b => b.TextContent.Contains("Change address"));
    }

    [Fact]
    public void AReaderWhoMayNotCreateTheAddress_IsNotOfferedTo()
    {
        var view = RenderAddress(new TeamMailAddresses { TeamKey = TeamKey }, out _, allowChange: false);

        Assert.DoesNotContain(view.FindAll("button"), b => b.TextContent.Contains("Create address"));
    }

    // ---- a team's own prefix (Tharga/Team#563)

    private static TeamMailAddresses WithPrefix(string prefix, int maxLength = 32) => new() { TeamKey = TeamKey, Primary = Primary, Prefix = prefix, PrefixMaxLength = maxLength };

    [Fact]
    public void WhereTheHostAllowsIt_TheTeamsPrefixIsShown_WithAWayToChangeIt()
    {
        var row = RenderAddress(WithPrefix("northschool"), out _).Find("[data-team-prefix]");

        Assert.Contains("Address prefix", row.TextContent);
        Assert.Contains("northschool", row.TextContent);
        Assert.Contains("Change prefix", row.TextContent);
    }

    [Fact]
    public void ATeamWithNoPrefix_IsShownAsHavingNone()
    {
        Assert.Contains("None", RenderAddress(WithPrefix(null), out _).Find("[data-team-prefix]").TextContent);
    }

    [Fact]
    public void WithoutTheHostsLeave_NoPrefixIsOffered()
    {
        Assert.Empty(RenderAddress(WithPrefix(null, maxLength: 0), out _).FindAll("[data-team-prefix]"));
    }

    [Fact]
    public void AReaderWhoMayNotChangeTheAddress_IsNotOfferedThePrefix()
    {
        Assert.Empty(RenderAddress(WithPrefix("northschool"), out _, allowChange: false).FindAll("[data-team-prefix]"));
    }

    [Fact]
    public async Task ChangingThePrefix_OffersOkOnlyForOneOfTheRightShape_ThenSavesIt()
    {
        var view = RenderAddress(WithPrefix(null), out var mailbox);
        var saved = WithPrefix("northschool") with { Primary = Primary with { Address = "northschool-8fjgthitwne3-case@example.app" } };
        mailbox.Setup(x => x.SetPrefixAsync(TeamKey, "northschool", default)).ReturnsAsync(saved);
        var dialogs = Render<RadzenDialog>();

        await view.InvokeAsync(() => view.FindAll("button").First(b => b.TextContent.Contains("Change prefix")).Click());
        Assert.Contains("Addresses with the previous prefix keep reaching the team.", dialogs.Markup);

        await dialogs.InvokeAsync(() => dialogs.Find("[data-prefix-input]").Input("North School"));
        Assert.NotEmpty(dialogs.FindAll("[data-prefix-invalid]"));
        Assert.True(dialogs.Find("[data-prefix-ok]").HasAttribute("disabled"));

        await dialogs.InvokeAsync(() => dialogs.Find("[data-prefix-input]").Input(" NorthSchool "));
        Assert.Empty(dialogs.FindAll("[data-prefix-invalid]"));

        await dialogs.InvokeAsync(() => dialogs.Find("[data-prefix-ok]").Click());

        mailbox.Verify(x => x.SetPrefixAsync(TeamKey, "northschool", default), Times.Once);
        view.WaitForAssertion(() => Assert.Contains("northschool-8fjgthitwne3-case@example.app", view.Markup));
    }

    [Fact]
    public async Task CancellingThePrefixDialog_ChangesNothing()
    {
        var view = RenderAddress(WithPrefix(null), out var mailbox);
        var dialogs = Render<RadzenDialog>();

        await view.InvokeAsync(() => view.FindAll("button").First(b => b.TextContent.Contains("Change prefix")).Click());
        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Last(b => b.TextContent.Contains("Cancel")).Click());

        mailbox.Verify(x => x.SetPrefixAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
