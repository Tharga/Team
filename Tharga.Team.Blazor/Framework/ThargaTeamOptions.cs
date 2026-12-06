using Tharga.Team;
using Tharga.Team.Blazor.Features.Authentication;
using Tharga.Team.Service;
using Tharga.Team.Service.Audit;
using Tharga.Team.Service.Email;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Top-level options for configuring the Tharga Team via a single AddThargaTeam call.
/// All sub-options have sensible defaults. Configure only what you need.
/// </summary>
public class ThargaTeamOptions
{
    internal Type _emailSenderType;
    internal Type _userDirectoryServiceType;
    internal Type _iconStoreType;
    internal readonly List<Type> _iconSourceTypes = [];
    internal readonly List<Type> _apiKeyLifecycleHandlers = [];

    /// <summary>
    /// Options for the Blazor UI layer (title, team service types, auth state decoration).
    /// </summary>
    public ThargaBlazorOptions Blazor { get; } = new();

    /// <summary>
    /// Options for Azure AD / OIDC authentication.
    /// </summary>
    public ThargaAuthOptions Auth { get; } = new();

    /// <summary>
    /// The claim types that identify a user, in order; the first one present wins. Null (default) keeps the
    /// built-in resolution.
    /// </summary>
    /// <remarks>
    /// <b>On Microsoft Entra, set this to <c>[DirectoryClaimTypes.ObjectId]</c>.</b> By default a user is keyed
    /// on <c>sub</c> (via <c>NameIdentifier</c>), and Entra issues <c>sub</c> pairwise — a different value per
    /// application. Replacing the app registration then re-keys every user, and two applications in one tenant
    /// can never share user records. <c>oid</c> is the same for every application in the tenant.
    /// <para>
    /// <c>oid</c> matches both its raw form and the mapped
    /// <c>http://schemas.microsoft.com/identity/claims/objectidentifier</c>, so it works whether or not
    /// inbound claim mapping is on. There is no fallback beyond the listed types: a principal carrying none of
    /// them resolves to no user rather than to a second identity for the same person.
    /// </para>
    /// <para>
    /// It applies everywhere a user is identified: the stored user record (<see cref="IUser.Identity"/>), the
    /// claims built from it, the audit subject (<c>CallerUserIdentity</c>), support-case authorship and the MCP
    /// user id. <b>Changing it on a host with existing users re-keys them</b> — existing records were stored
    /// under the old claim and must be migrated, or every user gets a new record on next sign-in.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string> UserIdentityClaimTypes { get; set; }

    /// <summary>
    /// Options for API key authentication scheme.
    /// Set to null to skip API key authentication registration.
    /// </summary>
    public ApiKeyOptions ApiKey { get; set; } = new();

    /// <summary>
    /// Options for MVC controllers and Swagger. Set to null to skip.
    /// </summary>
    public ThargaControllerOptions Controllers { get; set; } = new();

    /// <summary>
    /// Configure scopes for access-level-based authorization.
    /// When null, scope registration is skipped and scope UI columns are hidden.
    /// </summary>
    public Action<ScopeRegistry> ConfigureScopes { get; set; }

    /// <summary>
    /// Change how a scope is granted without registering it: its level, whether it is grant-only, its group, whether
    /// its level grants it to API keys, its wording. Call <see cref="ScopeRegistry.Override"/> only
    /// (Tharga/Team#405).
    /// </summary>
    /// <remarks>
    /// <b>For the scopes a module registers before <see cref="ConfigureScopes"/> runs</b>, the toolkit's own among them,
    /// where <c>Register</c> throws on the duplicate. An override is kept by name and applied when the scope is read,
    /// so it does not depend on being called after the module, and it wins over what the module chose. A name nobody
    /// registers stops the application at startup.
    /// </remarks>
    public Action<ScopeRegistry> ConfigureScopeOverrides { get; set; }

    /// <summary>
    /// Configure tenant roles for role-based authorization within teams.
    /// When null, tenant role registration is skipped and role UI columns are hidden.
    /// </summary>
    public Action<TenantRoleRegistry> ConfigureTenantRoles { get; set; }

    /// <summary>
    /// Enable runtime-defined (dynamic) tenant roles: team administrators can create / update / delete their
    /// own custom roles per team (scopes constrained to app-registered scopes), managed via the
    /// <c>TenantRoleManager</c> component and surfaced alongside code-registered roles. When false (default),
    /// only code-registered roles apply and custom-role scopes are not resolved into claims.
    /// </summary>
    public bool EnableDynamicRoles { get; set; }

    /// <summary>
    /// The scope required to create / edit / delete a team's custom roles when <see cref="EnableDynamicRoles"/>
    /// is set (via the <c>TenantRoleManager</c> component and the service-layer authorization decorator).
    /// When null (default), <c>team:manage</c> is used. Set to a narrower scope (e.g. <c>access:manage</c>) to
    /// move custom-role administration onto a dedicated admin surface without granting the broad <c>team:manage</c>.
    /// </summary>
    public string DynamicRoleManageScope { get; set; }

    /// <summary>
    /// Keep who holds each system role in the application (Tharga/Team#607): users with <c>users:manage</c> assign and revoke the roles
    /// <see cref="ConfigureSystemRoles"/> defines on <c>UsersListView</c>, and an assigned role reaches the holder's claims without an
    /// <c>ITeamClaimsEnricher</c>. Default false: nothing is read, and roles come from the identity provider and the enricher only.
    /// </summary>
    /// <remarks>
    /// <b>Additive.</b> A person holds a role when the identity provider, the enricher or an assignment grants it, and revoking an assignment
    /// never takes away the others. Nobody can assign a role that grants more than they hold, so the first holder of a role comes from the
    /// identity provider or the enricher. Needs an <see cref="ISystemRoleAssignmentStore"/>; <c>Tharga.Team.MongoDB</c> registers one.
    /// </remarks>
    public bool EnableSystemRoleAssignments { get; set; }

