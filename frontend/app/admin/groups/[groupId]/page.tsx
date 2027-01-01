"use client";

import { useParams } from "next/navigation";
import StaffGroup from "../../../../src/features/groups/StaffGroup";

export default function AdminGroupPage() {
    const { groupId } = useParams<{ groupId: string }>();

    return <StaffGroup key={groupId} groupId={groupId} backHref="/admin/groups" backLabel="Sve grupe" />;
}
