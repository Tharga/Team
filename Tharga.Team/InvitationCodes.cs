using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Tharga.Team;

/// <summary>Members and teams as they are handed to a caller who may not share an invitation: without its code.</summary>
/// <remarks>
/// <b>Always a copy.</b> The row that was read may be the cached one, which accepting an invitation and building the claims read
/// too. The type is the host's own, so it is copied and set by reflection rather than through a member it would have to declare.
/// </remarks>
internal static class InvitationCodes
{
    private const BindingFlags DeclaredByTheType = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly ConcurrentDictionary<Type, Action<ITeamMember, Invitation>> Setters = new();

    /// <summary>Whether <paramref name="member"/> carries the code of an invitation.</summary>
    public static bool HasCode(ITeamMember member) => !string.IsNullOrEmpty(member?.Invitation?.InviteKey);

    /// <summary>
    /// A copy of <paramref name="member"/> whose invitation has no code, or null when its type cannot be copied without it: one
    /// that computes its invitation rather than holding it.
    /// </summary>
    public static ITeamMember Without(ITeamMember member)
    {
        if (!HasCode(member)) return member;

        var copy = (ITeamMember)Copy(member);
        Setters.GetOrAdd(member.GetType(), SetterOf)?.Invoke(copy, member.Invitation with { InviteKey = null });

        return HasCode(copy) ? null : copy;
    }

    /// <summary>A copy of <paramref name="team"/> with <paramref name="members"/> as its roster.</summary>
    public static ITeam<TMember> WithMembers<TMember>(ITeam<TMember> team, TMember[] members) where TMember : ITeamMember
    {
        var copy = (ITeam<TMember>)Copy(team);
        typeof(ITeam<TMember>).GetProperty(nameof(ITeam<TMember>.Members))!.SetValue(copy, members);

        return copy;
    }

    /// <summary>What sets the invitation of a <paramref name="type"/>: its own setter, or the field behind a property without one. Null when there is neither.</summary>
    private static Action<ITeamMember, Invitation> SetterOf(Type type)
    {
        var map = type.GetInterfaceMap(typeof(ITeamMember));
        var getter = map.TargetMethods[Array.IndexOf(map.InterfaceMethods, typeof(ITeamMember).GetProperty(nameof(ITeamMember.Invitation))!.GetMethod)];
        var property = getter.DeclaringType!.GetProperties(DeclaredByTheType).FirstOrDefault(x => x.GetMethod?.MethodHandle == getter.MethodHandle);
        if (property == null) return null;
        if (property.SetMethod != null) return property.SetValue;

        var field = getter.DeclaringType.GetField($"<{property.Name}>k__BackingField", DeclaredByTheType);
        return field == null ? null : field.SetValue;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = nameof(MemberwiseClone))]
    private static extern object Copy(object source);
}
