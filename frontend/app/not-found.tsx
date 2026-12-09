import Link from "next/link";
import StatusPage from "../src/components/StatusPage";

export const metadata = {
    title: "Stranica nije pronađena",
};

export default function NotFound() {
    return (
        <StatusPage
            code="404"
            title="Stranica nije pronađena"
            description="Ova stranica ne postoji ili je premeštena. Proveri adresu ili kreni od početne."
        >
            <Link
                href="/courses"
                className="rounded-full border border-zinc-300 px-6 py-3 font-medium text-zinc-900 transition hover:bg-zinc-50"
            >
                Pogledaj kurseve
            </Link>
        </StatusPage>
    );
}
