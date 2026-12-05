import type { ReactNode } from "react";

// Kartica u stilu stranice za registraciju: potvrda mejla, zaboravljena i nova lozinka.

export const authInputClass =
    "rounded-2xl border border-zinc-200 bg-zinc-50 px-4 py-3 text-zinc-900 outline-none transition focus:border-[#d8c6ff] focus:bg-white focus:ring-4 focus:ring-[#d8c6ff]/30";

export const authButtonClass =
    "rounded-full bg-[#d8c6ff] px-6 py-4 font-medium text-zinc-900 transition hover:scale-[1.01] hover:shadow-md disabled:cursor-not-allowed disabled:opacity-50";

export const authLinkClass =
    "font-semibold text-zinc-900 underline decoration-[#d8c6ff] decoration-2 underline-offset-4 transition hover:text-zinc-600";

export function AuthCard({
    badge,
    title,
    description,
    children,
}: {
    badge: string;
    title: string;
    description?: ReactNode;
    children?: ReactNode;
}) {
    return (
        <main className="mx-auto flex w-full max-w-6xl flex-1 justify-center bg-white px-6 py-16">
            <div className="w-full max-w-lg">
                <div className="rounded-3xl border border-zinc-200 bg-white p-8 shadow-sm md:p-10">
                    <div className="mb-6">
                        <span className="mb-4 inline-block rounded-full bg-[#fff3c2] px-4 py-2 text-sm font-medium text-zinc-700">
                            {badge}
                        </span>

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
