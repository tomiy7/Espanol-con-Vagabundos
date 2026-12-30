"use client";

import Link from "next/link";
import { useState } from "react";
import { AuthCard, authLinkClass } from "../../src/components/AuthCard";
import { ResendConfirmationButton } from "../../src/components/ResendConfirmationButton";
import { getPasswordProblems } from "../../src/lib/auth/password";
import { EMAIL_MAX_LENGTH, isValidEmail } from "../../src/lib/auth/email";
import { REQUEST_TIMEOUT_MS } from "../../src/lib/api/timeout";

type FieldName =
    | "username"
    | "email"
    | "password"
    | "confirmPassword"
    | "phone"
    | "firstName"
    | "lastName"
    | "gender";

// Baza cuva najvise 50 karaktera za ime i prezime.
const NAME_MAX_LENGTH = 50;

async function isAvailable(
    kind: "username" | "email",
    value: string
): Promise<boolean> {
    const res = await fetch(
        `${process.env.NEXT_PUBLIC_AUTH_URL}/auth/check-${kind}?${kind}=${encodeURIComponent(value)}`,
        { signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS) }
    );

    if (!res.ok) {
        throw new Error("Availability check failed");
    }

    const data = await res.json();

    return data.available === true;
}

function FieldError({
                        id,
                        message,
                    }: {
    id: string;
    message?: string;
}) {
    if (!message) {
        return null;
    }

    return (
        <p
            id={id}
            role="alert"
            className="flex items-start gap-1.5 text-sm text-red-600"
        >
            <svg
                aria-hidden="true"
                viewBox="0 0 20 20"
                fill="currentColor"
                className="mt-0.5 h-4 w-4 shrink-0"
            >
                <path
                    fillRule="evenodd"
                    d="M10 18a8 8 0 100-16 8 8 0 000 16zM9 6a1 1 0 112 0v4a1 1 0 11-2 0V6zm1 8a1 1 0 100-2 1 1 0 000 2z"
                    clipRule="evenodd"
                />
            </svg>

            <span>{message}</span>
        </p>
    );
}

