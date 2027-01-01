namespace Messaging.Contracts;

// Objavljuje Payments. Podaci za uplatnicu (iznos, poziv na broj, PDF) nisu u poruci:
// Notifications ih trazi od Payments-a tek pri slanju, da ne ode zastarela uplatnica.

// Uplatnica je spremna za mejl. Replaces = zamenjuje ranije poslatu, koja vise ne vazi.
public sealed record PaymentSlipReady(Guid PaymentId, Guid PlanId, Guid UserId, Guid CourseId, bool Replaces) : IntegrationEvent;

// Rok je prosao, a uplata nije potvrdjena. Salje se najvise jednom po uplati.
public sealed record PaymentOverdue(Guid PaymentId, Guid PlanId, Guid UserId, Guid CourseId) : IntegrationEvent;
