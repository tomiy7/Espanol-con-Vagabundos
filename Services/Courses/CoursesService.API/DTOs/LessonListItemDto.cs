using System;

namespace CoursesService.API.DTOs;

public class LessonListItemDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int Order { get; set; }
    public DateTime? RecordingUrlDate { get; set; }
    // Samo ID-jevi sekcija (bez sadrzaja): front iz njih racuna procenat napretka.
    public List<Guid> SectionIds { get; set; } = new();
}