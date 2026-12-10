using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The users list's "Add to team" dialog (Tharga/Team#645): the teams the user is not in yet, the member levels without
/// Owner, the team's roles, and the add itself, with a refusal shown in place.
/// </summary>
public class AddToTeamDialogRenderTests : BunitContext
{
    private const string UserKey = "user-9";
    private const string UserName = "Nine";

    private readonly Mock<ITeamManagementService> _service = new();
    private readonly ThargaBlazorOptions _options = new();
    private readonly TenantRoleRegistry _roles = new();
    private Task<object> _result;

    private sealed record Team(string Key, string Name) : ITeam
    {
        public string Icon => null;
        public IReadOnlyList<TenantRoleDefinition> CustomRoles { get; init; }
    }

    private static readonly Team Alpha = new("T1", "Alpha");
    private static readonly Team Beta = new("T2", "Beta");

    private IRenderedComponent<AddToTeamDialog> RenderDialog(Team[] teams, string[] memberOf = null)
    {
        _service.Setup(x => x.AddUserAsMemberAsync(It.IsAny<string>(), UserKey, It.IsAny<AccessLevel>(), It.IsAny<string[]>()))
            .ReturnsAsync(new AddMemberResult(AddMemberOutcome.Added));

        Services.AddSingleton(_service.Object);
        Services.AddSingleton<ITenantRoleRegistry>(_roles);
        Services.AddSingleton<IOptions<ThargaBlazorOptions>>(Options.Create(_options));
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        // Opened as the users list opens it, so what it closes with is what the list receives.
        var dialogs = Render<RadzenDialog>();
        var service = Services.GetRequiredService<DialogService>();
        _result = dialogs.InvokeAsync(async () => (object)await service.OpenAsync<AddToTeamDialog>("Add to team",
            new Dictionary<string, object>
            {
                { nameof(AddToTeamDialog.UserKey), UserKey },
                { nameof(AddToTeamDialog.UserName), UserName },
                { nameof(AddToTeamDialog.Teams), teams },
                { nameof(AddToTeamDialog.MemberOf), memberOf ?? [] }
            }));

        dialogs.WaitForAssertion(() => Assert.Single(dialogs.FindComponents<AddToTeamDialog>()));
        return dialogs.FindComponent<AddToTeamDialog>();
    }

    private static RadzenDropDown<string> TeamPicker(IRenderedComponent<AddToTeamDialog> view)
        => view.FindComponents<RadzenDropDown<string>>().Single(x => x.Instance.Name == AddToTeamDialog.TeamField).Instance;

    private static RadzenDropDown<AccessLevel> LevelPicker(IRenderedComponent<AddToTeamDialog> view)
        => view.FindComponents<RadzenDropDown<AccessLevel>>().Single(x => x.Instance.Name == AddToTeamDialog.LevelField).Instance;

    private static Task ChooseTeamAsync(IRenderedComponent<AddToTeamDialog> view, string teamKey)
        => view.InvokeAsync(() => TeamPicker(view).ValueChanged.InvokeAsync(teamKey));

    private static Task ChooseLevelAsync(IRenderedComponent<AddToTeamDialog> view, AccessLevel level)
        => view.InvokeAsync(() => LevelPicker(view).ValueChanged.InvokeAsync(level));

    private static RadzenButton Ok(IRenderedComponent<AddToTeamDialog> view)
        => view.FindComponents<RadzenButton>().Single(x => x.Instance.Text == AddToTeamDialogText.Ok.Default).Instance;

    private static Task OkAsync(IRenderedComponent<AddToTeamDialog> view)
        => view.InvokeAsync(() => Ok(view).Click.InvokeAsync(null));

    [Fact]
    public void TheTeamsOffered_AreThoseTheUserIsNotIn_ByName()
    {
        var view = RenderDialog([Beta, Alpha, new Team("T3", "Gamma")], memberOf: ["T3"]);

        Assert.Equal(["T1", "T2"], ((IEnumerable<ITeam>)TeamPicker(view).Data).Select(x => x.Key));
    }

    [Fact]
    public void TheLevelsOffered_AreTheMemberLevels_WithoutOwner()
    {
        var view = RenderDialog([Alpha]);

        Assert.Equal([AccessLevel.Administrator, AccessLevel.User, AccessLevel.Viewer], (IEnumerable<AccessLevel>)LevelPicker(view).Data);
    }

