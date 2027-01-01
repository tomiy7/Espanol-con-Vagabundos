using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentsService.API.Constants;
using PaymentsService.API.Documents;
using PaymentsService.API.DTOs;
using PaymentsService.API.Errors;
using PaymentsService.Application.Commands;
using PaymentsService.Application.Interfaces;
using PaymentsService.Application.Plans;
using PaymentsService.Application.Queries.GetOverduePayments;
using PaymentsService.Application.Queries.GetPaymentsByCourse;
using PaymentsService.Application.Queries.GetPendingPayments;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;

namespace PaymentsService.API.Controllers;

// Uplate. Ucenik vidi i menja samo svoje; osoblje (profesor ili admin) potvrdjuje uplate,
// vidi sve planove i zatvara preglede (povracaj/prenos odlucuju profesori).
[ApiController]
[Authorize]
[Route("payments")]
public class PaymentsController : ControllerBase
{
    private readonly PaymentCommands _commands;
    private readonly PlanCommands _planCommands;
    private readonly PlanQueries _queries;
    private readonly GetPendingPaymentsHandler _getPending;
    private readonly GetPaymentsByCourseHandler _getByCourse;
    private readonly GetOverduePaymentsHandler _getOverdue;
    private readonly ReissuePaymentHandler _reissue;
    private readonly IAuditTrail _audit;
    private readonly PaymentSlips _slips;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(
        PaymentCommands commands,
        PlanCommands planCommands,
        PlanQueries queries,
        GetPendingPaymentsHandler getPending,
        GetPaymentsByCourseHandler getByCourse,
        GetOverduePaymentsHandler getOverdue,
        ReissuePaymentHandler reissue,
        IAuditTrail audit,
        PaymentSlips slips,
        ILogger<PaymentsController> logger)
    {
        _commands = commands;
        _planCommands = planCommands;
        _queries = queries;
        _getPending = getPending;
        _getByCourse = getByCourse;
        _getOverdue = getOverdue;
        _reissue = reissue;
        _audit = audit;
        _slips = slips;
        _logger = logger;
    }

    // Id korisnika se uvek cita iz validiranog JWT-a, nikad iz tela zahteva.
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty
            ? id
            : throw new UnauthorizedAccessException("The token does not contain a valid user id.");

