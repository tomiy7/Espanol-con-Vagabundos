// Obnavljanje i gasenje sesije preko refresh tokena (POST /auth/refresh i /auth/logout).
// Refresh token je jednokratan: posle svakog obnavljanja server vraca nov, a stari ponistava.

import { getApiBaseUrl } from "../api/config";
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

// Iskoriscen token poslat posle 10 s server smatra kradjom i odjavljuje korisnika sa svih uredjaja.
// Zato se bez odgovora ponavlja samo jednom i odmah (2 x 4 s je ispod te granice).
const REFRESH_TIMEOUT_MS = 4_000;

let inFlight: Promise<boolean> | null = null;
// Refresh token uz koji je server javio prolaznu gresku: ne pokusavamo u krug, vec tek posle osvezavanja strane.
let unreachableFor: string | null = null;

// Mreza se vratila: dozvoli nov pokusaj bez osvezavanja strane.
if (typeof window !== "undefined") {
    window.addEventListener("online", () => {
        unreachableFor = null;
        notifyAuthChange();
    });
}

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

/** Da li je sesija ostala sacuvana, a samo trenutno ne moze da se obnovi (server ili mreza ne rade). */
export function isSessionUnreachable() {
    const refreshToken = readStoredRefreshToken();

    return refreshToken !== null && refreshToken === unreachableFor;
}

async function postRefresh(refreshToken: string) {
    const response = await fetch(`${getApiBaseUrl("auth")}/auth/refresh`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken }),
        signal: AbortSignal.timeout(REFRESH_TIMEOUT_MS),
    });

    // Telo mora da stigne celo: bez novog tokena stari vise ne vredi.
    const text = await response.text();
    let data: unknown = null;

    try {
        data = JSON.parse(text);
    } catch {
        // neispravan odgovor
    }

    return { status: response.status, data };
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

    // Bez mreze nista nije poslato, pa token sigurno jos vazi.
    if (!navigator.onLine) {
        unreachableFor = refreshToken;
        notifyAuthChange();
        return false;
    }

    const result = await postRefresh(refreshToken)
        .catch(() => postRefresh(refreshToken))
        .catch(() => null);
    const status = result?.status ?? 0;
    const data = result?.data;

    // U medjuvremenu se korisnik odjavio ili prijavio: ovaj odgovor vise ne vazi.
    if (readStoredRefreshToken() !== refreshToken) return getAccessToken() !== null;

    if (status === 200 && isTokenPair(data) && !isExpired(data.accessToken)) {
        setTokens(data.accessToken, data.refreshToken);
        return true;
    }

    if (status >= 500) {
        // Prolazna greska na serveru: stari token i dalje vazi, cuvamo ga za sledeci pokusaj.
        unreachableFor = refreshToken;
        notifyAuthChange();
        return false;
    }

    // Odbijen, ili ne znamo da li je iskoriscen (bez odgovora): korisnik se prijavljuje ponovo.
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
