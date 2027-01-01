using CoursesService.API.Entities;

namespace CoursesService.API.Repositories;

public interface ICourseRepository
{
    Task<List<Course>> GetPublishedCoursesAsync(CancellationToken cancellationToken);
    // includeUnpublished: pregled iz Directusa (i neobjavljen kurs i lekcije).
    Task<Course?> GetPublishedBySlugWithLessonsAsync(string slug, CancellationToken cancellationToken, bool includeUnpublished = false);
    Task<Course?> GetPublishedByIdWithLessonsAsync(Guid id, CancellationToken cancellationToken, bool includeUnpublished = false);

    // Bez obzira na objavljenost (cene za vec pokrenute grupe).
    Task<Course?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    // Objavljena i vidljiva lekcija, sa sekcijama i zadacima i kursom (includeUnpublished: i neobjavljena, za osoblje).
    Task<Lesson?> GetLessonAsync(Guid id, CancellationToken cancellationToken, bool includeUnpublished = false);

    // Objavljene i vidljive lekcije kursa (id + order), za racunanje pozicije lekcije.
    Task<List<(Guid Id, int Order)>> GetLessonOrderAsync(Guid courseId, CancellationToken cancellationToken);

    // Objavljena lekcija kojoj sekcija pripada, sa kursom.
    Task<Lesson?> GetLessonOfSectionAsync(Guid sectionId, CancellationToken cancellationToken);

    // Objavljene lekcije po redu, svaka sa svojim sekcijama.
    Task<List<(Guid LessonId, List<Guid> SectionIds)>> GetLessonSectionsAsync(Guid courseId, CancellationToken cancellationToken);
}
