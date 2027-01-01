using System.Security.Claims;
using CoursesService.API.Access;
using CoursesService.API.Entities;
using CoursesService.API.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace CoursesService.API.Errors;

// Zajednicko za kontrolere: ProblemDetails sa kodom i podaci iz tokena.
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected bool IsStaff => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Professor);

    protected ObjectResult ProblemWithCode(int status, string code, string detail)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, detail: detail);
        problem.Extensions["code"] = code;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    // Uvek iz tokena, nikad iz zahteva.
    protected Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Upis na kurs po Groups-u: ili pristup, ili gotov odgovor sa greskom.
    protected async Task<(CourseAccess? Access, IActionResult? Denied)> CheckAccess(
        IGroupsAccessClient groups, ILogger logger, Guid courseId, CancellationToken cancellationToken)
    {
        var token = await HttpContext.GetTokenAsync("access_token") ?? string.Empty;
        try
        {
            var access = await groups.CheckAsync(token, courseId, cancellationToken);
            return access is { HasAccess: true, EnrollmentId: not null }
                ? (access, null)
                : (null, ProblemWithCode(StatusCodes.Status403Forbidden, ErrorCodes.NoCourseAccess,
                    "You do not have an active enrollment for this course."));
        }
        catch (GroupsRejectedTokenException)
        {
            return (null, ProblemWithCode(StatusCodes.Status401Unauthorized, ErrorCodes.Unauthorized, "Authentication is required."));
        }
        catch (GroupsUnavailableException e)
        {
            logger.LogWarning(e, "Access check for course {CourseId} failed: Groups is unavailable.", courseId);
            return (null, ProblemWithCode(StatusCodes.Status503ServiceUnavailable, ErrorCodes.AccessCheckUnavailable,
                "Access could not be checked right now. Try again later."));
        }
    }

    // Upis i otkljucana lekcija.
    protected async Task<(CourseAccess? Access, IActionResult? Denied)> CheckLessonAccess(
        ICourseRepository courses, IGroupsAccessClient groups, ILogger logger, Lesson lesson, CancellationToken cancellationToken)
    {
        var (access, denied) = await CheckAccess(groups, logger, lesson.CourseId, cancellationToken);
        if (denied is not null)
            return (null, denied);

        var lessons = await courses.GetLessonOrderAsync(lesson.CourseId, cancellationToken);
        return LessonPosition.Of(lessons, lesson.Id) > access!.UnlockedLessons
            ? (null, ProblemWithCode(StatusCodes.Status403Forbidden, ErrorCodes.LessonLocked, "This lesson is not unlocked yet."))
            : (access, null);
    }
}

// Imena rola moraju da se poklapaju sa onima koje Auth upisuje u JWT (ClaimTypes.Role).
public static class Roles
{
    public const string Student = "student";
    public const string Professor = "professor";
    public const string Admin = "admin";
}
