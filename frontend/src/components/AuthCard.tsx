import type { ReactNode } from "react";

// Kartica u stilu stranice za registraciju: potvrda mejla, zaboravljena i nova lozinka.

export const authInputClass =
    "rounded-2xl border border-zinc-200 bg-zinc-50 px-4 py-3 text-zinc-900 outline-none transition focus:border-lavender focus:bg-white focus:ring-4 focus:ring-lavender/30";

export const authButtonClass =
    "rounded-full bg-lavender px-6 py-4 font-medium text-zinc-900 transition hover:shadow-md disabled:cursor-not-allowed disabled:opacity-50";

export const authLinkClass =
    "font-semibold text-zinc-900 underline decoration-lavender decoration-2 underline-offset-4 transition hover:text-zinc-600";

export function AuthCard({
    title,
    description,
    children,
}: {
    title: string;
    description?: ReactNode;
    children?: ReactNode;
}) {
    return (
        <main className="flex w-full flex-1 justify-center bg-mist px-4 py-12 sm:px-6 sm:py-16">
            <div className="w-full max-w-lg">
                <div className="rounded-3xl border border-zinc-200 bg-white p-6 shadow-sm sm:p-8 md:p-10">
                    <div className="mb-6">
                        <h1 className="text-2xl font-semibold text-zinc-900">
                            {title}
                        </h1>

                        {description && (
                            <div className="mt-2 text-zinc-500">{description}</div>
                        )}
                    </div>

                    {children}
                </div>
            </div>
        </main>
    );
}

export function AuthAlert({
    tone,
    children,
}: {
    tone: "error" | "success";
    children: ReactNode;
}) {
    const toneClass =
        tone === "error"
            ? "border-red-200 bg-red-50 text-red-600"
            : "border-green-200 bg-green-50 text-green-700";

    return (
        <div
            role={tone === "error" ? "alert" : "status"}
            className={`mb-6 rounded-2xl border px-4 py-3 text-sm ${toneClass}`}
        >
            {children}
        </div>
    );
}
