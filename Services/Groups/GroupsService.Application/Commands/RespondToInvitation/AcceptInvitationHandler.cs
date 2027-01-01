using GroupsService.Application.Interfaces;
using GroupsService.Domain.Entities;
using GroupsService.Domain.Enums;
using GroupsService.Domain.Exceptions;

namespace GroupsService.Application.Commands.RespondToInvitation;

public class AcceptInvitationHandler
{
    private readonly IPartnerInvitationRepository _invitationRepository;
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly IGroupRepository _groupRepository;
    
    public AcceptInvitationHandler(
        IPartnerInvitationRepository invitationRepository,
        IEnrollmentRepository enrollmentRepository,
        IGroupRepository groupRepository)
    {
        _invitationRepository = invitationRepository;
        _enrollmentRepository = enrollmentRepository;
        _groupRepository = groupRepository;
    }

    public async Task<AcceptInvitationResult> Handle(AcceptInvitationCommand command)
    {
        var invitation = await _invitationRepository.GetByTokenAsync(command.Token)
            ?? throw EntityNotFoundException.Invitation();

        // Na poziv odgovara samo pozvani korisnik. Za bilo koga drugog poziv "ne postoji"
        // (isti odgovor kao za nepostojeci token, da se ne otkriva da je token ispravan).
        if (!invitation.IsFor(command.UserEmail))
            throw EntityNotFoundException.Invitation();

        var inviterEnrollment = await _enrollmentRepository.GetByIdAsync(invitation.InviterEnrollmentId)
            ?? throw new GroupsDomainException("Inviter enrollment no longer exists.");
        
        // Inicijator mora i dalje da trazi partnera: moze imati vise poziva na cekanju
        // (npr. poslao je dvojici), pa je drugi accept zakasnio, ili je inicijator
        // u medjuvremenu otkazao.
        if (inviterEnrollment.Status != EnrollmentStatus.Searching || inviterEnrollment.GroupId.HasValue)
            throw new GroupsDomainException("The person who invited you is no longer looking for a partner.");
        
        // Jedina provera upisa pozvanog: pri slanju poziva se namerno ne radi (vidi InvitePartnerHandler).
        var inviteeExisting = await _enrollmentRepository.GetNonCancelledAsync(
            command.UserId, inviterEnrollment.CourseId);
        if (inviteeExisting is not null)
            throw EnrollmentGuard.Blocked(inviteeExisting);

        var inviteeEnrollment = Enrollment.CreateSearching(
            command.UserId, inviterEnrollment.CourseId, EnrollmentType.Pair,
            command.PaymentPlan ?? PaymentPlan.Full);

        var group = Group.CreatePair(inviterEnrollment.CourseId);

        // Oba partnera dobijaju akciju koja je vazila kad se upisao onaj ko je poslao poziv.
        var enrolledAt = inviterEnrollment.CreatedAt;
        group.AddMember(inviterEnrollment.Id, inviterEnrollment.UserId, inviterEnrollment.PaymentPlan, enrolledAt);
        group.AddMember(inviteeEnrollment.Id, inviteeEnrollment.UserId, inviteeEnrollment.PaymentPlan, enrolledAt);

        inviterEnrollment.AssignToGroup(group.Id);
        inviteeEnrollment.AssignToGroup(group.Id);

        // Pair ima MinSize=MaxSize=2, pa je group.Status vec Ready nakon drugog AddMember.
        inviterEnrollment.MarkReady();
        inviteeEnrollment.MarkReady();

        invitation.Accept(group.Id, command.UserId);
        
        await _enrollmentRepository.AddAsync(inviteeEnrollment);
        await _groupRepository.AddAsync(group);

        await _enrollmentRepository.SaveChangesAsync();
        await _groupRepository.SaveChangesAsync();
        await _invitationRepository.SaveChangesAsync();
        
        
        return new AcceptInvitationResult(group.Id, inviteeEnrollment.Id);
    }
}