export default function RegisterPage() {
    // Greška vezana za jedno polje (prikazuje se ispod tog polja)
    const [fieldError, setFieldError] = useState<{
        field: FieldName;
        message: string;
    } | null>(null);

    // Opšta greška (server ne radi, nepoznata greška...)
    const [formError, setFormError] = useState("");

    const [loading, setLoading] = useState(false);

    // Posle uspesne registracije: adresa na koju je poslat mejl za potvrdu
    const [registeredEmail, setRegisteredEmail] = useState("");

    const baseInput =
        "rounded-2xl border px-4 py-3 text-zinc-900 outline-none transition focus:bg-white focus:ring-4";

    const okInput =
        "border-zinc-200 bg-zinc-50 focus:border-lavender focus:ring-lavender/30";

    const badInput =
        "border-red-400 bg-red-50 focus:border-red-500 focus:ring-red-200";

    function inputClass(field: FieldName) {
        return `${baseInput} ${
            fieldError?.field === field ? badInput : okInput
        }`;
    }

    function errorFor(field: FieldName) {
        return fieldError?.field === field
            ? fieldError.message
            : undefined;
    }

    function showFieldError(field: FieldName, message: string) {
        setFieldError({ field, message });

        document.getElementById(field)?.focus();
    }

    function handleChange(
        e: React.ChangeEvent<
            HTMLInputElement | HTMLSelectElement
        >
    ) {
        if (fieldError?.field === e.target.name) {
            setFieldError(null);
        }

        setFormError("");
    }

    async function handleSubmit(e: React.FormEvent<HTMLFormElement>) {
        e.preventDefault();

        setFieldError(null);
        setFormError("");
        setLoading(true);

        // Polja nisu kontrolisana (bez value): tekst upisan pre nego sto se JavaScript ucita ostaje sacuvan.
        const data = new FormData(e.currentTarget);
        const read = (field: FieldName) => String(data.get(field) ?? "");

        const firstName = read("firstName").trim();
        const lastName = read("lastName").trim();
        const gender = read("gender");
        const username = read("username").trim();
        // Malim slovima, jer Auth pri prijavi razlikuje velika i mala slova u mejlu.
        const email = read("email").trim().toLowerCase();
        const phone = read("phone").trim();
        const password = read("password");
        const confirmPassword = read("confirmPassword");

        try {
            // 1. FORMAT, redom kojim su polja u formi

            if (!firstName) {
                showFieldError("firstName", "Ime je obavezno.");
                return;
            }

            if (firstName.length > NAME_MAX_LENGTH) {
                showFieldError("firstName", `Ime može imati najviše ${NAME_MAX_LENGTH} karaktera.`);
                return;
            }

            if (!lastName) {
                showFieldError("lastName", "Prezime je obavezno.");
                return;
            }

            if (lastName.length > NAME_MAX_LENGTH) {
                showFieldError("lastName", `Prezime može imati najviše ${NAME_MAX_LENGTH} karaktera.`);
                return;
            }

            if (!gender) {
                showFieldError("gender", "Izaberi pol.");
                return;
            }

            if (!/^[A-Za-z0-9_]{3,30}$/.test(username)) {
                showFieldError(
                    "username",
                    "Korisničko ime mora imati između 3 i 30 karaktera i može sadržati samo slova, brojeve i _"
                );
                return;
            }

            if (email.length > EMAIL_MAX_LENGTH) {
                showFieldError("email", `Email može imati najviše ${EMAIL_MAX_LENGTH} karaktera.`);
                return;
            }

            if (!isValidEmail(email)) {
                showFieldError("email", "Unesi validnu email adresu.");
                return;
            }

            // Isto pravilo kao na backend-u: posle 06 / +3816 ide 7 ili 8 cifara.
            if (!/^(\+381|0)6\d{7,8}$/.test(phone)) {
                showFieldError(
                    "phone",
                    "Telefon mora biti u formatu 06XXXXXXX(X) ili +3816XXXXXXX(X), bez razmaka."
                );
                return;
            }

            const passwordProblems = getPasswordProblems(password);

            if (passwordProblems.length > 0) {
                showFieldError(
                    "password",
                    `Lozinka mora imati: ${passwordProblems.join(", ")}.`
                );
                return;
            }

            if (password !== confirmPassword) {
                showFieldError("confirmPassword", "Lozinke se ne podudaraju.");
                return;
            }

            // 2. ZAUZETOST

            if (!(await isAvailable("username", username))) {
                showFieldError(
                    "username",
                    "Korisničko ime je već zauzeto. Izaberi drugo."
                );
                return;
            }

            if (!(await isAvailable("email", email))) {
                showFieldError(
                    "email",
                    "Email je već zauzet. Izaberi drugi ili se prijavi."
                );
                return;
            }

            // SLANJE

            const res = await fetch(
                `${process.env.NEXT_PUBLIC_AUTH_URL}/auth/register`,
                {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                    },
                    body: JSON.stringify({
                        username,
                        email,
                        phone,
                        password,
                        confirmPassword,
                        firstName,
                        lastName,
                        gender,
                    }),
                    signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS),
                }
            );

            const result = await res.json().catch(() => null);

            if (!res.ok) {
                const text = String(
                    result?.message || ""
                ).toLowerCase();

                // Neko je u međuvremenu zauzeo korisničko ime / email
                if (res.status === 409 && text.includes("username")) {
                    showFieldError(
                        "username",
                        "Korisničko ime je već zauzeto. Izaberi drugo."
                    );
                    return;
                }

                if (res.status === 409 && text.includes("email")) {
                    showFieldError(
                        "email",
                        "Email je već zauzet. Izaberi drugi ili se prijavi."
                    );
                    return;
                }

                // Poruke servera su na engleskom, pa prikazujemo nasu.
                setFormError(
                    res.status === 400
                        ? "Registracija nije uspela. Proveri unete podatke i pokušaj ponovo."
                        : "Registracija trenutno nije uspela. Pokušaj ponovo za koji minut."
                );
                return;
            }

            // Nalog je napravljen, ali prijava ceka potvrdu mejla (link stize na email).
            setRegisteredEmail(result?.email || email);
        } catch {
            setFormError("Greška pri povezivanju sa serverom. Pokušaj ponovo.");
        } finally {
            setLoading(false);
        }
    }

    if (registeredEmail) {
        return (
            <AuthCard
                title="Proveri svoj mejl 📬"
                description={
                    <>
                        Poslali smo link za potvrdu na{" "}
                        <strong className="text-zinc-900">{registeredEmail}</strong>.
                        Klikni na link (važi 24 h) i odmah ćeš biti prijavljen/a.
                    </>
                }
            >
                <div className="flex flex-col gap-5">
                    <p className="text-sm text-zinc-500">
                        Ne vidiš mejl? Proveri spam folder ili zatraži novi link.
                    </p>

                    <ResendConfirmationButton email={registeredEmail} />

                    <p className="text-sm text-zinc-600">
                        Već si potvrdio/la?{" "}
                        <Link href="/login" className={authLinkClass}>
                            Prijavi se
                        </Link>
                    </p>
                </div>
            </AuthCard>
        );
    }

    return (
        <div className="flex flex-1 flex-col bg-mist">

            {/* HERO */}

            <section className="w-full bg-sky">
                <div className="mx-auto w-full max-w-6xl px-6 py-14 text-center">

                    <h1 className="mb-3 text-4xl font-semibold text-zinc-900 md:text-5xl">
                        Pridruži nam se 👋
                    </h1>

                    <p className="mx-auto max-w-xl text-zinc-700">
                        Napravi svoj nalog i kreni na svoje
                        putovanje kroz španski jezik.
                    </p>

                </div>
            </section>


            {/* REGISTER CONTENT */}

            <main className="mx-auto flex w-full max-w-6xl flex-1 justify-center px-6 py-16">

                <div className="w-full max-w-2xl">

                    <div className="rounded-3xl border border-zinc-200 bg-white p-6 shadow-sm sm:p-8 md:p-10">

                        <div className="mb-8">

                            <h2 className="text-2xl font-semibold text-zinc-900">
                                Registracija
                            </h2>

                            <p className="mt-2 text-zinc-500">
                                Popuni svoje podatke i postani deo naše
                                zajednice.
                            </p>

                        </div>


                        {formError && (
                            <div
                                role="alert"
                                className="mb-6 rounded-2xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600"
                            >
                                {formError}
                            </div>
                        )}


                        <form
                            onSubmit={handleSubmit}
                            noValidate
                            className="flex flex-col gap-5"
                        >

                            {/* IME I PREZIME */}

                            <div className="grid grid-cols-1 gap-5 md:grid-cols-2">

                                <div className="flex flex-col gap-2">

                                    <label
                                        htmlFor="firstName"
                                        className="text-sm font-medium text-zinc-700"
                                    >
                                        Ime{" "}
                                        <span className="text-red-500">
                                            *
                                        </span>
                                    </label>

                                    <input
                                        id="firstName"
                                        name="firstName"
                                        onChange={handleChange}
                                        required
                                        aria-invalid={
                                            fieldError?.field === "firstName"
                                        }
                                        aria-describedby="firstName-error"
                                        className={inputClass("firstName")}
                                    />

                                    <FieldError
                                        id="firstName-error"
                                        message={errorFor("firstName")}
                                    />

                                </div>


                                <div className="flex flex-col gap-2">

                                    <label
                                        htmlFor="lastName"
                                        className="text-sm font-medium text-zinc-700"
                                    >
                                        Prezime{" "}
                                        <span className="text-red-500">
                                            *
                                        </span>
                                    </label>

                                    <input
                                        id="lastName"
                                        name="lastName"
                                        onChange={handleChange}
                                        required
                                        aria-invalid={
                                            fieldError?.field === "lastName"
                                        }
                                        aria-describedby="lastName-error"
                                        className={inputClass("lastName")}
                                    />

                                    <FieldError
                                        id="lastName-error"
                                        message={errorFor("lastName")}
                                    />

                                </div>

                            </div>


                            {/* POL */}

                            <div className="flex flex-col gap-2">

                                <label
                                    htmlFor="gender"
                                    className="text-sm font-medium text-zinc-700"
                                >
                                    Pol{" "}
                                    <span className="text-red-500">
                                        *
                                    </span>
                                </label>

                                <select
                                    id="gender"
                                    name="gender"
                                    onChange={handleChange}
                                    required
                                    aria-invalid={
                                        fieldError?.field === "gender"
                                    }
                                    aria-describedby="gender-error"
                                    className={inputClass("gender")}
                                >
                                    <option value="">
                                        Izaberi pol
                                    </option>

                                    <option value="Female">
                                        Žensko
                                    </option>

                                    <option value="Male">
                                        Muško
                                    </option>

                                </select>

                                <FieldError
                                    id="gender-error"
                                    message={errorFor("gender")}
                                />

                            </div>


                            {/* KORISNIČKO IME */}

                            <div className="flex flex-col gap-2">

                                <label
                                    htmlFor="username"
                                    className="text-sm font-medium text-zinc-700"
                                >
                                    Korisničko ime{" "}
                                    <span className="text-red-500">
                                        *
                                    </span>
                                </label>

                                <input
                                    id="username"
                                    name="username"
                                    onChange={handleChange}
                                    maxLength={30}
                                    required
                                    aria-invalid={
                                        fieldError?.field === "username"
                                    }
                                    aria-describedby="username-error"
                                    className={inputClass("username")}
                                />

                                <FieldError
                                    id="username-error"
                                    message={errorFor("username")}
                                />

                            </div>


                            {/* EMAIL */}

                            <div className="flex flex-col gap-2">

                                <label
                                    htmlFor="email"
                                    className="text-sm font-medium text-zinc-700"
                                >
                                    Email{" "}
                                    <span className="text-red-500">
                                        *
                                    </span>
                                </label>

                                <input
                                    id="email"
                                    name="email"
                                    type="email"
                                    onChange={handleChange}
                                    maxLength={254}
                                    required
                                    aria-invalid={
                                        fieldError?.field === "email"
                                    }
                                    aria-describedby="email-error"
                                    className={inputClass("email")}
                                />

                                <FieldError
                                    id="email-error"
                                    message={errorFor("email")}
                                />

                            </div>


                            {/* TELEFON */}

                            <div className="flex flex-col gap-2">

                                <label
                                    htmlFor="phone"
                                    className="text-sm font-medium text-zinc-700"
                                >
                                    Telefon{" "}
                                    <span className="text-red-500">
                                        *
                                    </span>
                                </label>

                                <input
                                    id="phone"
                                    name="phone"
                                    type="tel"
                                    onChange={handleChange}
                                    required
                                    aria-invalid={
                                        fieldError?.field === "phone"
                                    }
                                    aria-describedby="phone-error"
                                    className={inputClass("phone")}
                                />

                                <FieldError
                                    id="phone-error"
                                    message={errorFor("phone")}
                                />

                            </div>


                            {/* LOZINKE */}

                            <div className="grid grid-cols-1 gap-5 md:grid-cols-2">

                                <div className="flex flex-col gap-2">

                                    <label
                                        htmlFor="password"
                                        className="text-sm font-medium text-zinc-700"
                                    >
                                        Lozinka{" "}
                                        <span className="text-red-500">
                                            *
                                        </span>
                                    </label>

                                    <input
                                        id="password"
                                        name="password"
                                        type="password"
                                        onChange={handleChange}
                                        required
                                        aria-invalid={
                                            fieldError?.field === "password"
                                        }
                                        aria-describedby="password-error"
                                        className={inputClass("password")}
                                    />

                                    <FieldError
                                        id="password-error"
                                        message={errorFor("password")}
                                    />

                                </div>


                                <div className="flex flex-col gap-2">

                                    <label
                                        htmlFor="confirmPassword"
                                        className="text-sm font-medium text-zinc-700"
                                    >
                                        Potvrdi lozinku{" "}
                                        <span className="text-red-500">
                                            *
                                        </span>
                                    </label>

                                    <input
                                        id="confirmPassword"
                                        name="confirmPassword"
                                        type="password"
                                        onChange={handleChange}
                                        required
                                        aria-invalid={
                                            fieldError?.field ===
                                            "confirmPassword"
                                        }
                                        aria-describedby="confirmPassword-error"
                                        className={inputClass("confirmPassword")}
                                    />

                                    <FieldError
                                        id="confirmPassword-error"
                                        message={errorFor("confirmPassword")}
                                    />

                                </div>

                            </div>


                            {/* USLOVI */}

                            <p className="text-center text-xs leading-5 text-zinc-500">
                                Registracijom prihvataš{" "}
                                <Link href="/uslovi-koriscenja" target="_blank" className="font-semibold text-zinc-700 underline underline-offset-2">
                                    Uslove korišćenja
                                </Link>{" "}
                                i{" "}
                                <Link href="/politika-privatnosti" target="_blank" className="font-semibold text-zinc-700 underline underline-offset-2">
                                    Politiku privatnosti
                                </Link>
                                .
                            </p>


                            {/* SUBMIT */}

                            <button
                                type="submit"
                                disabled={loading}
                                className="mt-3 rounded-full bg-lavender px-6 py-4 font-medium text-zinc-900 transition hover:shadow-md disabled:cursor-not-allowed disabled:opacity-50"
                            >
                                {loading
                                    ? "Registrujem..."
                                    : "Registruj se"}
                            </button>


                            {/* LOGIN */}

                            <div className="mt-2 text-center text-sm text-zinc-600">

                                Već imaš nalog?{" "}

                                <Link
                                    href="/login"
                                    className="font-semibold text-zinc-900 underline decoration-lavender decoration-2 underline-offset-4 transition hover:text-zinc-600"
                                >
                                    Prijavi se
                                </Link>

                            </div>

                        </form>

                    </div>

                </div>

            </main>

        </div>
    );
}