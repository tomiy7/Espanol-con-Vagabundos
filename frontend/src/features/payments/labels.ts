import { errorText } from "../../components/PanelState";
import { ApiError } from "../../lib/api/http";
import { formatDate } from "../groups/labels";
import type { Payment, Plan } from "../../lib/api/payments";

export function paymentsErrorText(error: unknown) {
    return errorText(error, "Servis za plaćanje");
}

/** Kupovina i otkazivanje dele kod CANNOT_CANCEL sa upisima, pa ovde ima svoj tekst. */
export function cancelPaymentErrorText(error: unknown) {
    return error instanceof ApiError && error.code === "CANNOT_CANCEL"
        ? "Ova uplata više ne može da se otkaže."
        : paymentsErrorText(error);
}

export function formatAmount(amount: number, currency: string | null) {
    return `${amount.toLocaleString("sr-RS")} ${currency ?? "RSD"}`;
}

/** endsAt nije ukljucen: poslednji dan akcije je trenutak pre njega. */
export function lastPromotionDay(endsAt: string) {
    return formatDate(new Date(new Date(endsAt).getTime() - 1).toISOString());
}

export function paymentStatus(payment: Payment): { label: string; style: string } {
    if (payment.status === "Completed") return { label: "Plaćeno", style: "bg-emerald-50 text-emerald-700" };
    if (payment.status === "Cancelled") return { label: "Poništeno", style: "bg-zinc-100 text-zinc-500" };
    if (payment.isOverdue) return { label: "Rok je prošao", style: "bg-red-50 text-red-700" };
    return { label: "Čeka uplatu", style: "bg-amber-50 text-amber-800" };
}

export function paymentTitle(payment: Payment, plan?: Plan) {
    if (payment.productType === "Ebook") return "E-knjiga";
    // Posle promene nacina placanja u planu ostaju i ponistene uplatnice starog nacina.
    return !plan || payment.amount === plan.total ? "Cela suma" : `${payment.installmentNumber ?? 1}. rata`;
}
