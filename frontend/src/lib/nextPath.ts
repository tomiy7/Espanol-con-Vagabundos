/** Povratak posle prijave (?next=/putanja). Dozvoljene su samo putanje na ovom sajtu. */
export function readNextPath() {
    const next = new URLSearchParams(window.location.search).get("next");
    if (!next?.startsWith("/")) return "/";

    const url = new URL(next, window.location.origin);
    return url.origin === window.location.origin ? url.pathname + url.search + url.hash : "/";
}
