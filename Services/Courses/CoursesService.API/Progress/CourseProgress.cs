using System.Text.Json;
using CoursesService.API.Access;
using CoursesService.API.DTOs;
using CoursesService.API.Entities;
using CoursesService.API.Outbox;
using CoursesService.API.Repositories;
using Messaging;
using Messaging.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CoursesService.API.Progress;

// Napredak jednog upisa i automatski zavrsetak kursa. Prava (upis, otkljucana lekcija) proverava
// kontroler; ovde stize upis koji je potvrdio Groups.
public sealed class CourseProgress(ProgressDbContext db, ICourseRepository courses, ILogger<CourseProgress> logger)
{
    // Upis je null za osoblje: vidi kurs bez napretka.
    public async Task<CourseProgressDto> GetAsync(Course course, Guid? enrollmentId, CancellationToken cancellationToken)
    {
        var lessons = await courses.GetLessonSectionsAsync(course.Id, cancellationToken);
        var shown = lessons.SelectMany(l => l.SectionIds).ToHashSet();
        var done = await db.SectionCompletions.AsNoTracking()
            .Where(c => c.EnrollmentId == enrollmentId)
            .Select(c => c.SectionId)
            .ToListAsync(cancellationToken);
        var completedAt = await db.CourseCompletions.AsNoTracking()
            .Where(c => c.EnrollmentId == enrollmentId)
            .Select(c => (DateTime?)c.CompletedAt)
            .FirstOrDefaultAsync(cancellationToken);

        // Sekcija koja je u medjuvremenu obrisana ili sakrivena se ne racuna.
        var completed = done.Where(shown.Contains).ToHashSet();
        return new CourseProgressDto(
            course.Id,
            completed.ToList(),
            lessons.Select(l => new LessonProgressDto(l.LessonId, l.SectionIds.Count, l.SectionIds.Count(completed.Contains))).ToList(),
            shown.Count,
            completed.Count,
            Percentage(completed.Count, shown.Count),
            completedAt);
    }

    public Task MarkAsync(Guid enrollmentId, Guid userId, Guid courseId, Guid sectionId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return db.Database.ExecuteSqlAsync($"""
            INSERT INTO progress.section_completions (enrollment_id, section_id, user_id, course_id, completed_at)
            VALUES ({enrollmentId}, {sectionId}, {userId}, {courseId}, {now}) ON CONFLICT DO NOTHING
            """, cancellationToken);
    }

    public Task UnmarkAsync(Guid enrollmentId, Guid sectionId, CancellationToken cancellationToken) =>
        db.SectionCompletions
            .Where(c => c.EnrollmentId == enrollmentId && c.SectionId == sectionId)
            .ExecuteDeleteAsync(cancellationToken);

    // Kurs je zavrsen kad je sve oznaceno i kad je poslednja nedelja prosla. Bez drugog uslova bi
    // ucenik "zavrsio" kurs ciji se sadrzaj jos dodaje, a to se ne vraca i pokrece rok za pristup.
    // Kurs bez trajanja zatvara osoblje.
    public static bool IsCourseCompleted(CourseProgressDto progress, CourseAccess access, int? durationWeeks) =>
        access.Status == ActiveStatus
        && durationWeeks > 0 && access.CourseWeek > durationWeeks
        && progress.TotalSections > 0 && progress.CompletedSections == progress.TotalSections;

    // Zove se i pri citanju: ko sve oznaci ranije, zavrsava kad posle poslednje nedelje otvori kurs.
    // Zapis i poruka za Groups se snimaju zajedno, jednom po upisu.
    public async Task<CourseProgressDto> CompleteIfDoneAsync(
        Course course, CourseAccess access, Guid userId, CancellationToken cancellationToken)
    {
        var enrollmentId = access.EnrollmentId!.Value;
        var progress = await GetAsync(course, enrollmentId, cancellationToken);
        if (progress.CompletedAt is not null || !IsCourseCompleted(progress, access, course.DurationWeeks))
            return progress;

        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var inserted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO progress.course_completions (enrollment_id, user_id, course_id, completed_at)
            VALUES ({enrollmentId}, {userId}, {course.Id}, {now}) ON CONFLICT DO NOTHING
            """, cancellationToken);
        if (inserted == 1)
        {
            var e = new CourseCompleted(enrollmentId, userId, course.Id);
            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = e.EventId,
                Type = EventEnvelope.TypeOf(e.GetType()),
                Payload = JsonSerializer.Serialize(e, e.GetType(), EventEnvelope.JsonOptions),
                OccurredAt = e.OccurredAt
            });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Enrollment {EnrollmentId} completed course {CourseId}", enrollmentId, course.Id);
        }

        await transaction.CommitAsync(cancellationToken);
        return progress with { CompletedAt = now };
    }

    private const string ActiveStatus = "Active";

    // 100 samo kad je zaista sve oznaceno.
    private static int Percentage(int completed, int total)
    {
        if (total == 0) return 0;
        var rounded = (int)Math.Round(100.0 * completed / total, MidpointRounding.AwayFromZero);
        return completed < total ? Math.Min(rounded, 99) : 100;
    }
}