    [Fact]
    public void ALevelTheHostHides_IsNotOffered()
    {
        _options.HiddenAccessLevels = [AccessLevel.Viewer];

        var view = RenderDialog([Alpha]);

        Assert.DoesNotContain(AccessLevel.Viewer, (IEnumerable<AccessLevel>)LevelPicker(view).Data);
    }

    [Fact]
    public void AUserInEveryTeam_IsToldSo_AndCannotConfirm()
    {
        var view = RenderDialog([Alpha], memberOf: ["T1"]);

        Assert.Contains("Nine is already a member of every team.", view.Find("[data-no-teams]").TextContent);
        Assert.True(Ok(view).Disabled);
    }

    [Fact]
    public void NothingCanBeConfirmed_UntilATeamIsChosen()
    {
        var view = RenderDialog([Alpha]);

        Assert.True(Ok(view).Disabled);
    }

    [Fact]
    public async Task OK_AddsTheUserToTheTeamChosen_AtTheLevelChosen_AndClosesWithTheTeamsName()
    {
        var view = RenderDialog([Alpha, Beta]);

        await ChooseTeamAsync(view, "T2");
        await ChooseLevelAsync(view, AccessLevel.Administrator);
        await OkAsync(view);

        _service.Verify(x => x.AddUserAsMemberAsync("T2", UserKey, AccessLevel.Administrator, It.Is<string[]>(r => r.Length == 0)), Times.Once);
        Assert.Equal(new AddToTeamDialog.Added("Beta", false), await _result);
    }

    [Fact]
    public async Task TheTeamsRoles_AreOffered_AndTheOnesChosenAreGiven()
    {
        _roles.Register("Editor", "doc:write");
        var view = RenderDialog([Alpha]);

        await ChooseTeamAsync(view, "T1");
        var editor = view.FindComponent<RoleEditor>();
        Assert.Equal(["Editor"], editor.Instance.Roles.Select(x => x.Name));
        await view.InvokeAsync(() => editor.Instance.SelectedChanged.InvokeAsync(["Editor"]));
        await OkAsync(view);

        _service.Verify(x => x.AddUserAsMemberAsync("T1", UserKey, AccessLevel.User, It.Is<string[]>(r => r.SequenceEqual(new[] { "Editor" }))), Times.Once);
    }

    [Fact]
    public async Task AMembershipMadeFromAnInvitation_SaysSoWhenItCloses()
    {
        var view = RenderDialog([Alpha]);
        _service.Setup(x => x.AddUserAsMemberAsync("T1", UserKey, It.IsAny<AccessLevel>(), It.IsAny<string[]>()))
            .ReturnsAsync(new AddMemberResult(AddMemberOutcome.Added, FromInvitation: true));

        await ChooseTeamAsync(view, "T1");
        await OkAsync(view);

        Assert.Equal(new AddToTeamDialog.Added("Alpha", true), await _result);
    }

    [Theory]
    [InlineData(AddMemberOutcome.AlreadyMember, "Nine is already a member of this team.")]
    [InlineData(AddMemberOutcome.UserDisabled, "The user is disabled. Enable them first.")]
    [InlineData(AddMemberOutcome.TeamNotFound, "The team no longer exists.")]
    public async Task ARefusal_IsShown_AndTheDialogStaysOpen(AddMemberOutcome outcome, string shown)
    {
        var view = RenderDialog([Alpha]);
        _service.Setup(x => x.AddUserAsMemberAsync("T1", UserKey, It.IsAny<AccessLevel>(), It.IsAny<string[]>()))
            .ReturnsAsync(new AddMemberResult(outcome));

        await ChooseTeamAsync(view, "T1");
        await OkAsync(view);

        Assert.Contains(shown, view.Find("[data-error]").TextContent);
        Assert.False(_result.IsCompleted);
    }

    [Fact]
    public async Task AMissingGrant_IsShown_AndTheDialogStaysOpen()
    {
        var view = RenderDialog([Alpha]);
        _service.Setup(x => x.AddUserAsMemberAsync("T1", UserKey, It.IsAny<AccessLevel>(), It.IsAny<string[]>()))
            .ThrowsAsync(new UnauthorizedAccessException("needs teams:add-member"));

        await ChooseTeamAsync(view, "T1");
        await OkAsync(view);

        Assert.Contains("needs teams:add-member", view.Find("[data-error]").TextContent);
        Assert.False(_result.IsCompleted);
    }
}
