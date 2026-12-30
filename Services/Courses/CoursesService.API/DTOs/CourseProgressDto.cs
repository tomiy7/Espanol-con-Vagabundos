namespace CoursesService.API.DTOs;

// Lessons sadrzi sve objavljene lekcije, i one bez zavrsenih sekcija.
public sealed record CourseProgressDto(
    Guid CourseId,
    List<Guid> CompletedSectionIds,
    List<LessonProgressDto> Lessons,
    int TotalSections,
    int CompletedSections,
    int Percentage,
    DateTime? CompletedAt);

public sealed record LessonProgressDto(Guid LessonId, int TotalSections, int CompletedSections);
