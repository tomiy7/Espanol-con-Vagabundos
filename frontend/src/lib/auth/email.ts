export const EMAIL_MAX_LENGTH = 254;

export function isValidEmail(value: string) {
    return value.length <= EMAIL_MAX_LENGTH && /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value);
}

/**
 * Auth servis pri prijavi razlikuje velika i mala slova u mejlu, a nov nalog se pravi malim slovima.
 * Zato probamo adresu kako je upisana (stariji nalozi), pa malim slovima.
 */
export function emailVariants(value: string) {
    return [...new Set([value, value.toLowerCase()])];
}
