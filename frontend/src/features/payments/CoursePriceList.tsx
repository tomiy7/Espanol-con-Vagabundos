"use client";

import type { CoursePrices } from "../../lib/api/courses";
import { PriceTag, PromotionNote } from "./PriceTag";
import { useQuotes } from "./useQuotes";

const ROWS = [
    { key: "group", label: "U grupi" },
    { key: "pair", label: "U paru" },
    { key: "individual", label: "Individualno" },
] as const;

export default function CoursePriceList({ courseId, prices }: { courseId: string; prices: CoursePrices }) {
    const quotes = useQuotes(courseId, prices);
    const rows = ROWS.filter((row) => prices[row.key] !== null);

    if (rows.length === 0) return <p className="mb-6 text-lg font-semibold text-zinc-700">Cena uskoro</p>;

    return (
        <div className="mb-6 flex flex-col gap-3">
            <dl className="flex flex-col gap-2">
                {rows.map((row) => (
                    <div key={row.key} className="flex flex-wrap items-baseline justify-between gap-x-3">
                        <dt className="text-zinc-600">{row.label}</dt>
                        <dd className="text-xl font-bold text-zinc-900">
                            <PriceTag amount={prices[row.key] as number} quote={quotes[row.key]} />
                        </dd>
                    </div>
                ))}
            </dl>
            <PromotionNote quotes={rows.map((row) => quotes[row.key])} />
        </div>
    );
}
