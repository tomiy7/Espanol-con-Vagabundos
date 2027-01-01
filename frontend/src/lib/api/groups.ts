import { apiRequest, hasArrays } from "./http";

export type DayOfWeek =
    | "Monday"
    | "Tuesday"
    | "Wednesday"
    | "Thursday"
    | "Friday"
    | "Saturday"
    | "Sunday";

export type GroupType = "Individual" | "Pair" | "Group";
export type GroupStatus = "Forming" | "Ready" | "Active" | "Completed" | "Dissolved";
export type EnrollmentStatus = "Searching" | "Ready" | "Active" | "Completed" | "Cancelled" | "Frozen";
/** Odjednom ili na rate; bira se pri upisu, menja se dok grupa nije potvrdjena. */
export type PaymentPlan = "Full" | "Installments";

export type Slot = {
    slotIndex: number;
    dayOfWeek: DayOfWeek | null;
    /** "HH:mm:ss" */
    time: string | null;
    professorId: string | null;
};

export type GroupSummary = {
    id: string;
    courseId: string;
    type: GroupType;
    status: GroupStatus;
    memberCount: number;
    minSize: number;
    maxSize: number;
    formationWindowEndsAt: string | null;
    slots: Slot[];
    /** Profesor kog je ucenik izabrao za individualne casove. */
    requestedProfessorId?: string | null;
};

export type GroupMember = {
    enrollmentId: string;
    userId: string;
    fullName: string | null;
    status: EnrollmentStatus;
    /** null kad Auth nije dostupan. */
    email: string | null;
    phone: string | null;
};

export type GroupDetail = Omit<GroupSummary, "memberCount"> & {
    startedAt: string | null;
    /** Planirani datum prvog casa (postavlja profesor/admin pre starta). */
    plannedStartAt: string | null;
    /** Grupa je potvrdjena (dovoljno clanova + datum): izdaju se uplatnice. */
    confirmedAt: string | null;
    members: GroupMember[];
};

export type GroupFilters = {
    courseId?: string;
    status?: GroupStatus;
    type?: GroupType;
    professorId?: string;
};

export type CreateGroupRequest = {
    courseId: string;
    /** Tacno 3 termina, svaki sa razlicitim danom i vremenom. */
    slots: { dayOfWeek: DayOfWeek; time: string; professorId: string }[];
    formationWindowDays?: number;
};

/** Admin i profesor. */
export function getGroups(filters: GroupFilters = {}) {
    const params = new URLSearchParams(
        Object.entries(filters).filter((entry): entry is [string, string] => Boolean(entry[1]))
    );
    const query = params.toString() ? `?${params}` : "";

    return apiRequest<GroupSummary[]>("groups", `/groups${query}`, { auth: true, isValid: Array.isArray });
}

/** Admin i profesor. */
export function getGroup(groupId: string) {
    return apiRequest<GroupDetail>("groups", `/groups/${groupId}`, {
        auth: true,
        isValid: (data) => hasArrays(data, "members", "slots"),
    });
}

export function createGroup(request: CreateGroupRequest) {
    return apiRequest<{ groupId: string }>("groups", "/groups", {
        method: "POST",
        body: request,
        auth: true,
    });
}

export function addGroupMember(groupId: string, userId: string, paymentPlan: PaymentPlan = "Full") {
    return apiRequest<{ enrollmentId: string; groupId: string }>("groups", `/groups/${groupId}/members`, {
        method: "POST",
        body: { userId, paymentPlan },
        auth: true,
    });
}

/** force: pokreni i ako grupa nema minimalan broj polaznika. */
export function startGroup(groupId: string, force = false) {
    return apiRequest<null>("groups", `/groups/${groupId}/start`, {
        method: "POST",
        body: { force },
        auth: true,
    });
}

/** Osoblje, pre pocetka: isti upis i uplate prelaze u drugu otvorenu grupu istog kursa. */
export function moveGroupMember(groupId: string, enrollmentId: string, targetGroupId: string) {
    return apiRequest<null>("groups", `/groups/${groupId}/members/${enrollmentId}/move`, {
        method: "POST",
        body: { targetGroupId },
        auth: true,
    });
}

