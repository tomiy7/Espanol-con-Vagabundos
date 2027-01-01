export type NoticeMessage = { type: "success" | "error"; text: string };

/** Poruka posle akcije; ne prikazuje nista dok poruke nema. */
export function Notice({ message, className = "" }: { message: NoticeMessage | null; className?: string }) {
    if (!message) return null;

    return (
        <p
            role={message.type === "error" ? "alert" : "status"}
            className={`rounded-2xl border px-4 py-3 text-sm ${
                message.type === "success"
                    ? "border-emerald-200 bg-emerald-50 text-emerald-800"
                    : "border-red-200 bg-red-50 text-red-700"
            } ${className}`}
        >
            {message.text}
        </p>
    );
}
