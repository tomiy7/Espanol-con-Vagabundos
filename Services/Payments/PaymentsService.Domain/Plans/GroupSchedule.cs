using PaymentsService.Domain.Exceptions;

namespace PaymentsService.Domain.Plans;

// Poslednji poznat datum prvog casa grupe (iz dogadjaja Groups-a). Dogadjaji mogu da stignu
// van redosleda (ponavljanje, kasnjenje), pa se datum menja samo dogadjajem koji je NOVIJI
// od onog koji je poslednji upisan (AsOf = trenutak nastanka dogadjaja u Groups-u).
public class GroupSchedule
{
    public Guid GroupId { get; private set; }
    public Guid CourseId { get; private set; }
    public DateTime FirstLessonAt { get; private set; }
    public DateTime AsOf { get; private set; }

    private GroupSchedule() { }

    public static GroupSchedule Create(Guid groupId, Guid courseId, DateTime firstLessonAt, DateTime asOf)
    {
        if (groupId == Guid.Empty || courseId == Guid.Empty)
            throw new PaymentsDomainException("Group and course are required.");

        return new GroupSchedule { GroupId = groupId, CourseId = courseId, FirstLessonAt = firstLessonAt, AsOf = asOf };
    }

    // Vraca true ako je datum promenjen (tada treba pomeriti rokove neplacenih uplata).
    public bool Apply(DateTime firstLessonAt, DateTime asOf)
    {
        if (asOf <= AsOf)
            return false;

        AsOf = asOf;
        if (FirstLessonAt == firstLessonAt)
            return false;

        FirstLessonAt = firstLessonAt;
        return true;
    }
}