/** Osoblje. time: "HH:mm:ss". */
export function assignSlot(
    groupId: string,
    slot: { slotIndex: number; dayOfWeek: DayOfWeek; time: string; professorId: string }
) {
    return apiRequest<null>("groups", `/groups/${groupId}/assign-professor-slot`, {
        method: "POST",
        body: slot,
        auth: true,
    });
}

export type AuditEntry = {
    id: string;
    actorUserId: string;
    action: string;
    entityType: string;
    entityId: string;
    details: string | null;
    createdAt: string;
};

/** Osoblje: samo prazna grupa koja nije pocela. Oslobadja termine profesora. */
export function dissolveGroup(groupId: string) {
    return apiRequest<null>("groups", `/groups/${groupId}/dissolve`, { method: "POST", auth: true });
}

export type FrozenEnrollment = {
    enrollmentId: string;
    fullName: string | null;
    groupId: string | null;
    frozenAt: string;
    daysFrozen: number;
    /** Proslo je dozvoljeno vreme: odlucuje osoblje. */
    expired: boolean;
};

export function getFrozenEnrollments() {
    return apiRequest<FrozenEnrollment[]>("groups", "/enrollments/frozen", { auth: true, isValid: Array.isArray });
}

/** Osoblje: ko je sta uradio na grupi ili upisu, najnovije prvo. */
export function getAudit(entityId: string) {
    return apiRequest<AuditEntry[]>("groups", `/audit?entityId=${entityId}&take=100`, {
        auth: true,
        isValid: Array.isArray,
    });
}

/** Osoblje. Rucno zatvaranje grupe, tesko se vraca. */
export function completeGroup(groupId: string) {
    return apiRequest<null>("groups", `/groups/${groupId}/complete`, {
        method: "POST",
        auth: true,
    });
}

/** Osoblje. Zamrznut upis nema pristup kursu, a otvaranje lekcija staje. */
export function freezeEnrollment(enrollmentId: string) {
    return apiRequest<null>("groups", `/enrollments/${enrollmentId}/freeze`, {
        method: "POST",
        auth: true,
    });
}

export function unfreezeEnrollment(enrollmentId: string) {
    return apiRequest<null>("groups", `/enrollments/${enrollmentId}/unfreeze`, {
        method: "POST",
        auth: true,
    });
}

/** Ucenik (svoj upis) ili osoblje (bilo ciji). Ne moze da se ponisti. */
export function cancelEnrollment(enrollmentId: string) {
    return apiRequest<null>("groups", `/enrollments/${enrollmentId}/cancel`, {
        method: "POST",
        auth: true,
    });
}

// ---------- Ucenik ----------

export type EnrollmentType = "Individual" | "Pair" | "Group";

export type MyEnrollment = {
    id: string;
    courseId: string;
    /** null kad Courses nije dostupan. */
    courseName: string | null;
    type: EnrollmentType;
    status: EnrollmentStatus;
    paymentPlan: PaymentPlan;
    groupId: string | null;
    createdAt: string;
    activatedAt: string | null;
    cancelledAt: string | null;
    completedAt: string | null;
};

export type CourseAccess = {
    hasAccess: boolean;
    enrollmentId: string | null;
    /** Gornja granica otkljucanih lekcija (po 3 nedeljno od starta grupe). */
    unlockedLessons: number;
    /** Posle zavrsetka kursa: do kada je sadrzaj jos dostupan. */
    accessUntil?: string | null;
    /** Zamrznut (Frozen) vidi vec otvorene lekcije. */
    status?: EnrollmentStatus | null;
};

/** Svi moji upisi, ukljucujuci zavrsene i otkazane. */
export function getMyEnrollments() {
    return apiRequest<MyEnrollment[]>("groups", "/enrollments/mine", { auth: true, isValid: Array.isArray });
}

