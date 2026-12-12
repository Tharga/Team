using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tharga.Team.Blazor.Features.Preferences;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The theme and language selectors as a host sets them up (Tharga/Team#648): the theme works with nothing registered,
/// a host's own provider replaces the built-in one, the language needs the host's provider, and the placements set
/// through <c>AddThargaTeam</c> reach the components.
/// </summary>
public class PreferenceWiringTests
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
        public bool CanFollowSystem => false;
        public Task<UserTheme?> GetAsync() => Task.FromResult<UserTheme?>(UserTheme.Light);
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
    public void WithoutProviders_TheBuiltInThemeIsRegistered_AndNoLanguage()
    {
        var builder = CreateBuilder();
        builder.AddThargaTeam();

        var theme = Assert.Single(builder.Services, d => d.ServiceType == typeof(IUserThemeProvider));
        Assert.Equal(typeof(RadzenUserThemeProvider), theme.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, theme.Lifetime);
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IUserLanguageProvider));
    }

    [Fact]
    public void AThemeProvider_AddedThroughAddThargaTeam_ReplacesTheBuiltInOne()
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
    public void ThePreferences_DefaultToTheUserMenuOrTheTitleBar_FollowOffered_AndBeforeTheHostsItems()
    {
        var options = new ThargaBlazorOptions();

        Assert.Equal(PreferencePlacement.UserMenuOrTitleBar, options.Preferences.Theme);
        Assert.Equal(PreferencePlacement.UserMenuOrTitleBar, options.Preferences.Language);
        Assert.True(options.Preferences.OfferFollowSiteLanguage);
        Assert.Equal(PreferenceMenuPosition.BeforeHostItems, options.Preferences.MenuPosition);
    }

    [Fact]
    public void ThePreferences_SetThroughAddThargaTeam_ReachTheComponents()
    {
        var builder = CreateBuilder();
        builder.AddThargaTeam(o =>
        {
            o.Blazor.Preferences.Theme = PreferencePlacement.TitleBar;
            o.Blazor.Preferences.Language = PreferencePlacement.Hidden;
            o.Blazor.Preferences.OfferFollowSiteLanguage = false;
            o.Blazor.Preferences.MenuPosition = PreferenceMenuPosition.AfterHostItems;
        });
        using var provider = builder.Services.BuildServiceProvider();

        var preferences = provider.GetRequiredService<IOptions<ThargaBlazorOptions>>().Value.Preferences;

        Assert.Equal(PreferencePlacement.TitleBar, preferences.Theme);
        Assert.Equal(PreferencePlacement.Hidden, preferences.Language);
        Assert.False(preferences.OfferFollowSiteLanguage);
        Assert.Equal(PreferenceMenuPosition.AfterHostItems, preferences.MenuPosition);
    }

    [Theory]
    [InlineData(PreferencePlacement.Hidden, false, false, false)]
    [InlineData(PreferencePlacement.Hidden, true, false, false)]
    [InlineData(PreferencePlacement.TitleBar, false, true, false)]
    [InlineData(PreferencePlacement.TitleBar, true, true, false)]
    [InlineData(PreferencePlacement.UserMenu, false, false, false)]
    [InlineData(PreferencePlacement.UserMenu, true, false, true)]
    [InlineData(PreferencePlacement.UserMenuOrTitleBar, false, true, false)]
    [InlineData(PreferencePlacement.UserMenuOrTitleBar, true, false, true)]
    public void APlacement_SaysWhereTheSelectorShows_SignedInAndOut(PreferencePlacement placement, bool signedIn, bool titleBar, bool userMenu)
    {
        Assert.Equal(titleBar, PreferencePlacementRules.InTitleBar(placement, signedIn));
        Assert.Equal(userMenu, PreferencePlacementRules.InUserMenu(placement, signedIn));
    }
}
