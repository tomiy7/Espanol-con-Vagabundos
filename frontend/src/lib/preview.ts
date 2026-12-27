// Pregled iz Directusa: preview adrese nose ?preview=<PREVIEW_SECRET>. Samo na serveru.
export function getPreviewSecret(value: string | string[] | undefined): string | undefined {
    const secret = process.env.PREVIEW_SECRET;

    return secret && value === secret ? secret : undefined;
}
