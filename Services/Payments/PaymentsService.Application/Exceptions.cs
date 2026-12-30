using PaymentsService.Domain.Exceptions;

namespace PaymentsService.Application;

// Resurs ne postoji ili ga korisnik ne sme videti (tudja uplata se prijavljuje isto kao
// nepostojeca, da se ne otkriva koji Id-jevi postoje). API: 404 sa kodom.
public sealed class NotFoundException(string code, string message) : PaymentsDomainException(message)
{
    public string Code { get; } = code;

    public static NotFoundException Payment() => new("PAYMENT_NOT_FOUND", "Payment does not exist.");
    public static NotFoundException Plan() => new("PLAN_NOT_FOUND", "Payment plan does not exist.");
    public static NotFoundException Course() => new("COURSE_NOT_FOUND", "Course does not exist.");
    public static NotFoundException Promotion() => new("PROMOTION_NOT_FOUND", "Promotion does not exist.");
}

// Korisnik vec ima ono sto pokusava da kupi (npr. e-knjigu uz kurs). API: 409 sa kodom.
public sealed class AlreadyOwnedException(string message) : PaymentsDomainException(message);
