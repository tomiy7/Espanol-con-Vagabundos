using CoursesService.API.Data;
using CoursesService.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace CoursesService.API.Repositories;

// Samo citanje (podatke menja osoblje kroz Directus), pa svuda AsNoTracking.
public class CourseRepository : ICourseRepository
{
    private readonly AppDbContext _context;

    public CourseRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Course>> GetPublishedCoursesAsync(CancellationToken cancellationToken) =>
        _context.Courses.AsNoTracking().Where(c => c.IsPublished).ToListAsync(cancellationToken);

    public Task<Course?> GetPublishedBySlugWithLessonsAsync(string slug, CancellationToken cancellationToken, bool includeUnpublished = false) =>
        _context.Courses.AsNoTracking()
            .Include(c => c.Lessons.Where(l => includeUnpublished || (l.IsPublished && l.IsVisible)))
                .ThenInclude(l => l.Sections)
            .FirstOrDefaultAsync(c => c.Slug == slug && (includeUnpublished || c.IsPublished), cancellationToken);

    public Task<Course?> GetPublishedByIdWithLessonsAsync(Guid id, CancellationToken cancellationToken, bool includeUnpublished = false) =>
        _context.Courses.AsNoTracking()
            .Include(c => c.Lessons.Where(l => includeUnpublished || (l.IsPublished && l.IsVisible)))
                .ThenInclude(l => l.Sections)
            .FirstOrDefaultAsync(c => c.Id == id && (includeUnpublished || c.IsPublished), cancellationToken);

    public Task<Course?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Lesson?> GetLessonAsync(Guid id, CancellationToken cancellationToken, bool includeUnpublished = false) =>
        _context.Lessons.AsNoTracking()
            .Include(l => l.Course)
            .Include(l => l.Sections)
            .Include(l => l.Tasks)
            .FirstOrDefaultAsync(l => l.Id == id && (includeUnpublished || (l.IsPublished && l.IsVisible)), cancellationToken);

    public async Task<List<(Guid Id, int Order)>> GetLessonOrderAsync(Guid courseId, CancellationToken cancellationToken)
    {
        var rows = await _context.Lessons.AsNoTracking()
            .Where(l => l.CourseId == courseId && l.IsPublished && l.IsVisible)
            .Select(l => new { l.Id, l.Order })
            .ToListAsync(cancellationToken);
        return rows.Select(r => (r.Id, r.Order)).ToList();
    }

    public Task<Lesson?> GetLessonOfSectionAsync(Guid sectionId, CancellationToken cancellationToken) =>
        _context.Lessons.AsNoTracking()
            .Include(l => l.Course)
            .FirstOrDefaultAsync(l => l.Sections.Any(s => s.Id == sectionId) && l.IsPublished && l.IsVisible, cancellationToken);

    public async Task<List<(Guid LessonId, List<Guid> SectionIds)>> GetLessonSectionsAsync(
        Guid courseId, CancellationToken cancellationToken)
    {
        var rows = await _context.Lessons.AsNoTracking()
            .Where(l => l.CourseId == courseId && l.IsPublished && l.IsVisible)
            .OrderBy(l => l.Order).ThenBy(l => l.Id)
            .Select(l => new { l.Id, Sections = l.Sections.OrderBy(s => s.Order).ThenBy(s => s.Id).Select(s => s.Id).ToList() })
            .ToListAsync(cancellationToken);
        return rows.Select(r => (r.Id, r.Sections)).ToList();
    }
}
