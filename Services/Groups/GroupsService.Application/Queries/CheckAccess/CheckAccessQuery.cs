using GroupsService.Domain.Enums;

namespace GroupsService.Application.Queries.CheckAccess;

public record CheckAccessQuery(Guid UserId, Guid CourseId);

// EnrollmentId je upis koji daje pristup (null ako pristupa nema). Courses ga uzima
// odavde, vodi napredak po njemu i stavlja ga u CourseCompleted event, pa Groups ne mora da trazi upis po
// (korisnik, kurs). Zavrsen kurs se ne pohadja ponovo, ali posle otkazivanja korisnik
// moze da se upise ponovo - tada je to NOV upis sa napretkom od nule.
// AccessUntil: samo za zavrsen kurs - do kada se jos vidi materijal.
// Status i CourseWeek: Courses po njima odlucuje da li je kurs zavrsen (samo aktivan upis, tek
// kad prodje poslednja nedelja).
public record CheckAccessResult(
    bool HasAccess, Guid? EnrollmentId = null, int UnlockedLessons = 0, DateTime? AccessUntil = null,
    EnrollmentStatus? Status = null, int CourseWeek = 0);