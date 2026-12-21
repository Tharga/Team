namespace Tharga.Team.Blazor.Features.Api;

/// <summary>UI model for a system-level API key (not bound to a team).</summary>
public record SystemApiKeyModel
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string ApiKey { get; init; }
    public string VisibleKey { get; set; }

    /// <summary>The key as the list shows it while its value is hidden: the end of its value when that is known (Tharga/Team#662).</summary>
    public string MaskedKey { get; init; }
    public string[] SystemScopes { get; init; } = [];
    public DateTime? ExpiryDate { get; init; }
    public DateTime? CreatedAt { get; init; }
    public DateTime? LastUsedAt { get; init; }
    public string CreatedBy { get; init; }

    /// <summary>The owning user's key for a personal key; null for a shared one.</summary>
    public string OwnerMemberKey { get; init; }

    /// <summary>Whether the key is personal ("private" in code, shown as "Personal").</summary>
    public bool IsPrivate => !string.IsNullOrEmpty(OwnerMemberKey);

    /// <summary>The name of the owner of a personal key, when it is known; null for a shared key (Tharga/Team#662).</summary>
    public string OwnerName { get; init; }

    public bool IsExpired => ExpiryDate.HasValue && ExpiryDate < DateTime.UtcNow;
    public DateTime? DisabledAt { get; init; }
    public string DisabledBy { get; init; }

    /// <inheritdoc cref="ApiKeyModel.IsDisabled"/>
    public bool IsDisabled => DisabledAt.HasValue;
}
