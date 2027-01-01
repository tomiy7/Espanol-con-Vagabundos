namespace PaymentsService.Domain.Plans;

// Odjednom ili u ratama (izbor ucenika sa upisa u Groups-u).
public enum PlanKind
{
    Full,
    Installments
}

public enum PlanStatus
{
    // Plan postoji (grupa potvrdjena), ali cena jos nije poznata (nije uneta ili Courses ne odgovara).
    AwaitingPrice,

    // Uplate (jedna ili dve rate) su izdate.
    Issued,

    // Upis otkazan ili grupa rasformirana; neplacene uplate su ponistene.
    Cancelled
}
