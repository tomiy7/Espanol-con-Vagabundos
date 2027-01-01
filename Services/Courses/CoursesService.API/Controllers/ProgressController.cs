using CoursesService.API.Access;
using CoursesService.API.DTOs;
using CoursesService.API.Errors;
using CoursesService.API.Progress;
using CoursesService.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoursesService.API.Controllers;

// Napredak ucenika po sekcijama. Upis i otkljucane lekcije uvek potvrdjuje Groups.
[Authorize]
[Route("progress")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
public class ProgressController : ApiControllerBase
{
    private readonly ICourseRepository _courses;
    private readonly IGroupsAccessClient _groups;
    private readonly CourseProgress _progress;
    private readonly ILogger<ProgressController> _logger;

    public ProgressController(
        ICourseRepository courses, IGroupsAccessClient groups, CourseProgress progress, ILogger<ProgressController> logger)
    {
        _courses = courses;
        _groups = groups;
        _progress = progress;
        _logger = logger;
    }

    // Osoblje nema upis: dobija kurs bez napretka, da ista stranica radi i njima.
    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<CourseProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid courseId, CancellationToken cancellationToken)
    {
        var course = await _courses.GetByIdAsync(courseId, cancellationToken);
        if (course is null || (!IsStaff && !course.IsPublished))
            return ProblemWithCode(StatusCodes.Status404NotFound, ErrorCodes.CourseNotFound, "Course does not exist.");

        if (IsStaff)
            return Ok(await _progress.GetAsync(course, null, cancellationToken));

        var (access, denied) = await CheckAccess(_groups, _logger, courseId, cancellationToken);
        return denied ?? Ok(await _progress.CompleteIfDoneAsync(course, access!, CurrentUserId, cancellationToken));
    }

    // Ponovljen poziv nije greska.
    [HttpPost("sections/{sectionId:guid}/complete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Complete(Guid sectionId, CancellationToken cancellationToken) =>
        Change(sectionId, async (lesson, access) =>
        {
            await _progress.MarkAsync(access.EnrollmentId!.Value, CurrentUserId, lesson.CourseId, sectionId, cancellationToken);
            await _progress.CompleteIfDoneAsync(lesson.Course, access, CurrentUserId, cancellationToken);
        }, cancellationToken);

    [HttpDelete("sections/{sectionId:guid}/complete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Uncomplete(Guid sectionId, CancellationToken cancellationToken) =>
        Change(sectionId,
            (_, access) => _progress.UnmarkAsync(access.EnrollmentId!.Value, sectionId, cancellationToken), cancellationToken);

    private async Task<IActionResult> Change(
        Guid sectionId, Func<Entities.Lesson, CourseAccess, Task> change, CancellationToken cancellationToken)
    {
        var lesson = await _courses.GetLessonOfSectionAsync(sectionId, cancellationToken);
        if (lesson is null || !lesson.Course.IsPublished)
            return ProblemWithCode(StatusCodes.Status404NotFound, ErrorCodes.SectionNotFound, "Section does not exist.");

        var (access, denied) = await CheckLessonAccess(_courses, _groups, _logger, lesson, cancellationToken);
        if (denied is not null)
            return denied;

        await change(lesson, access!);
        return NoContent();
    }
}
