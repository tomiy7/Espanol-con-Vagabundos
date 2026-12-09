using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PaymentsService.API.Constants;
using PaymentsService.API.DTOs;
using PaymentsService.API.Errors;
using PaymentsService.Application.Commands;
using PaymentsService.Application.Interfaces;
using PaymentsService.Application.Plans;
using PaymentsService.Application.Queries.GetPaymentsByCourse;
using PaymentsService.Application.Queries.GetPendingPayments;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Domain.ValueObjects;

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
    private readonly IQrCodeGenerator _qr;
    private readonly IPaymentSlipGenerator _slips;
    private readonly PaymentReceiverOptions _receiver;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(
        PaymentCommands commands,
        PlanCommands planCommands,
        PlanQueries queries,
        GetPendingPaymentsHandler getPending,
        GetPaymentsByCourseHandler getByCourse,
        IQrCodeGenerator qr,
        IPaymentSlipGenerator slips,
        IOptions<PaymentReceiverOptions> receiver,
        ILogger<PaymentsController> logger)
    {
        _commands = commands;
        _planCommands = planCommands;
        _queries = queries;
        _getPending = getPending;
        _getByCourse = getByCourse;
        _qr = qr;
        _slips = slips;
        _receiver = receiver.Value;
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
        var (qr, pdf) = Slip(payment, result.Purpose, PayerName(request.PayerName));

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
        var (_, pdf) = Slip(slip.Payment, slip.Purpose, payerName);
        return File(pdf, "application/pdf", $"uplatnica-{slip.Payment.ReferenceNumber}.pdf");
    }

    private (byte[] Qr, byte[] Pdf) Slip(Domain.Entities.Payment payment, string purpose, string payerName)
    {
        var data = new PaymentSlipData(
            Mod97.NormalizeAccount(_receiver.Account)!, _receiver.Name, _receiver.Address, payerName,
            payment.Amount.Amount, payment.Amount.Currency, PaymentReceiverOptions.PaymentCode,
            Domain.Entities.Payment.ReferenceModel, payment.ReferenceNumber, purpose, payment.DueAt,
            _receiver.Pib, _receiver.RegistrationNumber);
        var qr = _qr.GenerateIpsQrCode(data);
        return (qr, _slips.GeneratePaymentSlipPdf(data, qr));
    }

    // Bez racuna primaoca uplatnica nema smisla (QR ne bi radio).
    private ObjectResult? ReceiverNotConfigured() =>
        Mod97.NormalizeAccount(_receiver.Account) is null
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
        Ok(await _queries.Search(new PlanFilter(status, courseId, groupId, needsReview), overdue, cancellationToken));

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

// Racun, naziv i adresa primaoca uplate (podesavanja, ne kod). Racun: 18 cifara ili
// "160-0000000012345-67"; prazan = uplatnice nisu dostupne (503), neispravan = servis ne startuje.
public sealed class PaymentReceiverOptions
{
    public const string SectionName = "Payments:Receiver";

    // Sifra placanja 289: transakcije po nalogu gradjana (bezgotovinski, kao u m-bankingu).
    public const string PaymentCode = "289";

    public string Account { get; set; } = string.Empty;
    public string Name { get; set; } = "Español con Vagabundos";
    public string Address { get; set; } = string.Empty;

    // Za info traku na vrhu uplatnice (opciono).
    public string Pib { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;

    public bool IsValid() => string.IsNullOrWhiteSpace(Account) || Mod97.NormalizeAccount(Account) is not null;
}
