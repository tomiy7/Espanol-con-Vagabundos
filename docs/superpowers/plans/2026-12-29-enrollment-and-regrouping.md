# Enrollment and Regrouping Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans. Test-first in every task.

**Goal:** Professor choice, partner invitation by email and moving a member between groups, end to end.

**Spec:** `docs/superpowers/specs/2026-12-29-enrollment-and-regrouping-design.md`

**Tech Stack:** .NET 10, EF Core / PostgreSQL 16, RabbitMQ, xUnit.

## Global Constraints

- Plain handlers with `Handle()`; new handlers accept and propagate `CancellationToken`; read-only queries use `AsNoTracking()`.
- New comments in Serbian without diacritics; errors and API messages in English.
- Only approved schema change: `partner_invitations`. Migration is created with `dotnet ef`.
- No commit or push without the user's approval.

## Review Focus

- Parallel invitations from one user must not exceed the limits (2 per email, 10 per 24 h).
- A move racing with "set first lesson date" or "start" must not lose the student's payment slip.
- The same event delivered twice, and `GroupConfirmed` / `MemberMoved` in either order.
- Old `PartnerInvited` messages without an email are skipped, not dead-lettered.
- A JWT without an email claim never matches an invitation.

### Task 1: Auth routes, tests, CI

- Files: `AuthController`, `UserRepository`, `DTOs/UserLookupDtos.cs`; new `Services/Auth/AuthService.Tests`; `.github/workflows/auth.yml`; `CourseSite.sln`.
- Produces: `GET /auth/professors` -> `[{id, fullName}]`; `GET /auth/users/search?q=` -> `[{id, fullName, username, email}]`, max 20; bad `q` -> 400 `INVALID_SEARCH`.
- Tests: rights per role, no email or phone in the professor list, students only, wildcard characters are literal, `q` limits, service key cannot use the new routes; plus refresh rotation and reuse, password reset closes sessions, service key scope.

### Task 2: Partner invitation by email

- Groups: `PartnerInvitation` (`InviteeEmail`, `Accept(groupId, userId)`, `Decline(userId)`), repository, handlers, `GET /invitations/mine`, migration `InvitePartnerByEmail`.
- Contract: `PartnerInvited(InvitationId, InviterUserId, InviteeEmail, CourseId, Token, ExpiresAt)`.
- Notifications: mail goes to the address in the event; deduplication key is the invitation id.
- Limits are checked under a per-inviter database lock.

### Task 3: Individual enrollment

- `IUserDirectory.IsProfessorAsync(userId, ct)` throws `UserDirectoryUnavailableException` when Auth gives no usable answer -> 503 `USER_CHECK_UNAVAILABLE`; not a professor -> 400 `INVALID_ENROLLMENT`.
- `GET /groups?professorId=` includes unassigned individual requests; `requestedProfessorId` in list and detail.

### Task 4: Move a member

- Groups: `Group.MoveMemberTo(target, enrollmentId)`, `MoveMemberHandler`, `POST /groups/{id}/members/{enrollmentId}/move`, 400 `CANNOT_MOVE_MEMBER`, audit `MoveMember`. `SchedulePlannedStart` and `Start` raise `Group.Version`.
- Contract: `MemberMoved(EnrollmentId, UserId, CourseId, FromGroupId, ToGroupId, PaymentPlan, FirstLessonAt?, Slots)`.
- Payments: `MoveMemberCommand`, `PaymentPlan.MoveToGroup`; a first schedule also reschedules plans already in the group.
- Notifications: mail "Premešten/a si u drugu grupu".

### Task 5: Guide, compose run, final review

- `docs/FRONTEND-INTEGRATION.md`; whole flow on an isolated compose project; review by a fresh subagent; fixes test-first.
