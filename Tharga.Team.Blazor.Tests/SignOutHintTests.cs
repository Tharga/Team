using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Tharga.Team.Blazor.Features.Authentication;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The provider's sign-out is told whose session is leaving (Tharga/Team#601): with Entra's <c>login_hint</c> claim on the signed-in principal, the
/// end-session request carries it as <c>logout_hint</c>, so Entra signs that session out without asking which account and returns to the application.
/// Without the claim the request is what it was.
/// </summary>
public class SignOutHintTests
{
    private const string ValidAzureAdConfig = """
        {
            "AzureAd": {
                "Authority": "https://test.ciamlogin.com/test",
                "ClientId": "test-client-id",
                "TenantId": "test-tenant-id",
                "CallbackPath": "/signin-oidc"
            }
        }
        """;

    private const string Hint = "O.aGludC1mb3ItdGhpcy1zZXNzaW9u";

    private static ServiceProvider Host(Func<RedirectContext, Task> hostHandler = null)
    {
        var builder = WebApplication.CreateBuilder();
        using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(ValidAzureAdConfig))) builder.Configuration.AddJsonStream(stream);
        builder.AddThargaAuth();

        if (hostHandler != null)
        {
            // A host's own handler, registered the ordinary way and after AddThargaAuth.
            builder.Services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, o =>
            {
                var next = o.Events.OnRedirectToIdentityProviderForSignOut;
                o.Events.OnRedirectToIdentityProviderForSignOut = async context =>
                {
                    await next(context);
                    await hostHandler(context);
                };
            });
        }

        return builder.Services.BuildServiceProvider();
    }

    private static ClaimsPrincipal SignedIn(params Claim[] claims)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "someone"), .. claims], "Cookies"));

    private static async Task<RedirectContext> SignOutAsync(ServiceProvider provider, ClaimsPrincipal user)
    {
        var http = new DefaultHttpContext { RequestServices = provider.CreateScope().ServiceProvider, User = user };
        var options = provider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
        var context = new RedirectContext(http, new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler)), options, new AuthenticationProperties())
        {
            ProtocolMessage = new OpenIdConnectMessage { PostLogoutRedirectUri = "https://localhost/signout-callback-oidc" }
        };

        await options.Events.OnRedirectToIdentityProviderForSignOut(context);
        return context;
    }

    [Fact]
    public async Task WithTheLoginHintClaim_TheSignOutSaysWhoseSession()
    {
        using var provider = Host();

        var context = await SignOutAsync(provider, SignedIn(new Claim("login_hint", Hint)));

        Assert.Equal(Hint, context.ProtocolMessage.GetParameter("logout_hint"));
    }

    [Fact]
    public async Task WithoutTheClaim_NoHintIsSent()
    {
        using var provider = Host();

        var context = await SignOutAsync(provider, SignedIn());

        Assert.Null(context.ProtocolMessage.GetParameter("logout_hint"));
        Assert.Equal("https://localhost/signout-callback-oidc", context.ProtocolMessage.PostLogoutRedirectUri);
    }

    [Fact]
    public async Task WithNobodySignedIn_NoHintIsSent()
    {
        using var provider = Host();

        var context = await SignOutAsync(provider, new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.Null(context.ProtocolMessage.GetParameter("logout_hint"));
    }

    [Fact]
    public async Task WithAnEmptyClaim_NoHintIsSent()
    {
        using var provider = Host();

        var context = await SignOutAsync(provider, SignedIn(new Claim("login_hint", "")));

        Assert.Null(context.ProtocolMessage.GetParameter("logout_hint"));
    }

    [Fact]
    public async Task AHostsOwnHandler_StillRuns()
    {
        var ran = false;
        using var provider = Host(_ =>
        {
            ran = true;
            return Task.CompletedTask;
        });

        var context = await SignOutAsync(provider, SignedIn(new Claim("login_hint", Hint)));

        Assert.True(ran);
        Assert.Equal(Hint, context.ProtocolMessage.GetParameter("logout_hint"));
    }

    [Fact]
    public async Task AHintTheHostSetItself_IsKept()
    {
        using var provider = Host(context =>
        {
            context.ProtocolMessage.SetParameter("logout_hint", "the-hosts-own");
            return Task.CompletedTask;
        });

        var context = await SignOutAsync(provider, SignedIn(new Claim("login_hint", Hint)));

        Assert.Equal("the-hosts-own", context.ProtocolMessage.GetParameter("logout_hint"));
    }

    [Fact]
    public async Task AResponseTheHostAlreadyHandled_IsLeftAlone()
    {
        using var provider = Host(context =>
        {
            context.HandleResponse();
            return Task.CompletedTask;
        });

        var context = await SignOutAsync(provider, SignedIn(new Claim("login_hint", Hint)));

        Assert.Null(context.ProtocolMessage.GetParameter("logout_hint"));
    }
}
