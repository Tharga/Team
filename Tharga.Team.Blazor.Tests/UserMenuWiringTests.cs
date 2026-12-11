using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tharga.Team.Blazor.Features.Authentication;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The profile menu's theme and language entries as a host turns them on (Tharga/Team#648): registering a provider
/// is the switch, and the menu options set through <c>AddThargaTeam</c> reach <c>LoginDisplay</c>.
/// </summary>
public class UserMenuWiringTests
{
    private const string AzureAdConfig = """
        {
            "AzureAd": {
                "Authority": "https://test.ciamlogin.com/test",
                "ClientId": "test-client-id",
                "TenantId": "test-tenant-id",
                "CallbackPath": "/signin-oidc"
            }
        }
        """;

    private sealed class HostTheme : IUserThemeProvider
    {
        public Task<UserTheme> GetAsync() => Task.FromResult(UserTheme.Light);
        public Task SetAsync(UserTheme theme) => Task.CompletedTask;
    }

    private sealed class HostLanguage : IUserLanguageProvider
    {
        public Task<UserLanguageChoices> GetAsync() => Task.FromResult(new UserLanguageChoices());
        public Task SetAsync(string language) => Task.CompletedTask;
    }

    private static WebApplicationBuilder CreateBuilder()
    {
        var builder = WebApplication.CreateBuilder();
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(AzureAdConfig));
        builder.Configuration.AddJsonStream(stream);
        return builder;
    }

    [Fact]
    public void WithoutProviders_NeitherIsRegistered()
    {
        var builder = CreateBuilder();
        builder.AddThargaTeam();

        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IUserThemeProvider));
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IUserLanguageProvider));
    }

    [Fact]
    public void AThemeProvider_AddedThroughAddThargaTeam_IsRegisteredScoped()
    {
        var builder = CreateBuilder();
        builder.AddThargaTeam(o => o.Blazor.AddUserThemeProvider<HostTheme>());

        var registered = Assert.Single(builder.Services, d => d.ServiceType == typeof(IUserThemeProvider));

        Assert.Equal(typeof(HostTheme), registered.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, registered.Lifetime);
    }

    [Fact]
    public void ALanguageProvider_AddedThroughAddThargaTeam_IsRegisteredScoped()
    {
        var builder = CreateBuilder();
        builder.AddThargaTeam(o => o.Blazor.AddUserLanguageProvider<HostLanguage>());

        var registered = Assert.Single(builder.Services, d => d.ServiceType == typeof(IUserLanguageProvider));

        Assert.Equal(typeof(HostLanguage), registered.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, registered.Lifetime);
    }

    [Fact]
    public void TheMenuOptions_DefaultToFollowOfferedAndBeforeTheHostsItems()
    {
        var options = new ThargaBlazorOptions();

        Assert.True(options.UserMenu.OfferFollowSiteLanguage);
        Assert.Equal(UserMenuPlacement.BeforeHostItems, options.UserMenu.Placement);
    }

    [Fact]
    public void TheMenuOptions_SetThroughAddThargaTeam_ReachTheLoginMenu()
    {
        var builder = CreateBuilder();
        builder.AddThargaTeam(o =>
        {
            o.Blazor.UserMenu.OfferFollowSiteLanguage = false;
            o.Blazor.UserMenu.Placement = UserMenuPlacement.AfterHostItems;
        });
        using var provider = builder.Services.BuildServiceProvider();

        var menu = provider.GetRequiredService<IOptions<ThargaBlazorOptions>>().Value.UserMenu;

        Assert.False(menu.OfferFollowSiteLanguage);
        Assert.Equal(UserMenuPlacement.AfterHostItems, menu.Placement);
    }
}
