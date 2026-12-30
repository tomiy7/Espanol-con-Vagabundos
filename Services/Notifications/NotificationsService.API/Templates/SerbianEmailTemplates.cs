using NotificationsService.API.Options;

namespace NotificationsService.API.Templates;

// Mejlovi na srpskom (latinica). Glagoli su u obliku koji ne zavisi od roda primaoca.
public sealed class SerbianEmailTemplates : IEmailTemplates
{
    private static readonly string[] Days =
        ["nedelja", "ponedeljak", "utorak", "sreda", "četvrtak", "petak", "subota"];

    private readonly NotificationsOptions _options;
    private readonly TimeZoneInfo _timeZone;

    public SerbianEmailTemplates(NotificationsOptions options)
    {
        _options = options;
        _timeZone = TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out var zone) ? zone : TimeZoneInfo.Utc;
    }

    private EmailBuilder Mail(string? name) =>
        new EmailBuilder(_options.SchoolName).Paragraph(string.IsNullOrWhiteSpace(name) ? "Zdravo," : $"Zdravo {name},");

    private static string Course(string? course) => string.IsNullOrWhiteSpace(course) ? "izabrani kurs" : $"kurs „{course}“";

    private string Date(DateTime utc)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone);
        return $"{local.Day}. {local.Month}. {local.Year}.";
    }

    private string DateTimeText(DateTime utc)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone);
        return $"{Date(utc)} u {local:HH\\:mm}";
    }

    public EmailMessage PartnerInvited(string? inviterName, string? course, string link, DateTime expiresAtUtc)
    {
        var who = string.IsNullOrWhiteSpace(inviterName) ? "Jedan polaznik" : inviterName;
        return Mail(null)
            .Paragraph($"{who} te poziva da zajedno pohađate {Course(course)} u paru.")
            .Paragraph($"Poziv važi do {DateTimeText(expiresAtUtc)}. Ako ne želiš da se upišeš, poziv možeš da odbiješ na istoj stranici.")
            .Paragraph("Ako nemaš nalog, registruj se ovim mejlom.")
            .Button("Pogledaj poziv", link)
            .Build("Poziv za učenje u paru");
    }

    public EmailMessage InvitationAccepted(string? name, string? partnerName, string? course)
    {
        var partner = string.IsNullOrWhiteSpace(partnerName) ? "Tvoj partner" : partnerName;
        return Mail(name)
            .Paragraph($"{partner} je prihvatio/la tvoj poziv. Vaš par za {Course(course)} je formiran.")
            .Paragraph("Profesor će uskoro odrediti termine časova, a mi ćemo ti javiti kada počinjete.")
            .Build("Poziv je prihvaćen");
    }

    public EmailMessage InvitationDeclined(string? name, string? partnerName, string? course)
    {
        var partner = string.IsNullOrWhiteSpace(partnerName) ? "Osoba koju si pozvao/la" : partnerName;
        return Mail(name)
            .Paragraph($"{partner} nije prihvatio/la poziv za {Course(course)}.")
            .Paragraph("Možeš da pozoveš nekog drugog ili da se upišeš u grupu ili na individualne časove.")
            .Build("Poziv nije prihvaćen");
    }

    public EmailMessage EnrollmentCreated(string? name, string? course, string enrollmentType, bool alreadyInGroup)
    {
        var text = enrollmentType switch
        {
            "Individual" => $"Primili smo tvoju prijavu za individualne časove — {Course(course)}. Profesor će potvrditi termine, pa ti javljamo kada počinješ.",
            "Group" => $"Upisan/a si u grupu za {Course(course)}. Čim se grupa popuni, javićemo ti.",
            "Pair" when alreadyInGroup => $"Prihvaćen je poziv za učenje u paru — {Course(course)}. Profesor će odrediti termine časova.",
            "Pair" => $"Poziv za učenje u paru je poslat — {Course(course)}. Javićemo ti kada partner odgovori.",
            _ => $"Primili smo tvoju prijavu za {Course(course)}."
        };
        return Mail(name).Paragraph(text).Build("Prijava je primljena");
    }

    public EmailMessage GroupReady(string? name, string? course) =>
        Mail(name)
            .Paragraph($"Tvoja grupa za {Course(course)} je popunjena.")
            .Paragraph("Uskoro počinjemo — javićemo ti tačan početak i raspored časova.")
            .Build("Grupa je popunjena");

    public EmailMessage ReturnedToSearching(string? name, string? course) =>
        Mail(name)
            .Paragraph($"Tvoja grupa za {Course(course)} više nije popunjena.")
            .Paragraph("Tvoje mesto je sačuvano. Javićemo ti čim se grupa ponovo popuni.")
            .Build("Grupa čeka novog člana");

    private static string ScheduleText(IReadOnlyList<WeeklySlot> schedule) =>
        string.Join("\n", schedule.Select(s => $"• {Days[(int)s.Day]} u {s.Time:HH\\:mm}"));

    public EmailMessage GroupStarted(string? name, string? course, IReadOnlyList<WeeklySlot> schedule, DateTime unlockStartsAtUtc)
    {
        var mail = Mail(name).Paragraph($"Počinje {Course(course)}!");
        if (schedule.Count > 0)
            mail.Paragraph("Raspored časova:\n" + ScheduleText(schedule));
        return mail
            .Paragraph($"Lekcije se otvaraju od {Date(unlockStartsAtUtc)}, tri nedeljno.")
            .Build("Kurs počinje");
    }

    public EmailMessage GroupDissolved(string? name, string? course, string groupType)
    {
        var mail = Mail(name);
        if (groupType == "Pair")
            mail.Paragraph($"Tvoj partner je odustao, pa par za {Course(course)} više ne postoji.")
                .Paragraph("Tvoja prijava je i dalje aktivna — možeš da pozoveš nekog drugog.");
        else
            mail.Paragraph($"Grupa za {Course(course)} je rasformirana pre početka.")
                .Paragraph("Tvoja prijava je i dalje aktivna — javićemo ti sledeći korak.");
        return mail.Build("Promena u tvojoj prijavi");
    }

    public EmailMessage FirstLessonRescheduled(string? name, string? course, DateTime oldAtUtc, DateTime newAtUtc) =>
        Mail(name)
            .Paragraph($"Prvi čas za {Course(course)} je pomeren.")
            .Paragraph($"Novi termin: {DateTimeText(newAtUtc)} (umesto {DateTimeText(oldAtUtc)}).")
            .Paragraph("Ako novi termin ne odgovara, javi nam se odgovorom na ovaj mejl.")
            .Build("Prvi čas je pomeren");

    public EmailMessage MemberMoved(string? name, string? course, IReadOnlyList<WeeklySlot> schedule, DateTime? firstLessonAtUtc)
    {
        var mail = Mail(name).Paragraph($"Premešten/a si u drugu grupu za {Course(course)}.");
        if (schedule.Count > 0)
            mail.Paragraph("Novi termini časova:\n" + ScheduleText(schedule));
        mail.Paragraph(firstLessonAtUtc is { } at
            ? $"Prvi čas: {DateTimeText(at)}"
            : "Datum prvog časa javljamo čim bude poznat.");
        return mail
            .Paragraph("Ako ti novi termini ne odgovaraju, javi nam se odgovorom na ovaj mejl.")
            .Build("Premešten/a si u drugu grupu");
    }

    public EmailMessage PaymentSlip(string? name, string? course, PaymentSlipInfo slip, bool replaces, string link)
    {
        var mail = Mail(name).Paragraph(replaces
            ? $"U prilogu je nova uplatnica za {Course(course)}. Stara uplatnica više ne važi, pa je ne koristi."
            : $"U prilogu je uplatnica za {Course(course)}.");
        return mail
            .Paragraph(SlipText(slip))
            .Paragraph("Najlakše je da u aplikaciji svoje banke skeniraš QR kod sa uplatnice. Ako podatke unosiš ručno, obavezno upiši poziv na broj.")
            .Button("Otvori sajt", link)
            .Build(replaces ? "Nova uplatnica za kurs" : "Uplatnica za kurs");
    }

    public EmailMessage PaymentReminder(string? name, string? course, PaymentSlipInfo slip, string link) =>
        Mail(name)
            .Paragraph($"Rok za uplatu za {Course(course)} je prošao, a uplata još nije evidentirana.")
            .Paragraph("Ako si već platio/la, zanemari ovaj mejl. Evidentiranje uplate može da potraje par dana.")
            .Paragraph(SlipText(slip))
            .Paragraph("Uplatnica je u prilogu. Ako ti treba dogovor oko roka, javi nam se odgovorom na ovaj mejl.")
            .Button("Otvori sajt", link)
            .Build("Podsetnik za uplatu");

    private string SlipText(PaymentSlipInfo slip)
    {
        var lines = new List<string> { $"Iznos: {slip.Amount.ToString("N0", Serbian)} {slip.Currency}" };
        if (slip.DueAtUtc is { } due)
            lines.Add($"Rok: {Date(due)}");
        lines.Add($"Primalac: {slip.ReceiverName}");
        lines.Add($"Račun: {Account(slip.ReceiverAccount)}");
        lines.Add($"Model i poziv na broj: {slip.Model} {slip.ReferenceNumber}");
        lines.Add($"Svrha: {slip.Purpose}");
        return string.Join("\n", lines);
    }

    // Tacka za hiljade, bez oslanjanja na jezicke podatke sistema (kontejner ih ne mora imati).
    private static readonly System.Globalization.NumberFormatInfo Serbian =
        new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    // 18 cifara -> 260-0056010016113-79, kako se racun pise na uplatnici.
    private static string Account(string account) =>
        account.Length == 18 ? $"{account[..3]}-{account[3..16]}-{account[16..]}" : account;

    public EmailMessage EnrollmentFrozen(string? name, string? course) =>
        Mail(name)
            .Paragraph($"Tvoj upis za {Course(course)} je zamrznut. Mesto ti je sačuvano, a vreme za lekcije stoji dok je upis zamrznut.")
            .Build("Upis je zamrznut");

    public EmailMessage EnrollmentUnfrozen(string? name, string? course) =>
        Mail(name)
            .Paragraph($"Tvoj upis za {Course(course)} je ponovo aktivan. Nastavljamo tamo gde smo stali!")
            .Build("Upis je ponovo aktivan");

    public EmailMessage EnrollmentCancelled(string? name, string? course) =>
        Mail(name)
            .Paragraph($"Tvoj upis za {Course(course)} je otkazan.")
            .Paragraph("Ako je u pitanju greška, javi nam se. Uvek možeš ponovo da se upišeš.")
            .Build("Upis je otkazan");

    public EmailMessage EnrollmentCompleted(string? name, string? course) =>
        Mail(name)
            .Paragraph($"Čestitamo — završen je {Course(course)}! ¡Felicidades!")
            .Paragraph("Hvala što učiš sa nama. Vidimo se na sledećem kursu.")
            .Build("Kurs je završen");

    public EmailMessage EmailConfirmation(string? name, string link, DateTime expiresAtUtc) =>
        Mail(name)
            .Paragraph($"Dobro došao/la u {_options.SchoolName}! Još samo jedan korak: potvrdi svoju mejl adresu klikom na dugme ispod.")
            .Button("Potvrdi mejl adresu", link)
            .Paragraph($"Link važi do {DateTimeText(expiresAtUtc)}. Ako nisi ti napravio/la nalog, slobodno zanemari ovaj mejl.")
            .Build("Potvrdi svoju mejl adresu");

    public EmailMessage PasswordReset(string? name, string link, DateTime expiresAtUtc) =>
        Mail(name)
            .Paragraph("Stigao nam je zahtev za novu lozinku za tvoj nalog. Klikni na dugme ispod i izaberi novu lozinku.")
            .Button("Postavi novu lozinku", link)
            .Paragraph($"Link važi do {DateTimeText(expiresAtUtc)} i može da se iskoristi samo jednom. Ako nisi ti tražio/la novu lozinku, zanemari ovaj mejl — stara lozinka i dalje važi.")
            .Build("Nova lozinka");
}
