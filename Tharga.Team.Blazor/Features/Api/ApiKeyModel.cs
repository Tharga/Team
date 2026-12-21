using Tharga.Team;

namespace Tharga.Team.Blazor.Features.Api;

public record ApiKeyModel
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string ApiKey { get; init; }
    public string VisibleKey { get; set; }

    /// <summary>The key as the list shows it while its value is hidden: the end of its value when that is known (Tharga/Team#662).</summary>
    public string MaskedKey { get; init; }
    public AccessLevel AccessLevel { get; init; }
    public string[] Roles { get; init; }
    public string[] ScopeOverrides { get; init; }
    public DateTime? ExpiryDate { get; init; }
    public DateTime? CreatedAt { get; init; }
    public string CreatedBy { get; init; }
    public string OwnerMemberKey { get; init; }
    public bool IsPrivate => !string.IsNullOrEmpty(OwnerMemberKey);

    /// <summary>The name of the owner of a personal key, when it is known; null for a shared key (Tharga/Team#662).</summary>
    public string OwnerName { get; init; }
    public DateTime? LastUsedAt { get; init; }
    public IReadOnlyList<Tag> Tags { get; init; } = Array.Empty<Tag>();
    public bool IsExpired => ExpiryDate.HasValue && ExpiryDate < DateTime.UtcNow;
    public DateTime? DisabledAt { get; init; }
    public string DisabledBy { get; init; }

    /// <summary>
    /// Disabled is a decision somebody made; expired is a date passing. They are shown differently on
    /// purpose — an operator who reads one as the other will either chase a key nobody turned off, or
    /// assume a contained key merely lapsed.
    /// </summary>
    public bool IsDisabled => DisabledAt.HasValue;
}
