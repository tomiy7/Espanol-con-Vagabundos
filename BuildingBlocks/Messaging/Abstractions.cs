namespace Messaging;

// Obrada jednog tipa dogadjaja. Implementacija je u Infrastructure sloju servisa i samo
// prevodi dogadjaj u komandu Application sloja. Baceni izuzetak znaci "nije obradjeno":
// poruka se ponavlja, a posle MaxDeliveryAttempts ide u dead-letter red
// (PermanentMessageException: odmah, bez ponavljanja).
public interface IIntegrationEventHandler<in TEvent> where TEvent : IntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}

// Ponavljanje ne pomaze (npr. trajno odbijanje drugog sistema): poruka ide pravo u
// dead-letter red, da ne zadrzava ostale iza sebe.
public class PermanentMessageException(string message, Exception? innerException = null)
    : Exception(message, innerException);

// Slanje vec serijalizovane poruke (koristi ga outbox dispatcher).
public interface IMessagePublisher
{
    Task PublishAsync(EventEnvelope envelope, CancellationToken cancellationToken = default);
}
