namespace Messaging.RabbitMq;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    // Iskljuceno: nema konekcije ni potrosaca (npr. integracioni testovi bez RabbitMQ-a).
    // Outbox i dalje upisuje poruke, pa se nista ne gubi - samo se ne salju.
    public bool Enabled { get; set; } = true;

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string VirtualHost { get; set; } = "/";
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = string.Empty;

    // Zajednicki topic exchange za sve servise; routing key = tip dogadjaja.
    public string Exchange { get; set; } = "coursesite.events";

    // Red ovog servisa (npr. "groups"). Neuspele poruke idu u "{QueueName}.dead".
    public string QueueName { get; set; } = string.Empty;

    // Koliko puta se poruka pokusava obraditi (ukupno poziva handler-a) pre dead-letter reda.
    // Pauze izmedju pokusaja su u RetryDelays: sa podrazumevanih 8 pokusaja poruka ceka
    // ukupno ~12,5 min (prezivi restart baze ili kratak pad Auth-a / SMTP-a). Vece od
    // RetryDelays.Length + 1 se svodi na to, da cekanje jedne poruke ostane ispod RabbitMQ
    // consumer_timeout-a (30 min), posle kog broker zatvara kanal. Vidi i PrefetchCount.
    public int MaxDeliveryAttempts { get; set; } = 8;

    // Pauza posle n-tog neuspeha. Prve su kratke (izgubljena trka, ConcurrencyConflict),
    // kasnije duge (nedostupna baza ili drugi servis). Poruka ceka u procesu, pa se red
    // za to vreme ne pomera: redosled dogadjaja ostaje ocuvan (npr. GroupConfirmed pa
    // EnrollmentCancelled), sto handler-i u Payments-u i Groups-u ocekuju.
    public static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromMilliseconds(200),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(10)
    ];

    public int EffectiveMaxDeliveryAttempts => Math.Clamp(MaxDeliveryAttempts, 1, RetryDelays.Length + 1);

    // Jedna po jedna: consumer_timeout tece od isporuke, pa bi i unapred preuzete poruke
    // trosile svojih 30 min dok cekaju iza one koja se ponavlja. Obrada je ionako redna.
    public ushort PrefetchCount { get; set; } = 1;
}
