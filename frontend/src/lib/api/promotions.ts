import { apiRequest } from "./http";

// Akcije i cene sa popustom. Popust racuna samo server (Payments).

export type PriceType = "Individual" | "Pair" | "Group" | "Ebook";

export type Quote = {
    type: PriceType;
    currency: string;
    /** null = cena nije uneta. */
    listPrice: number | null;
    discount: number;
    total: number | null;
    /** endsAt nije ukljucen u akciju. */
    promotion: { name: string; percent: number; endsAt: string } | null;
};

export type Promotion = {
    id: string;
    name: string;
    percent: number;
    courseId: string | null;
    type: PriceType | null;
    startsAt: string;
    endsAt: string;
    endedAt: string | null;
    status: "Scheduled" | "Active" | "Ended";
    createdAt: string;
};

/** Javno: cena koju bi uplatnica imala danas. */
export function getQuote(courseId: string, type: PriceType) {
    return apiRequest<Quote>("payments", `/pricing/quote?courseId=${encodeURIComponent(courseId)}&type=${type}`, {
        isValid: (data) => typeof (data as Quote | null)?.discount === "number",
    });
}

// ---------- Osoblje ----------

export function getPromotions() {
    return apiRequest<Promotion[]>("payments", "/payments/promotions", { auth: true, isValid: Array.isArray });
}

export function createPromotion(promotion: {
    name: string;
    percent: number;
    courseId: string | null;
    type: PriceType | null;
    startsAt: string | null;
    endsAt: string;
}) {
    return apiRequest<Promotion>("payments", "/payments/promotions", { method: "POST", body: promotion, auth: true });
}

/** end: ko se vec upisao zadrzava popust. void: popust gubi i ko jos nema uplatnicu. */
export function stopPromotion(id: string, action: "end" | "void") {
    return apiRequest<null>("payments", `/payments/promotions/${id}/${action}`, { method: "POST", auth: true });
}
