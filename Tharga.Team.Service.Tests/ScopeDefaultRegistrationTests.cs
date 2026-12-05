namespace Tharga.Team.Service.Tests;

/// <summary>
/// A scope a module offers by default, and a host's own registration of the same name: the host's wins, whichever runs first, so the order of the
/// host's registration against the module's cannot fail (Tharga/Team#608).
/// </summary>
public class ScopeDefaultRegistrationTests
{
    private const string Scope = "module:discover";

    [Fact]
    public void AModulesDefault_IsReplacedByTheHostsOwn_RegisteredAfter()
    {
        var registry = new ScopeRegistry();
        registry.RegisterDefault(Scope, AccessLevel.Viewer, "The module's.");

        registry.Register(Scope, AccessLevel.Administrator, "The host's.");

        var scope = Assert.Single(registry.All, x => x.Name == Scope);
        Assert.Equal(AccessLevel.Administrator, scope.DefaultMinimumLevel);
        Assert.Equal("The host's.", scope.Description);
    }

    [Fact]
    public void AModulesDefault_YieldsToTheHostsOwn_RegisteredBefore()
    {
        var registry = new ScopeRegistry();
        registry.Register(Scope, AccessLevel.Administrator, "The host's.");

        registry.RegisterDefault(Scope, AccessLevel.Viewer, "The module's.");

        var scope = Assert.Single(registry.All, x => x.Name == Scope);
        Assert.Equal(AccessLevel.Administrator, scope.DefaultMinimumLevel);
        Assert.Equal("The host's.", scope.Description);
    }

    [Fact]
    public void AHostsOwnRegistration_CanBeGrantOnly_OverAModulesDefault()
    {
        var registry = new ScopeRegistry();
        registry.RegisterDefault(Scope, AccessLevel.Viewer, "The module's.");

        registry.RegisterGrantOnly(Scope, "The host's.");

        Assert.True(Assert.Single(registry.All, x => x.Name == Scope).GrantOnly);
        Assert.DoesNotContain(Scope, registry.GetScopesForAccessLevel(AccessLevel.Owner));
    }

    [Fact]
    public void TwoDefaultsForOneName_TheFirstStays()
    {
        var registry = new ScopeRegistry();
        registry.RegisterDefault(Scope, AccessLevel.Viewer, "The first module's.");

        registry.RegisterDefault(Scope, AccessLevel.User, "The second module's.");

        Assert.Equal("The first module's.", Assert.Single(registry.All, x => x.Name == Scope).Description);
    }

    [Fact]
    public void AReplacedDefault_KeepsItsPlaceInTheCatalogue()
    {
        var registry = new ScopeRegistry();
        registry.Register("a:first", AccessLevel.Viewer);
        registry.RegisterDefault(Scope, AccessLevel.Viewer);
        registry.Register("z:last", AccessLevel.Viewer);

        registry.Register(Scope, AccessLevel.User, "The host's.");

        Assert.Equal(["a:first", Scope, "z:last"], registry.All.Select(x => x.Name));
    }

    /// <summary>Only a default gives way: two registrations by <see cref="ScopeRegistry.Register(string,AccessLevel,string)"/> still disagree, and are refused.</summary>
    [Fact]
    public void TheSameNameRegisteredTwice_IsStillRefused_AfterADefaultWasReplaced()
    {
        var registry = new ScopeRegistry();
        registry.RegisterDefault(Scope, AccessLevel.Viewer);
        registry.Register(Scope, AccessLevel.User);

        Assert.Throws<InvalidOperationException>(() => registry.Register(Scope, AccessLevel.Administrator));
    }

    [Fact]
    public void AnOverride_AppliesToADefault_AsToAnyScope()
    {
        var registry = new ScopeRegistry();
        registry.Override(Scope, AccessLevel.Administrator);

        registry.RegisterDefault(Scope, AccessLevel.Viewer, "The module's.");

        Assert.Equal(AccessLevel.Administrator, Assert.Single(registry.All, x => x.Name == Scope).DefaultMinimumLevel);
        Assert.Empty(registry.UnmatchedOverrides);
    }
}
