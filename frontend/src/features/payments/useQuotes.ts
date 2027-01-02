"use client";

import { useAsync } from "../../hooks/useAsync";
import type { CoursePrices } from "../../lib/api/courses";
import { getQuote, type PriceType, type Quote } from "../../lib/api/promotions";

type PriceKey = keyof CoursePrices;

const TYPES: Record<PriceKey, PriceType> = { group: "Group", pair: "Pair", individual: "Individual", ebook: "Ebook" };

/** Cene sa akcijom. Bez odgovora servisa ostaju redovne cene iz kataloga. */
export function useQuotes(courseId: string, prices: CoursePrices | undefined) {
    const keys = (Object.keys(TYPES) as PriceKey[]).filter((key) => prices?.[key] != null);

    const quotes = useAsync(async () => {
        const results = await Promise.allSettled(keys.map((key) => getQuote(courseId, TYPES[key])));
        const found: Partial<Record<PriceKey, Quote>> = {};

        results.forEach((result, i) => {
            if (result.status === "fulfilled") found[keys[i]] = result.value;
        });

        return { courseId, found };
    }, `${courseId}:${keys.join()}`);

    return quotes.data?.courseId === courseId ? quotes.data.found : {};
}
