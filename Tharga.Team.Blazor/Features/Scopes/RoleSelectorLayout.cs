namespace Tharga.Team.Blazor.Features.Scopes;

/// <summary>How <see cref="ScopeView"/> offers the roles to pick.</summary>
public enum RoleSelectorLayout
{
    /// <summary>A bar of buttons while the roles fit on one line, a searchable drop-down once they do not. The default.</summary>
    Auto,

    /// <summary>Always a bar with a button per role, wrapping over more lines when they do not fit.</summary>
    Bar,

    /// <summary>Always a searchable drop-down with a checkbox per role.</summary>
    DropDown
}

/// <summary>A role as the drop-down offers it: the name the reader sees and searches, and the identifier that is picked.</summary>
internal sealed record RoleChoice(string Value, string Text);

/// <summary>
/// Whether the roles still fit on one line of buttons (Tharga/Team#632).
/// </summary>
/// <remarks>
/// The page is not measured: on the server, before it is interactive, there is nothing to measure, and switching after the first paint
/// would show the bar for a moment. The width is estimated from the names the reader sees instead, so a few long names switch and many
/// short ones do not. A host whose layout is narrower or wider than the estimate assumes sets <see cref="RoleSelectorLayout.Bar"/> or
/// <see cref="RoleSelectorLayout.DropDown"/>.
/// </remarks>
internal static class RoleSelectorPresentation
{
    /// <summary>
    /// The estimated width, in characters, up to which a bar of role buttons fits on one line beside the access-level selector.
    /// </summary>
    public const int MaxBarLength = 80;

    /// <summary>What a button adds around its text, counted in characters.</summary>
    public const int ButtonPadding = 4;

    /// <summary>The estimated width of a bar with a button for each of <paramref name="texts"/>.</summary>
    public static int BarLength(IEnumerable<string> texts) => texts.Sum(text => (text?.Length ?? 0) + ButtonPadding);

    /// <summary>Whether to offer the roles as a drop-down rather than a bar.</summary>
    /// <param name="texts">The roles' names as they are shown.</param>
    /// <param name="layout">The host's choice. <see cref="RoleSelectorLayout.Auto"/> defers to the estimated width.</param>
    public static bool ShowAsDropDown(IEnumerable<string> texts, RoleSelectorLayout layout = RoleSelectorLayout.Auto)
        => layout switch
        {
            RoleSelectorLayout.Bar => false,
            RoleSelectorLayout.DropDown => true,
            _ => BarLength(texts) > MaxBarLength
        };
}
