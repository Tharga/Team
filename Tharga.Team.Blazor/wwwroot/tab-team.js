// The team this tab works in (Tharga/Team#652), kept by the server in the tab's own session storage; the names match Constants.TabTeamSessionStorageKey and RequestTeam.Parameter.
const storageKey = 'tharga.team.tab';
const parameter = 'tharga-team';

export function tabTeam() {
    try {
        return sessionStorage.getItem(storageKey) || null;
    } catch {
        return null;
    }
}

export function withTabTeam(address) {
    const team = tabTeam();
    if (!team || typeof address !== 'string') return address;

    try {
        const url = new URL(address, document.baseURI);
        url.searchParams.set(parameter, team);
        return url.toString();
    } catch {
        return address;
    }
}
