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
};

export type GroupMember = {
    enrollmentId: string;
    userId: string;
    fullName: string | null;
    status: EnrollmentStatus;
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

export function addGroupMember(groupId: string, userId: string) {
    return apiRequest<{ enrollmentId: string; groupId: string }>("groups", `/groups/${groupId}/members`, {
        method: "POST",
        body: { userId },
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

/** Samo admin. Rucno zatvaranje grupe, tesko se vraca. */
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
