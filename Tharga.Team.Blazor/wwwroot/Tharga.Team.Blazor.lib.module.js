// Names this tab's team on its Blazor connection, read again for every connection, so a reload or a reconnect is given the claims of the tab's own team (Tharga/Team#652).
import { withTabTeam } from './tab-team.js';

function nameTheTabTeam(options) {
    if (!options) return;

    const configured = options.configureSignalR;
    options.configureSignalR = builder => {
        if (typeof configured === 'function') configured(builder);
        if (!builder || typeof builder.url !== 'string') return;

        const address = withTabTeam(builder.url);
        if (address !== builder.url) builder.withUrl(address);
    };
}

export function beforeServerStart(options) {
    nameTheTabTeam(options);
}

export function beforeStart(options) {
    nameTheTabTeam(options);
}
