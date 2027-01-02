"use client";

// E-knjiga na strani kursa: cena (i akcija), kupovina ili preuzimanje ako je vec placena.

import { useAsync } from "../../hooks/useAsync";
import { useAuth } from "../../hooks/useAuth";
import type { CoursePrices } from "../../lib/api/courses";
import { getEbookAccess } from "../../lib/api/payments";
import BuyEbook from "./BuyEbook";
import EbookDownload from "./EbookDownload";
import { PriceTag, PromotionNote } from "./PriceTag";
import { useQuotes } from "./useQuotes";

export default function EbookSection({ courseId, price }: { courseId: string; price: number }) {
    const { user } = useAuth();
    const isStaff = user?.role === "professor" || user?.role === "admin";
    const quote = useQuotes(courseId, { ebook: price, group: null, pair: null, individual: null } satisfies CoursePrices).ebook;
    const access = useAsync(
        () => (user && !isStaff ? getEbookAccess(courseId) : Promise.resolve(null)),
        `${courseId}:${user?.id ?? "-"}:${isStaff}`
    );
    const canDownload = isStaff || (user && access.data?.hasAccess);

    return (
        <div className="mt-6 border-t border-zinc-200 pt-6">
            <p className="mb-2 font-semibold text-zinc-900">E-book uz kurs</p>
            <p className="text-sm leading-6 text-zinc-600">
                Dodatni materijal za učenje i vežbanje, uključen u cenu kursa. Samo e-book:{" "}
                <span className="font-semibold text-zinc-900"><PriceTag amount={price} quote={quote} /></span>
            </p>
            <div className="mt-3 empty:hidden"><PromotionNote quotes={[quote]} /></div>
            {canDownload ? <EbookDownload courseId={courseId} className="mt-4" /> : <BuyEbook courseId={courseId} />}
        </div>
    );
}