    /// <summary>
    /// Configure system-level (global) scopes — the capabilities offered to system API keys (and, via role
    /// mapping, to privileged users). When null, system-scope registration is skipped.
    /// </summary>
    public Action<SystemScopeRegistry> ConfigureSystemScopes { get; set; }

    /// <summary>
    /// Map app/global roles (e.g. "Developer") to system scopes, so privileged users gain those scopes as
    /// claims (team-independent). When null, no role→system-scope mapping is applied.
    /// </summary>
    /// <remarks>
    /// Granting is where a scope's prerequisites take effect. <see cref="SystemTeamScopes.Read"/> in particular
    /// needs a team service that can list every team — see its remarks before mapping it on a host with its
    /// own <see cref="TeamServiceBase"/> derivative.
    /// </remarks>
    public Action<SystemRoleRegistry> ConfigureSystemRoles { get; set; }

    /// <summary>
    /// Options for audit logging. Set to null to skip audit registration.
    /// </summary>
    public AuditOptions Audit { get; set; }

    /// <summary>
    /// What deleting a team does. Defaults to <see cref="TeamDeleteMode.Soft"/> — the team is marked
    /// deleted and hidden from every read, and can be restored or purged afterwards.
    /// </summary>
    /// <remarks>
    /// <b>The default changed in 3.13.1.</b> Before it, <c>DeleteTeamAsync</c> removed the record and
    /// dropped the team's storage in one irreversible step. Nothing in the API changed and a deleted team
    /// still disappears from every read; what differs is that the document survives until purged, and that
    /// deleting no longer needs the elevated database privilege dropping storage requires
    /// (Tharga/Team#224).
    /// <para>
    /// Set it to <see cref="TeamDeleteMode.Hard"/> to keep the old behaviour — appropriate where a deletion
    /// must genuinely leave nothing behind, and where the deployment holds the privilege to drop a team's
    /// storage.
    /// </para>
    /// </remarks>
    public TeamDeleteMode TeamDeleteMode { get; set; } = TeamDeleteMode.Soft;

    /// <summary>
    /// Options for invitation email (SMTP), sent by <c>Tharga.Team.Email</c>'s <c>AddThargaEmailInvitations()</c>
    /// unless a custom email service is registered. Set to null to disable email.
    /// </summary>
    public EmailOptions Email { get; set; }

    /// <summary>
    /// Register a custom email sender implementation. When set, this takes precedence
    /// over the built-in SMTP sender regardless of EmailOptions.
    /// </summary>
    public void AddEmailService<T>() where T : class, ITeamEmailSender
    {
        _emailSenderType = typeof(T);
    }

    /// <summary>
    /// Register a handler that receives an API key's private token on create and recycle/regenerate,
    /// plus a tokenless signal on delete (see <see cref="IApiKeyLifecycleHandler"/>). May be called
    /// multiple times to register several handlers. Requires <see cref="ApiKey"/> to be set.
    /// </summary>
    public void AddApiKeyLifecycleHandler<THandler>() where THandler : class, IApiKeyLifecycleHandler
    {
        _apiKeyLifecycleHandlers.Add(typeof(THandler));
    }

    /// <summary>
    /// Register a custom external user directory (<see cref="IUserDirectoryService"/>), enabling user
    /// verification, the directory-only user listing, and directory deletion in user administration.
    /// For Microsoft Entra ID, use <c>AddThargaEntraUserDirectory</c> from the Tharga.Team.Entra package
    /// instead. When no directory is registered, those features are unavailable and their UI is hidden.
    /// </summary>
    public void AddUserDirectoryService<T>() where T : class, IUserDirectoryService
    {
        _userDirectoryServiceType = typeof(T);
    }

    /// <summary>
    /// Limits applied when accepting an icon (max size, allowed content types, max dimension).
    /// </summary>
    public IconOptions Icon { get; set; } = new();

    /// <summary>
    /// Runtime-adjustable icon display/behavior settings (Gravatar on/off + style, a generic default
    /// image, whether user/admin uploads are allowed). This instance is registered as a singleton, so
    /// changes made to it at runtime take effect live.
    /// </summary>
    public IconSettings IconSettings { get; } = new();

    /// <summary>
    /// Replace the icon <b>storage</b> backend (<see cref="IIconStore"/> — where icon bytes live). When
    /// not set, the built-in <c>MongoIconStore</c> (from <c>AddThargaTeamRepository</c>) is used. Supply a
    /// custom store (Azure Blob, S3, an existing DMS, …) here.
    /// </summary>
    public void AddIconStore<T>() where T : class, IIconStore
    {
        _iconStoreType = typeof(T);
    }

    /// <summary>
    /// Add an icon <b>source</b> (<see cref="IIconSource"/> — where a displayed image comes from). May be
    /// called multiple times; sources run in registration order <i>after</i> the built-in
    /// <see cref="StoredIconSource"/>, so a platform-stored icon takes precedence and custom sources fill
    /// in when none is set.
    /// </summary>
    public void AddIconSource<T>() where T : class, IIconSource
    {
        _iconSourceTypes.Add(typeof(T));
    }
}
