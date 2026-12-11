using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// A team's own Gravatar choice as the toolkit wires it: one cache shared by the service that saves a choice and the
/// avatars that follow it, re-read on the site settings' interval, and an avatar that says which team it is shown for.
/// </summary>
public class TeamGravatarWiringTests : BunitContext
{
    private const string Email = "someone@example.com";

    private static ServiceCollection BaseServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<AuthenticationStateProvider, ServerAuthenticationStateProvider>();
        services.AddScoped<IHostEnvironmentAuthenticationStateProvider>(
            sp => (ServerAuthenticationStateProvider)sp.GetRequiredService<AuthenticationStateProvider>());
        return services;
    }

    private static ServiceProvider Build(bool allowTeams, TimeSpan? interval = null)
    {
        var services = BaseServices();
        services.AddThargaTeamBlazor(o =>
        {
            o.RegisterTeamService<StubTeamService, StubUserService>();
            o.IconSettings.AllowTeamOverride = allowTeams;
            if (interval != null) o.IconSettingsRefreshInterval = interval.Value;
        });
        return services.BuildServiceProvider();
    }

    private static IconSubject Member(string teamKey) => new() { Kind = IconKind.User, Key = "u1", EMail = Email, TeamKey = teamKey };

    [Fact]
    public async Task OneCache_IsSharedByTheServiceAndTheAvatars()
    {
        using var provider = Build(allowTeams: true);
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetService<ITeamIconSettingsService>());
        Assert.Single(provider.GetServices<TeamIconSettingsCache>());
        provider.GetRequiredService<TeamIconSettingsCache>().Set("team-a", new TeamIconSettings { GravatarEnabled = false });

        var resolver = scope.ServiceProvider.GetRequiredService<IIconResolver>();

        Assert.Null(await resolver.ResolveAsync(Member("team-a"), Xunit.TestContext.Current.CancellationToken));
        Assert.Equal(GravatarIconSource.AvatarUrl(Email, GravatarStyles.Default), (await resolver.ResolveAsync(Member(null), Xunit.TestContext.Current.CancellationToken))?.Url);
    }

    [Fact]
    public async Task WithoutTheHostsSwitch_ATeamsChoiceIsIgnored()
    {
        using var provider = Build(allowTeams: false);
        using var scope = provider.CreateScope();
        provider.GetRequiredService<TeamIconSettingsCache>().Set("team-a", new TeamIconSettings { GravatarEnabled = false });

        var image = await scope.ServiceProvider.GetRequiredService<IIconResolver>().ResolveAsync(Member("team-a"), Xunit.TestContext.Current.CancellationToken);

        Assert.NotNull(image);
    }

    [Fact]
    public void TheCache_IsReReadOnTheSiteSettingsInterval()
    {
        using var provider = Build(allowTeams: true, interval: TimeSpan.FromMinutes(3));

        Assert.Equal(TimeSpan.FromMinutes(3), provider.GetRequiredService<TeamIconSettingsCache>().Lifetime);
    }

    [Fact]
    public void AnAvatar_SaysWhichTeamItIsShownFor()
    {
        IconSubject asked = null;
        var resolver = new Mock<IIconResolver>();
        resolver.Setup(x => x.ResolveAsync(It.IsAny<IconSubject>(), It.IsAny<CancellationToken>()))
            .Callback((IconSubject subject, CancellationToken _) => asked = subject)
            .ReturnsAsync((IconImage)null);
        Services.AddSingleton(resolver.Object);

        Render<UserAvatar>(p => p.Add(x => x.EMail, Email).Add(x => x.TeamKey, "team-a"));

        Assert.Equal("team-a", asked?.TeamKey);
    }
}
