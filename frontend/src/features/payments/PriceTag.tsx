import { formatRsd } from "../../lib/api/courses";
import type { Quote } from "../../lib/api/promotions";
import { lastPromotionDay } from "./labels";

/** Cena; u akciji precrtana redovna i nova. */
export function PriceTag({ amount, quote }: { amount: number; quote?: Quote }) {
    if (!quote || quote.discount <= 0 || quote.total === null) return <>{formatRsd(amount)}</>;

    return (
        <>
            <del className="mr-2 text-sm font-normal text-zinc-500">
                <span className="sr-only">Redovna cena </span>
                {formatRsd(quote.listPrice ?? amount)}
            </del>
            <span className="sr-only">Cena u akciji </span>
            {formatRsd(quote.total)}
        </>
    );
}

export function PromotionNote({ quotes }: { quotes: (Quote | undefined)[] }) {
    const promotions = new Map(
        quotes.flatMap((q) => (q?.promotion && q.discount > 0 ? [[q.promotion.name + q.promotion.endsAt, q.promotion] as const] : []))
    );

    return [...promotions.entries()].map(([key, promotion]) => (
        <p key={key} className="rounded-xl bg-sun/60 px-3 py-2 text-sm leading-6 text-zinc-800">
            <span className="font-semibold">{promotion.name}: {promotion.percent}% popusta.</span> Važi za upis do{" "}
            {lastPromotionDay(promotion.endsAt)}
        </p>
    ));
}
