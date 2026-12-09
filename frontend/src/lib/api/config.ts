// Adrese servisa. process.env.NEXT_PUBLIC_* mora biti napisan doslovno,
// jer ga Next.js zamenjuje vrednoscu u vreme build-a.
export const API_URLS = {
    auth: process.env.NEXT_PUBLIC_AUTH_URL ?? "",
    courses: process.env.NEXT_PUBLIC_COURSES_URL ?? "",
    payments: process.env.NEXT_PUBLIC_PAYMENTS_URL ?? "",
    groups: process.env.NEXT_PUBLIC_GROUPS_URL ?? "",
    directus: process.env.NEXT_PUBLIC_DIRECTUS_URL ?? "",
} as const;

export type ApiService = keyof typeof API_URLS;

// Na serveru (Server Components) poziv moze ici unutrasnjom adresom u Docker mrezi,
// npr. COURSES_INTERNAL_URL=http://courses.api:8080. Citaju se u vreme izvrsavanja, ne build-a.
// Ako nije podesena, koristi se javna adresa.
function getInternalUrl(service: ApiService) {
    switch (service) {
        case "auth":
            return process.env.AUTH_INTERNAL_URL;
        case "courses":
            return process.env.COURSES_INTERNAL_URL;
        case "payments":
            return process.env.PAYMENTS_INTERNAL_URL;
        case "groups":
            return process.env.GROUPS_INTERNAL_URL;
        case "directus":
            return process.env.DIRECTUS_INTERNAL_URL;
    }
}

/** Adresa servisa: u pretrazivacu javna, na serveru unutrasnja (ako postoji). */
export function getApiBaseUrl(service: ApiService) {
    if (typeof window === "undefined") {
        const internal = getInternalUrl(service);

        if (internal) {
            return internal;
        }
    }

    return API_URLS[service];
}
