using GroupsService.Domain.Entities;
using GroupsService.Domain.Enums;
using GroupsService.Domain.Interfaces;

namespace GroupsService.Application.Interfaces;

public interface IEnrollmentRepository : IAsyncRepository<Enrollment>
{
    Task<List<Enrollment>> GetByUserIdAsync(Guid userId);
    Task<List<Enrollment>> GetByGroupIdAsync(Guid groupId);
    // Upis korisnika na kurs koji nije otkazan (Searching/Ready/Active/Frozen/Completed).
    // Zavrsen kurs se ne pohadja ponovo, pa i Completed blokira novi upis; otkazan ne
    // blokira. Po definiciji ih je najvise jedan.
    Task<Enrollment?> GetNonCancelledAsync(Guid userId, Guid courseId);

    // Profesor kog je ucenik izabrao, po individualnoj grupi (grupa -> profesor).
    Task<Dictionary<Guid, Guid>> GetRequestedProfessorsAsync(
        IReadOnlyCollection<Guid> groupIds, CancellationToken cancellationToken);

    // Svi zamrznuti upisi sa statusom grupe, najduze zamrznuti prvi.
    Task<List<(Enrollment Enrollment, GroupStatus? GroupStatus)>> GetFrozenAsync(CancellationToken cancellationToken);
}