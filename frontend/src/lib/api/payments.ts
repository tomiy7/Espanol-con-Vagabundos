import { apiRequest } from "./http";
import type { AuditEntry, PaymentPlan as PlanKind } from "./groups";

// Kurs se ne kupuje dugmetom: kad je grupa potvrdjena, servis sam pravi plan i uplatnice.
// Odavde se kupuje samo e-knjiga; cenu uvek odredjuje server.

export type ProductType = "Course" | "Ebook";
export type PaymentStatus = "Pending" | "Completed" | "Cancelled";

export type Payment = {
    id: string;
    userId: string;
    courseId: string | null;
    productType: ProductType;
    amount: number;
    currency: string;
    /** Poziv na broj. */
    referenceNumber: string;
    status: PaymentStatus;
    planId: string | null;
    enrollmentId: string | null;
    installmentNumber: number | null;
    dueAt: string | null;
    isOverdue: boolean;
    createdAt: string;
    confirmedAt: string | null;
};

export type Plan = {
    id: string;
    enrollmentId: string;
    groupId: string;
    userId: string;
    courseId: string;
    enrollmentType: string;
    kind: PlanKind;
    /** AwaitingPrice: cena kursa jos nije uneta, pa uplatnica nije napravljena. */
    status: "AwaitingPrice" | "Issued" | "Cancelled";
    currency: string | null;
    listPrice: number | null;
    discount: number;
    total: number | null;
    paid: number;
    hasOverdue: boolean;
    /** Nesto je placeno, a upis je otkazan ili je grupa rasformirana: osoblje odlucuje. */
    needsReview: boolean;
    reviewReason: string | null;
    reviewResolution: string | null;
    createdAt: string;
    payments: Payment[];
};

export type PendingPayment = Pick<
    Payment,
    "id" | "userId" | "courseId" | "productType" | "amount" | "currency" | "referenceNumber" | "createdAt"
>;

export type EbookPayment = {
    paymentId: string;
    referenceNumber: string;
    amount: number;
    currency: string;
    qrCodeImageBase64: string;
    uplatnicaPdfBase64: string;
};

export type PlanFilters = {
    status?: Plan["status"];
    needsReview?: boolean;
    overdue?: boolean;
};

// ---------- Ucenik ----------

export function getMyPayments() {
    return apiRequest<Payment[]>("payments", "/payments/my", { auth: true, isValid: Array.isArray });
}

export function getMyPlans() {
    return apiRequest<Plan[]>("payments", "/payments/plans/mine", { auth: true, isValid: Array.isArray });
}

/** PDF uplatnice (vlasnik ili osoblje), samo za neplacenu uplatu. */
export function getPaymentSlip(paymentId: string) {
    return apiRequest<Blob>("payments", `/payments/${paymentId}/slip`, { auth: true, blob: true });
}

/** Posle potvrde grupe, dok nista nije placeno. */
export function changePlanKind(planId: string, kind: PlanKind) {
    return apiRequest<null>("payments", `/payments/plans/${planId}/kind`, {
        method: "PUT",
        body: { kind },
        auth: true,
    });
}

/** Ponovljen zahtev vraca istu neplacenu uplatu. payerName: najvise 70 znakova. */
export function buyEbook(courseId: string, payerName: string) {
    return apiRequest<EbookPayment>("payments", "/payments", {
        method: "POST",
        body: { courseId, productType: "Ebook", payerName: payerName.slice(0, 70) },
        auth: true,
        isValid: (data) => typeof (data as EbookPayment | null)?.referenceNumber === "string",
    });
}

/** Za ucenika; osoblje preuzima uvek. */
export function getEbookAccess(courseId: string) {
    return apiRequest<{ hasAccess: boolean }>("payments", `/payments/ebook-access?courseId=${encodeURIComponent(courseId)}`, {
        auth: true,
    });
}

/** Osoblje bilo koju neplacenu; ucenik samo svoju e-knjigu. */
export function cancelPayment(paymentId: string) {
    return apiRequest<null>("payments", `/payments/${paymentId}/cancel`, { method: "POST", auth: true });
}

// ---------- Osoblje (profesor i admin) ----------

export function getPendingPayments() {
    return apiRequest<PendingPayment[]>("payments", "/payments/pending", { auth: true, isValid: Array.isArray });
}

export function confirmPayment(paymentId: string) {
    return apiRequest<null>("payments", `/payments/${paymentId}/confirm`, { method: "POST", auth: true });
}

export function getPlans(filters: PlanFilters = {}) {
    const params = new URLSearchParams();

    for (const [key, value] of Object.entries(filters)) {
        if (value !== undefined) params.set(key, String(value));
    }

    const query = params.toString();
    return apiRequest<Plan[]>("payments", `/payments/plans${query ? `?${query}` : ""}`, {
        auth: true,
        isValid: Array.isArray,
    });
}

export type OverduePayment = {
    paymentId: string;
    planId: string;
    userId: string;
    courseId: string;
    groupId: string;
    /** Ime i kontakt su null kad Auth nije dostupan. */
    fullName: string | null;
    email: string | null;
    phone: string | null;
    installmentNumber: number | null;
    amount: number;
    currency: string;
    referenceNumber: string;
    dueAt: string;
    daysOverdue: number;
    reminderSentAt: string | null;
};

/** Ko kasni, najduze kasnjenje prvo. */
export function getOverduePayments() {
    return apiRequest<OverduePayment[]>("payments", "/payments/overdue", { auth: true, isValid: Array.isArray });
}

/** Ista rata i iznos, nov poziv na broj; stara uplatnica vise ne vazi. Rok: najmanje 3 dana od danas. */
export function reissuePayment(paymentId: string) {
    return apiRequest<Payment>("payments", `/payments/${paymentId}/reissue`, { method: "POST", body: {}, auth: true });
}

/** Ko je sta uradio na planu. */
export function getPaymentsAudit(entityId: string) {
    return apiRequest<AuditEntry[]>("payments", `/payments/audit?entityId=${entityId}&take=100`, {
        auth: true,
        isValid: Array.isArray,
    });
}

/** Belezi odluku (povracaj ili prenos) za placen, a otkazan upis. */
export function resolvePlanReview(planId: string, resolution: string) {
    return apiRequest<null>("payments", `/payments/plans/${planId}/resolve-review`, {
        method: "POST",
        body: { resolution },
        auth: true,
    });
}
