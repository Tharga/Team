namespace Tharga.Team;

/// <summary>
/// The few characters of an API key kept as <see cref="IApiKey.KeyHint"/>, so the key can be recognised once its value is hidden or locked
/// (Tharga/Team#662).
/// </summary>
/// <remarks>
/// <b>The end of the key, not its start.</b> A key is Base64 of its team key and its secret, so every key of a team starts with the same characters.
/// Six characters of the end carry at most five of the secret's, out of at least <see cref="ApiKeyOptions.KeyLengthFloor"/>.
/// </remarks>
internal static class ApiKeyHint
{
    internal const int Length = 6;

    /// <summary>The last <see cref="Length"/> characters of <paramref name="apiKey"/>, or null when there is no key or it is too short for them to be a small part of it.</summary>
    internal static string Of(string apiKey)
        => apiKey is { Length: >= Length * 4 } ? apiKey[^Length..] : null;
}
