namespace AuthService.API.Outbox;

// Dogadjaj koji ceka slanje (isti obrazac kao u Groups). Upisuje se u ISTOJ transakciji
// kao promena korisnika/tokena, pa mejl ne odlazi za nesnimljenu promenu i ne gubi se
// ako RabbitMQ trenutno nije dostupan. Salje ga OutboxDispatcher.
public class OutboxMessage
{
    public Guid Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Payload { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; }
    public DateTime? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
