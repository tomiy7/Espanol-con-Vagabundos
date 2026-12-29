using GroupsService.Application.Interfaces;
using GroupsService.Application.Options;
using GroupsService.Domain.Entities;
using GroupsService.Domain.Enums;
using GroupsService.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace GroupsService.Application.Commands.InvitePartner;

public class InvitePartnerHandler
{
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly IPartnerInvitationRepository _invitationRepository;
    private readonly EnrollmentOptions _options;
    
    public InvitePartnerHandler(
        IEnrollmentRepository enrollmentRepository,
        IPartnerInvitationRepository invitationRepository,
        IOptions<EnrollmentOptions> options)
    {
        _enrollmentRepository = enrollmentRepository;
        _invitationRepository = invitationRepository;
        _options = options.Value;
    }

    public async Task<InvitePartnerResult> Handle(InvitePartnerCommand command, CancellationToken cancellationToken)
    {
        // Da li mejl ima nalog ili vec upis na kurs namerno se ne proverava i ne javlja
        // pozivaocu (otkrivalo bi ko je korisnik); upis pozvanog proverava prihvatanje.
        var inviteeEmail = PartnerInvitation.NormalizeEmail(command.InviteeEmail);
        if (inviteeEmail == command.InviterEmail?.Trim().ToLowerInvariant())
            throw new GroupsDomainException("Cannot invite yourself as a partner.");

        await using var inviterLock = await _invitationRepository.LockInviterAsync(command.InviterUserId, cancellationToken);

        var sentToday = await _invitationRepository.CountByInviterSinceAsync(
            command.InviterUserId, DateTime.UtcNow.AddHours(-24), cancellationToken);
        if (sentToday >= _options.PartnerInvitationMaxPerDay)
            throw new GroupsDomainException(
                $"You can send at most {_options.PartnerInvitationMaxPerDay} partner invitations in 24 hours.");

        // Inicijatorov Enrollment: ako vec postoji Searching Pair enrollment za ovaj
        // kurs (ovo je retry nakon odbijenog/isteklog poziva), ponovo ga koristimo -
        // ne pravimo novi red svaki put kad neko pokusa ponovo.
        var existing = await _enrollmentRepository.GetNonCancelledAsync(command.InviterUserId, command.CourseId);

        Enrollment inviterEnrollment;
        if (existing is { Type: EnrollmentType.Pair, GroupId: null })
        {
            inviterEnrollment = existing;
            if (command.PaymentPlan is { } plan)
                inviterEnrollment.ChangePaymentPlan(plan);
        }
        else if (existing is not null)
        {
            throw EnrollmentGuard.Blocked(existing);
        }
        else
        {
            inviterEnrollment = Enrollment.CreateSearching(
                command.InviterUserId, command.CourseId, EnrollmentType.Pair, command.PaymentPlan ?? PaymentPlan.Full);
            await _enrollmentRepository.AddAsync(inviterEnrollment);
        }

        var previousAttempts = await _invitationRepository.GetByInviterAndInviteeAsync(
            inviterEnrollment.Id, inviteeEmail, cancellationToken);

        // Prihvacen poziv se ne racuna: ako je grupa kasnije rasformirana (partner je
        // otkazao), brojac pokusaja krece ispocetka. Odbijeni, istekli i cekajuci se racunaju.
        var attemptNumber = previousAttempts.Count(i => i.Status != InvitationStatus.Accepted) + 1;
        if (attemptNumber > _options.PartnerInvitationMaxAttempts)
            throw new GroupsDomainException(
                $"Maximum number of invitation attempts ({_options.PartnerInvitationMaxAttempts}) reached for this partner.");

        var invitation = PartnerInvitation.Create(
            inviterEnrollment.Id, command.InviterUserId, command.CourseId, inviteeEmail,
            attemptNumber, _options.PairInvitationExpiryDays);

        cancellationToken.ThrowIfCancellationRequested();
        await _invitationRepository.AddAsync(invitation);
        await _enrollmentRepository.SaveChangesAsync();
        await _invitationRepository.SaveChangesAsync();
        await inviterLock.CommitAsync(cancellationToken);

        return new InvitePartnerResult(inviterEnrollment.Id, invitation.Id);
    }
}