// Obnavljanje i gasenje sesije preko refresh tokena (POST /auth/refresh i /auth/logout).
// Refresh token je jednokratan: posle svakog obnavljanja server vraca nov, a stari ponistava.

import { getApiBaseUrl } from "../api/config";
import { REQUEST_TIMEOUT_MS } from "../api/timeout";
import {
    clearTokens,
    decodeJwtPayload,
    getAccessToken,
    getTokenExpiresAt,
    isTokenPair,
    notifyAuthChange,
    readStoredAccessToken,
    readStoredRefreshToken,
    setTokens,
} from "./tokens";

let inFlight: Promise<boolean> | null = null;
// Refresh token za koji server nije odgovorio: ne pokusavamo u krug, vec tek posle osvezavanja strane.
let unreachableFor: string | null = null;

function isExpired(accessToken: string) {
    const payload = decodeJwtPayload(accessToken);
    const expiresAt = payload ? getTokenExpiresAt(payload) : null;

    return expiresAt !== null && expiresAt <= Date.now();
}

/** Access token je istekao, ali sesija jos moze da se obnovi: ne znamo da li je korisnik prijavljen. */
export function isSessionPending() {
    const refreshToken = readStoredRefreshToken();

    return (
        readStoredAccessToken() !== null &&
        refreshToken !== null &&
        refreshToken !== unreachableFor &&
        getAccessToken() === null
    );
}

async function requestNewTokens(staleAccessToken: string | null): Promise<boolean> {
    // Drugi tab je mozda vec obnovio sesiju dok smo cekali red.
    const current = getAccessToken();
    if (current && current !== staleAccessToken) return true;

    const refreshToken = readStoredRefreshToken();
    if (!refreshToken) {
        clearTokens();
        return false;
    }

    let status = 0;
    let data: unknown = null;

    try {
        const response = await fetch(`${getApiBaseUrl("auth")}/auth/refresh`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ refreshToken }),
            signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS),
        });

        status = response.status;
        data = await response.json().catch(() => null);
    } catch {
        // server nije dostupan
    }

    // U medjuvremenu se korisnik odjavio ili prijavio: ovaj odgovor vise ne vazi.
    if (readStoredRefreshToken() !== refreshToken) return getAccessToken() !== null;

    if (status === 200 && isTokenPair(data) && !isExpired(data.accessToken)) {
        setTokens(data.accessToken, data.refreshToken);
        return true;
    }

    if (status === 0 || status >= 500) {
        // Prolazna greska: refresh token cuvamo za sledeci pokusaj.
        unreachableFor = refreshToken;
        notifyAuthChange();
        return false;
    }

    clearTokens();
    return false;
}

/** Trazi nov par tokena. staleAccessToken je token koji treba zameniti. Vraca da li je sesija vazeca. */
export function refreshSession(staleAccessToken: string | null = readStoredAccessToken()) {
    if (!inFlight) {
        const run = () => requestNewTokens(staleAccessToken);

        // Lock: dva taba ne smeju istovremeno da potrose isti jednokratni token.
        const request = async () =>
            navigator.locks ? await navigator.locks.request("auth-refresh", run) : await run();

        inFlight = request().finally(() => {
            inFlight = null;
        });
    }

    return inFlight;
}

/** Odjava: odmah lokalno, a refresh token se ponistava i na serveru. */
export function endSession() {
    const accessToken = getAccessToken();
    const refreshToken = readStoredRefreshToken();

    clearTokens();

    if (!accessToken || !refreshToken) return;

    fetch(`${getApiBaseUrl("auth")}/auth/logout`, {
        method: "POST",
        headers: { "Content-Type": "application/json", Authorization: `Bearer ${accessToken}` },
        body: JSON.stringify({ refreshToken }),
        keepalive: true,
    }).catch(() => {
        // Korisnik je lokalno odjavljen i kad server nije dostupan.
    });
}
