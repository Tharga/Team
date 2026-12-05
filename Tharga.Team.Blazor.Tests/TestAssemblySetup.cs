using System.Runtime.CompilerServices;
using Bunit;

namespace Tharga.Team.Blazor.Tests;

/// <summary>Settings for every test in this assembly, made before the first test runs.</summary>
internal static class TestAssemblySetup
{
    /// <summary>
    /// How long a <c>WaitFor…</c> waits before it fails. bUnit's own default is one second, which a component's first load can take on a busy machine,
    /// with every test class and both target frameworks running at once. Then whichever test is unlucky is reported as canceled (Tharga/Team#619).
    /// </summary>
    /// <remarks>
    /// A wait ends as soon as its condition holds, so this costs a passing test nothing; only a test that is really failing takes longer to say so.
    /// </remarks>
    internal static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

#pragma warning disable CA2255 // A test assembly is no library: its settings are made once, before any test.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize() => BunitContext.DefaultWaitTimeout = WaitTimeout;
}
