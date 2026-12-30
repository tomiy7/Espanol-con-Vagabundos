type NamedUser = { firstName?: string; username?: string; gender?: string } | null | undefined;

/** "Vagabunda Ana" / "Vagabundo Marko"; bez poznatog pola samo ime. */
export function vagabundoName(user: NamedUser, fallback = "") {
    const name = user?.firstName || user?.username || fallback;
    const gender = user?.gender?.trim().toLowerCase() ?? "";

    if (["female", "žensko", "zensko"].includes(gender)) return `Vagabunda ${name}`;
    if (["male", "muško", "musko"].includes(gender)) return `Vagabundo ${name}`;

    return name;
}
