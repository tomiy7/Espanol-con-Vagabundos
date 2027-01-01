using GroupsService.Application.Interfaces;

namespace GroupsService.Integration.Tests.Infrastructure;

// Auth i Courses nisu deo ovih testova - zamenjeni su lazima kojima test zadaje podatke.
public class FakeUserDirectory : IUserDirectory
{
    private readonly Dictionary<Guid, UserContact> _users = new();

    public void Add(Guid userId, string name, string? phone = null) =>
        _users[userId] = new UserContact(userId, $"{name}@test.local", name, phone);

    // Svako je profesor osim korisnika koje test ovde navede (vecini testova rola nije bitna).
    public HashSet<Guid> NotProfessors { get; } = new();
    public volatile bool Unavailable;

    public void Clear()
    {
        _users.Clear();
        NotProfessors.Clear();
        Unavailable = false;
    }

    public Task<bool> IsProfessorAsync(Guid userId, CancellationToken ct) =>
        Unavailable
            ? throw new UserDirectoryUnavailableException("Auth is down (test).")
            : Task.FromResult(!NotProfessors.Contains(userId));

    public Task<UserContact?> GetUserContactAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult(_users.TryGetValue(userId, out var u) ? u : null);
}

public class FakeCourseDirectory : ICourseDirectory
{
    private readonly Dictionary<Guid, string> _courses = new();

    public void Add(Guid courseId, string name) => _courses[courseId] = name;
    public void Clear() => _courses.Clear();

    public Task<string?> GetCourseNameAsync(Guid courseId, CancellationToken ct = default) =>
        Task.FromResult(_courses.TryGetValue(courseId, out var n) ? n : null);
}
