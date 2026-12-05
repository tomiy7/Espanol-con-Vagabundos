// Ista pravila kao na backend-u (RegisterRequestDto / ResetPasswordRequestDto).
// Koriste ih registracija i stranica za novu lozinku.

export function getPasswordProblems(password: string): string[] {
    const problems: string[] = [];

    if (password.length < 8) {
        problems.push("najmanje 8 karaktera");
    }

    if (!/[a-z]/.test(password)) {
        problems.push("malo slovo");
    }

    if (!/[A-Z]/.test(password)) {
        problems.push("veliko slovo");
    }

    if (!/\d/.test(password)) {
        problems.push("broj");
    }

    if (!/[^A-Za-z0-9\s]/.test(password)) {
        problems.push("specijalni karakter (npr. ! ? # $ %)");
    }

    return problems;
}