    private bool IsStaff => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Professor);

    // Samo e-knjiga. Ako vec postoji neplacena uplata za istu e-knjigu, vraca se ona (200).
    [HttpPost]
    [ErrorCode(ErrorCodes.InvalidPayment)]
    [ProducesResponseType<EbookPaymentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<EbookPaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        if (request.ProductType == ProductType.Course)
            return Problem(StatusCodes.Status400BadRequest, ErrorCodes.CoursePaymentIsAutomatic,
                "Course payment slips are issued automatically when the group is confirmed.");

        if (request.CourseId is not { } courseId || courseId == Guid.Empty)
            return Problem(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "courseId is required.");

        if (ReceiverNotConfigured() is { } notConfigured)
            return notConfigured;

        var userId = CurrentUserId;
        var result = await _commands.Handle(new CreateEbookPaymentCommand(userId, courseId, request.PayerName), cancellationToken);
        var payment = result.Payment;
        var (_, qr, pdf) = _slips.Create(payment, result.Purpose, PayerName(request.PayerName));

        _logger.LogInformation("Ebook payment {PaymentId} for user {UserId} (existing: {Existing})",
            payment.Id, userId, result.AlreadyExisted);

        var body = new EbookPaymentResponse(payment.Id, payment.ReferenceNumber, payment.Amount.Amount,
            payment.Amount.Currency, Convert.ToBase64String(qr), Convert.ToBase64String(pdf));
        return result.AlreadyExisted ? Ok(body) : StatusCode(StatusCodes.Status201Created, body);
    }

    // Uplatnica (PDF, Nalog za uplatu + IPS QR) za neplacenu uplatu - kurs ili e-knjiga.
    [HttpGet("{paymentId:guid}/slip")]
    [ErrorCode(ErrorCodes.NoSlip)]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetSlip(Guid paymentId, CancellationToken cancellationToken)
    {
        if (ReceiverNotConfigured() is { } notConfigured)
            return notConfigured;

        var userId = CurrentUserId;
        var found = await _queries.ForSlip(new GetPaymentByIdQuery(paymentId, userId, IsStaff), cancellationToken);
        if (found is not { } slip)
            return Problem(StatusCodes.Status404NotFound, "PAYMENT_NOT_FOUND", "Payment does not exist.");

        // Ime uplatioca iz tokena vlasnika; osoblje dobija prazno polje (popunjava se rukom).
        var payerName = slip.Payment.UserId == userId ? PayerName(null) : string.Empty;
        var (_, _, pdf) = _slips.Create(slip.Payment, slip.Purpose, payerName);
        return File(pdf, "application/pdf", $"uplatnica-{slip.Payment.ReferenceNumber}.pdf");
    }

    // Bez racuna primaoca uplatnica nema smisla (QR ne bi radio).
    private ObjectResult? ReceiverNotConfigured() =>
        !_slips.ReceiverConfigured
            ? Problem(StatusCodes.Status503ServiceUnavailable, ErrorCodes.ReceiverNotConfigured,
                "Payment slips are not available right now.")
            : null;

    // Uneto ime ili ime i prezime iz tokena (Auth ih upisuje kao "firstName" i "lastName").
    private string PayerName(string? entered) =>
        !string.IsNullOrWhiteSpace(entered)
            ? entered.Trim()
            : $"{User.FindFirstValue("firstName")} {User.FindFirstValue("lastName")}".Trim();

    [HttpGet("my")]
    [ProducesResponseType<List<PaymentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyPayments(CancellationToken cancellationToken) =>
        Ok(await _queries.MyPayments(CurrentUserId, cancellationToken));

    // Da li korisnik sme da preuzme e-knjigu kursa. Pita Courses, sa korisnikovim tokenom.
    [HttpGet("ebook-access")]
    [ProducesResponseType<EbookAccessResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEbookAccess([FromQuery] Guid courseId, CancellationToken cancellationToken) =>
        Ok(new EbookAccessResponse(await _queries.HasEbookAccess(CurrentUserId, courseId, cancellationToken)));

    // Planovi placanja kursa (i oni koji jos cekaju cenu).
    [HttpGet("plans/mine")]
    [ProducesResponseType<List<PlanDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyPlans(CancellationToken cancellationToken) =>
        Ok(await _queries.MyPlans(CurrentUserId, cancellationToken));

    // Admin panel: planovi sa filterima (npr. needsReview=true, overdue=true).
    [HttpGet("plans")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<List<PlanDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlans(
        [FromQuery] PlanStatus? status, [FromQuery] Guid? courseId, [FromQuery] Guid? groupId,
        [FromQuery] bool? needsReview, [FromQuery] bool overdue = false, CancellationToken cancellationToken = default) =>
        Ok(await _queries.Search(new PlanFilter(
            status, courseId, groupId, needsReview, OverdueAt: overdue ? DateTime.UtcNow : null), cancellationToken));

    // Odjednom <-> rate posle potvrde grupe, dok nista nije placeno.
    [HttpPut("plans/{planId:guid}/kind")]
    [ErrorCode(ErrorCodes.CannotChangePlan)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangePlanKind(Guid planId, ChangePlanKindRequest request, CancellationToken cancellationToken)
    {
        await _planCommands.Handle(new ChangePlanKindCommand(planId, CurrentUserId, IsStaff, request.Kind), cancellationToken);
        return NoContent();
    }

    // Profesor belezi odluku za placen otkazan upis / rasformiranu grupu (povracaj ili prenos).
    [HttpPost("plans/{planId:guid}/resolve-review")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotResolveReview)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResolveReview(Guid planId, ResolveReviewRequest request, CancellationToken cancellationToken)
    {
        await _planCommands.Handle(new ResolvePlanReviewCommand(planId, CurrentUserId, request.Resolution), cancellationToken);
        return NoContent();
    }

    [HttpPost("{paymentId:guid}/confirm")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotConfirm)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Confirm(Guid paymentId, CancellationToken cancellationToken)
    {
        var staffId = CurrentUserId;
        await _commands.Handle(new ConfirmPaymentCommand(paymentId, staffId), cancellationToken);
        _logger.LogInformation("Payment {PaymentId} confirmed by {StaffId}", paymentId, staffId);
        return NoContent();
    }

    [HttpPost("{paymentId:guid}/cancel")]
    [ErrorCode(ErrorCodes.CannotCancel)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(Guid paymentId, CancellationToken cancellationToken)
    {
        await _commands.Handle(new CancelPaymentCommand(paymentId, CurrentUserId, IsStaff), cancellationToken);
        return NoContent();
    }

    // Nova uplatnica umesto istekle ili ponistene: isti iznos i rata, nov poziv na broj.
    [HttpPost("{paymentId:guid}/reissue")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotReissue)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reissue(Guid paymentId, ReissuePaymentRequest? request, CancellationToken cancellationToken)
    {
        var payment = await _reissue.Handle(
            new ReissuePaymentCommand(paymentId, CurrentUserId, request?.DueAt), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { paymentId = payment.Id }, payment);
    }

    // Ko kasni sa uplatom, sa kontaktom ucenika.
    [HttpGet("overdue")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<List<OverduePaymentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverdue(
        [FromQuery] Guid? courseId, [FromQuery] Guid? groupId, CancellationToken cancellationToken) =>
        Ok(await _getOverdue.Handle(new GetOverduePaymentsQuery(courseId, groupId), cancellationToken));

    // Ko je sta uradio. entityId = id uplate ili plana; take je ogranicen na 1-200 (najnoviji prvi).
    [HttpGet("audit")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<List<AuditEntryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAudit(
        [FromQuery] Guid? entityId, [FromQuery] Guid? actorUserId, [FromQuery] int take = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await _audit.GetAsync(entityId, actorUserId, take, cancellationToken));

    [HttpGet("pending")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPending(CancellationToken cancellationToken) =>
        Ok(await _getPending.Handle(new GetPendingPaymentsQuery(), cancellationToken));

    [HttpGet("course/{courseId:guid}")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByCourse(Guid courseId, CancellationToken cancellationToken) =>
        Ok(await _getByCourse.Handle(new GetPaymentsByCourseQuery(courseId), cancellationToken));

    // Vlasnik ili osoblje; tudja uplata = 404 (ne otkriva se da postoji).
    [HttpGet("{paymentId:guid}")]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await _queries.PaymentById(new GetPaymentByIdQuery(paymentId, CurrentUserId, IsStaff), cancellationToken);
        return payment is null
            ? Problem(StatusCodes.Status404NotFound, "PAYMENT_NOT_FOUND", "Payment does not exist.")
            : Ok(payment);
    }

    private ObjectResult Problem(int status, string code, string detail)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, detail: detail);
        problem.Extensions["code"] = code;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}

