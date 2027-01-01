using GroupsService.Application.Interfaces;
using GroupsService.Domain.Exceptions;

namespace GroupsService.Application.Commands.DissolveGroup;

// Zatvaranje prazne grupe (pravila su u Group.CloseEmpty).
public class DissolveGroupHandler
{
    private readonly IGroupRepository _groupRepository;

    public DissolveGroupHandler(IGroupRepository groupRepository)
    {
        _groupRepository = groupRepository;
    }

    public async Task Handle(DissolveGroupCommand command, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var group = await _groupRepository.GetByIdAsync(command.GroupId)
            ?? throw EntityNotFoundException.Group(command.GroupId);

        group.CloseEmpty();

        cancellationToken.ThrowIfCancellationRequested();
        await _groupRepository.SaveChangesAsync();
    }
}
