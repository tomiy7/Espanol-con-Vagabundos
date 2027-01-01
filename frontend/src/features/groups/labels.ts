import type { DayOfWeek, EnrollmentStatus, GroupStatus, GroupType, PaymentPlan } from "../../lib/api/groups";
import { errorText } from "../../components/PanelState";

// Groups jos nije konacan: nepoznat status/tip prikazujemo kao "Nepoznato", ne pucamo.
const UNKNOWN = "Nepoznato";

export const DAYS: { value: DayOfWeek; label: string }[] = [
    { value: "Monday", label: "Ponedeljak" },
    { value: "Tuesday", label: "Utorak" },
    { value: "Wednesday", label: "Sreda" },
    { value: "Thursday", label: "Četvrtak" },
    { value: "Friday", label: "Petak" },
    { value: "Saturday", label: "Subota" },
    { value: "Sunday", label: "Nedelja" },
];

export function dayLabel(day: DayOfWeek | null) {
    return DAYS.find((d) => d.value === day)?.label ?? "—";
}

/** "18:00:00" -> "18:00" */
export function timeLabel(time: string | null) {
    return time ? time.slice(0, 5) : "—";
}

const GROUP_TYPE_LABELS: Record<GroupType, string> = {
    Individual: "Individualno",
    Pair: "U paru",
    Group: "Grupno",
};

const GROUP_STATUS_LABELS: Record<GroupStatus, string> = {
    Forming: "Formira se",
    Ready: "Spremna za početak",
    Active: "U toku",
    Completed: "Završena",
    Dissolved: "Rasformirana",
};

const GROUP_STATUS_STYLES: Record<GroupStatus, string> = {
    Forming: "bg-amber-50 text-amber-800",
    Ready: "bg-purple-50 text-purple-700",
    Active: "bg-emerald-50 text-emerald-700",
    Completed: "bg-zinc-100 text-zinc-600",
    Dissolved: "bg-zinc-100 text-zinc-500",
};

const ENROLLMENT_STATUS_LABELS: Record<EnrollmentStatus, string> = {
    Searching: "Čeka popunu",
    Ready: "Čeka početak",
    Active: "Aktivan",
    Completed: "Završio kurs",
    Cancelled: "Otkazan",
    Frozen: "Zamrznut",
};

export const PAYMENT_PLANS: { value: PaymentPlan; label: string; hint: string }[] = [
    { value: "Full", label: "Odjednom", hint: "Cela suma jednom uplatnicom." },
    { value: "Installments", label: "Na rate", hint: "Dve rate; rokove vidiš u delu „Moje uplate” kad se grupa potvrdi." },
];

export function paymentPlanLabel(plan: string) {
    return PAYMENT_PLANS.find((p) => p.value === plan)?.label ?? UNKNOWN;
}

export function groupTypeLabel(type: string) {
    return GROUP_TYPE_LABELS[type as GroupType] ?? UNKNOWN;
}

export function groupStatusLabel(status: string) {
    return GROUP_STATUS_LABELS[status as GroupStatus] ?? UNKNOWN;
}

export function groupStatusStyle(status: string) {
    return GROUP_STATUS_STYLES[status as GroupStatus] ?? "bg-zinc-100 text-zinc-500";
}

export function enrollmentStatusLabel(status: string) {
    return ENROLLMENT_STATUS_LABELS[status as EnrollmentStatus] ?? UNKNOWN;
}

export function groupsErrorText(error: unknown) {
    return errorText(error, "Servis za grupe");
}

export function formatDate(value: string | null) {
    if (!value) return "—";

    return new Date(value).toLocaleDateString("sr-RS", {
        day: "numeric",
        month: "numeric",
        year: "numeric",
    });
}

export function formatDateTime(value: string) {
    return new Date(value).toLocaleString("sr-RS", {
        day: "numeric",
        month: "numeric",
        year: "numeric",
        hour: "2-digit",
        minute: "2-digit",
    });
}