/** Pristup kursu imaju samo Active upisi; ne izvoditi pristup iz statusa, pitati ovde. */
export function getCourseAccess(courseId: string) {
    return apiRequest<CourseAccess>(
        "groups",
        `/enrollments/access?courseId=${encodeURIComponent(courseId)}`,
        { auth: true, isValid: (data) => typeof (data as CourseAccess | null)?.hasAccess === "boolean" }
    );
}

/** Otvorene grupe (tip Group) za kurs. */
export function getAvailableGroups(courseId: string) {
    return apiRequest<GroupSummary[]>(
        "groups",
        `/groups/available?courseId=${encodeURIComponent(courseId)}`,
        { auth: true, isValid: Array.isArray }
    );
}

/** Ucenik ulazi u otvorenu grupu. 400 ako se grupa u medjuvremenu popunila. */
export function joinGroup(groupId: string, paymentPlan: PaymentPlan = "Full") {
    return apiRequest<{ enrollmentId: string; groupId: string }>("groups", "/enrollments/group", {
        method: "POST",
        body: { groupId, paymentPlan },
        auth: true,
    });
}

/** Individualni casovi sa izabranim profesorom. */
export function enrollIndividual(courseId: string, professorId: string, paymentPlan: PaymentPlan) {
    return apiRequest<{ enrollmentId: string; groupId: string }>("groups", "/enrollments/individual", {
        method: "POST",
        body: { courseId, professorId, paymentPlan },
        auth: true,
    });
}

/** Poziv stize na mejl; partner ne mora da ima nalog. */
export function invitePartner(courseId: string, inviteeEmail: string, paymentPlan: PaymentPlan) {
    return apiRequest<{ enrollmentId: string; invitationId: string }>("groups", "/enrollments/invite-partner", {
        method: "POST",
        body: { courseId, inviteeEmail, paymentPlan },
        auth: true,
    });
}

export type Invitation = {
    id: string;
    status: "Pending" | "Accepted" | "Declined" | "Expired";
    isExpired: boolean;
    courseId: string;
    courseName: string | null;
    inviterName: string | null;
};

export type MyInvitation = {
    token: string;
    courseId: string;
    courseName: string | null;
    inviterName: string | null;
    expiresAt: string;
};

/** Javno: pregled poziva pre prijave. */
export function getInvitation(token: string) {
    return apiRequest<Invitation>("groups", `/invitations/${encodeURIComponent(token)}`, {
        isValid: (data) => typeof (data as Invitation | null)?.status === "string",
    });
}

/** Otvoreni pozivi za mejl prijavljenog korisnika. */
export function getMyInvitations() {
    return apiRequest<MyInvitation[]>("groups", "/invitations/mine", { auth: true, isValid: Array.isArray });
}

/** 404 i kad je poziv stigao na mejl drugog naloga. */
export function acceptInvitation(token: string, paymentPlan: PaymentPlan) {
    return apiRequest<{ enrollmentId: string; groupId: string }>(
        "groups",
        `/invitations/${encodeURIComponent(token)}/accept`,
        { method: "POST", body: { paymentPlan }, auth: true }
    );
}

export function declineInvitation(token: string) {
    return apiRequest<null>("groups", `/invitations/${encodeURIComponent(token)}/decline`, {
        method: "POST",
        auth: true,
    });
}

/** Svoj upis (ili osoblje). 400 CANNOT_CHANGE_PAYMENT_PLAN kad je grupa vec potvrdjena. */
export function changePaymentPlan(enrollmentId: string, paymentPlan: PaymentPlan) {
    return apiRequest<null>("groups", `/enrollments/${enrollmentId}/payment-plan`, {
        method: "PUT",
        body: { paymentPlan },
        auth: true,
    });
}

/** Profesor/admin, samo pre starta grupe; datum mora biti u buducnosti (najvise godinu dana). */
export function schedulePlannedStart(groupId: string, plannedStartAt: string) {
    return apiRequest<null>("groups", `/groups/${groupId}/planned-start`, {
        method: "PUT",
        body: { plannedStartAt },
        auth: true,
    });
}
