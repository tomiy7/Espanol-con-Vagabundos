/** Koliko najduze cekamo odgovor servera pre nego sto korisniku javimo gresku. */
// Na serveru krace: kad strana padne, Next je iscrtava ponovo i jos jednom ceka isti servis.
export const REQUEST_TIMEOUT_MS = typeof window === "undefined" ? 5_000 : 10_000;
