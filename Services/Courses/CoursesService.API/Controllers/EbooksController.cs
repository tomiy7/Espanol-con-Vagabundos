using CoursesService.API.Access;
using CoursesService.API.Errors;
using CoursesService.API.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoursesService.API.Controllers;

// Preuzimanje e-knjige: osoblje i ko je platio e-knjigu ili kurs. Radi i za kurs koji vise nije
// u ponudi, jer je vec placen.
[Authorize]
[Route("courses/{courseId:guid}/ebook")]
public class EbooksController(ICourseRepository courses, EbookFiles files, ILogger<EbooksController> logger) : ApiControllerBase
{
    [HttpGet]
    [Produces("application/pdf", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Download(Guid courseId, CancellationToken cancellationToken)
    {
        var course = await courses.GetByIdAsync(courseId, cancellationToken);
        if (course is null)
            return ProblemWithCode(StatusCodes.Status404NotFound, ErrorCodes.CourseNotFound, "Course does not exist.");

        try
        {
            var token = await HttpContext.GetTokenAsync("access_token") ?? string.Empty;
            if (!IsStaff && !await files.IsPaidAsync(token, courseId, cancellationToken))
                return ProblemWithCode(StatusCodes.Status403Forbidden, ErrorCodes.NoEbookAccess, "This e-book is not paid.");

            var pdf = course.EbookId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
            if (pdf is null)
                return ProblemWithCode(StatusCodes.Status404NotFound, ErrorCodes.EbookNotFound, "This course has no e-book file.");

            Response.Headers.CacheControl = "private, no-store";
            return File(pdf, "application/pdf", $"{course.Slug}.pdf");
        }
        catch (PaymentsRejectedTokenException)
        {
            return ProblemWithCode(StatusCodes.Status401Unauthorized, ErrorCodes.Unauthorized, "Authentication is required.");
        }
        catch (PaymentsUnavailableException e)
        {
            logger.LogWarning(e, "E-book access check for course {CourseId} failed: Payments is unavailable.", courseId);
            return ProblemWithCode(StatusCodes.Status503ServiceUnavailable, ErrorCodes.AccessCheckUnavailable,
                "Access could not be checked right now. Try again later.");
        }
        catch (EbookUnavailableException e)
        {
            logger.LogError(e, "E-book of course {CourseId} could not be read.", courseId);
            return ProblemWithCode(StatusCodes.Status503ServiceUnavailable, ErrorCodes.EbookUnavailable,
                "The e-book is not available right now. Try again later.");
        }
    }
}
