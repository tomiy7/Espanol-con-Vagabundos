export const EMAIL_MAX_LENGTH = 254;

export function isValidEmail(value: string) {
    return value.length <= EMAIL_MAX_LENGTH && /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value);
}
