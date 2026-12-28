// The team this tab works in (Tharga/Team#652), kept by the server in the tab's own session storage; the names match Constants.TabTeamSessionStorageKey and RequestTeam.Parameter.
const storageKey = 'tharga.team.tab';
const parameter = 'tharga-team';
const cookieName = 'selected_team_id';

let carrying = false;

export function tabTeam() {
    try {
        return sessionStorage.getItem(storageKey) || null;
    } catch {
        return null;
    }
}

function putTeamInCookie() {
    const team = tabTeam();
    if (!team) return;

    const cookie = `${cookieName}=${encodeURIComponent(team)}`;
    if (document.cookie.split('; ').includes(cookie)) return;

    document.cookie = `${cookie}; path=/`;
}

// A plain request (a download, a picture, a fetch) carries only the cookie, which every tab shares, so the tab in use keeps its own team there (Tharga/Team#685).
export function carryTabTeamInCookie() {
    if (carrying) return;
    carrying = true;

    window.addEventListener('focus', putTeamInCookie);
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'visible') putTeamInCookie();
    });

    if (document.hasFocus()) putTeamInCookie();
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
