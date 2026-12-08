# Contributing to Tharga.Team

Thank you for helping. These are the rules a pull request is reviewed against. They are the parts of the maintainer's own
working rules that apply to a change in this repository, so following them is what gets a change merged without a round
of fixes.

## Before you start

- **Work from a GitHub issue.** Pick an open one, or open one that says what is wrong or missing and why. One issue per
  pull request.
- **Read "Design Direction" in [.claude/mission.md](.claude/mission.md)** before adding a service, a package, a contract
  or a component, or changing authorization or persistence. Every change moves towards that target architecture or is
  neutral to it, never away.
- **Branch from `master`**, named for the issue: `<type>/<issue number>-<a few words>`, for example
  `fix/629-team-menu-refusals`. The type is the conventional-commit type of the work: `feature`, `fix`, `docs`, `chore`.

## Build and test

- Install the .NET 10 and .NET 11 SDKs. Every library targets `net10.0` and `net11.0`, and both are built and tested.
- From the repository root:
  ```bash
  dotnet build Tharga.Team.sln -c Release
  dotnet test --solution Tharga.Team.sln -c Release
  ```
  Run from the root: `global.json` there selects Microsoft.Testing.Platform, and a run from another folder misses it.
- **Read the test count, not only the exit code.** "Zero tests ran" is a failure that looks like a quick pass.
- **A clean build has no warnings** (`--no-incremental`, since an incremental build hides warnings in projects it skips).
  Fix a warning where the code is wrong. Where the pattern is deliberate, wrap the smallest span in
  `#pragma warning disable`/`restore` with a one-line reason on the `disable` line.
- The full suite passes before every commit. Never commit a failing test.

## Code

- **Tests come first.** Every new function gets tests. A bug fix starts with a test that fails before the fix.
- **Assertions:** xunit's `Assert`. **Mocks:** whatever the test project already uses: NSubstitute, or Moq in
  `Tharga.Team.Blazor.Tests`. Never FluentAssertions 8.x (it needs a paid licence). Components are tested with bUnit.
- **No comments in code.** Two exceptions:
  - XML documentation on public types and members, which is expected.
  - A single-line comment where the code cannot say it, such as the reason for a suppressed warning.

  A section that needs paragraphs of explanation should be written differently.
- **Prefer:**
  - named constants for shared or repeated strings;
  - `init` over `set`;
  - functional patterns;
  - the command pattern for operations and side effects.
- **Feature code lives under `Features/<Name>`.** `Framework/<Name>` is only for code that several features reuse.
- **Text a user sees goes through a text key** (`TextKey`, listed in its catalogue's `All`) and `IThargaTextProvider`, so a
  host can translate it. `TextCatalogueAllTests` checks the catalogues; `TextCoverageTests` tracks the literals left.

### Authorization and services

Every first-level call, one that a user, a REST client or an MCP tool triggers, goes through a scope-checked service.
A service is one of three kinds:

| Kind | Marked by | Rule |
|---|---|---|
| **Gated** | `[RequireScope]` on every method | All-or-nothing: an unattributed method fails closed. The interface is wholly team-bound (every method names the team in its first argument) or wholly system-wide. |
| **Filtered** | its XML docs say so | A first-level read that names no team. It works out the caller's scopes per item and leaves out what they may not see. |
| **Internal** | `[EditorBrowsable(Never)]` and its XML docs | A contract a host implements, unchecked so the framework can read while it builds the very claims that would authorize the read. **Never injected by a component, controller or MCP provider.** |

Architecture tests such as `ComponentInjectionArchitectureTests` guard the last rule. If the gated service has no
method for what you need, adding one is the fix, not injecting the internal one. A library registers all of its own
services, with `TryAdd` so a host can still replace one.

### Persistence

Enums are stored by name: `[BsonRepresentation(BsonType.String)]` on the property, nullable enums and enums in arrays
included, and a test that asserts the stored BSON type. The driver's default is the ordinal, which silently changes
meaning when a member is inserted.

### Blazor components

- **Cancel is the rightmost button** in a dialog's button row, and is the shared `CancelButton`, never a hand-made one.
  `DialogButtonOrderTests` scans the markup for it.
- **The button row stays at the lower right** when a dialog is resized. The dialog's root is a full-height vertical
  `RadzenStack` with `JustifyContent.SpaceBetween`: the content in one inner stack, the buttons in a horizontal one with
  `JustifyContent.End`.
- **A page shows no heading repeating its name:** the breadcrumb says where you are. `<PageTitle>` stays.

## Dependencies

- Microsoft.* and System.* packages are referenced per framework, with their versions in `Directory.Build.props`: the
  10.x line for `net10.0` and the 11.x line for `net11.0`. Never an 11.x package on `net10.0`.
- A package held at an older version has a comment beside it in its `.csproj` saying why. Leave it, unless lifting the
  hold is the point of your change.
- Package updates go in a commit of their own, `chore(deps): nuget update`, not inside a feature commit.

## Commits and pull requests

- **Conventional commits on one line:** `feat:`, `fix:`, `docs:`, `test:`, `chore:`, `ci:`.
- **The pull request description becomes the release notes.** Write it for someone using the packages: what changed,
  why, and how to use it, with no internal implementation detail. End with `Closes #<issue>`.
- **Versions:** a patch is fixes only. Any new public API raises the minor version: a type, a member, a parameter, a text
  key. So does anything a consumer must act on. The rule and the version line are in
  [.github/workflows/build.yml](.github/workflows/build.yml); say in the description that your change adds public API.
- **A new member on a public interface** goes under **Breaking for implementers** in the description, naming the
  interface and each member. Keep it abstract: no default implementation that forwards or throws.

## Working with an AI agent

The repository's agent instructions are in [.claude/CLAUDE.md](.claude/CLAUDE.md). In a fork they run in contributor
mode: they work from this file and `.claude/mission.md`, without the maintainer's private notes. Say in the pull request
description that the private references were not read, so the review checks the change against the target architecture
itself.
