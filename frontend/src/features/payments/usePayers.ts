"use client";

// Ko je uplatilac. Admin cita spisak korisnika; profesor nema to pravo, pa imena uzima
// iz grupa na koje se planovi odnose (GET /groups/{id} -> members).

import { useAsync } from "../../hooks/useAsync";
import { useAuth } from "../../hooks/useAuth";
import { getAllUsers, getUserDisplayName } from "../../lib/api/auth";
import { getGroup } from "../../lib/api/groups";

export type Payer = { name: string; email: string | null; phone: string | null };

async function loadPayers(isAdmin: boolean, groupIds: string[]) {
    const payers = new Map<string, Payer>();

    if (isAdmin) {
        for (const user of await getAllUsers()) {
            payers.set(user.id, { name: getUserDisplayName(user), email: user.email, phone: user.phone ?? null });
        }
        return payers;
    }

    const groups = await Promise.allSettled(groupIds.map((id) => getGroup(id)));
    for (const result of groups) {
        if (result.status !== "fulfilled") continue;
        for (const m of result.value.members) {
            if (m.fullName) payers.set(m.userId, { name: m.fullName, email: m.email, phone: m.phone });
        }
    }
    return payers;
}

export function usePayers(groupIds: string[]) {
    const isAdmin = useAuth().user?.role === "admin";
    const ids = [...new Set(groupIds)].sort();

    return useAsync(() => loadPayers(isAdmin, ids), isAdmin ? "admin" : ids.join(","));
}
