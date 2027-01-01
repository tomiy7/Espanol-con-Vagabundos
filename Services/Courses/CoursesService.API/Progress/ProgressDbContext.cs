using CoursesService.API.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoursesService.API.Progress;

// Ucenik je oznacio sekciju kao zavrsenu. Vodi se po upisu: ko otkaze i upise se ponovo, krece
// od nule. SectionId nije strani kljuc, jer sekcije pripadaju Directus-u i mogu da se obrisu.
public sealed class SectionCompletion
{
    public Guid EnrollmentId { get; init; }
    public Guid SectionId { get; init; }
    public Guid UserId { get; init; }
    public Guid CourseId { get; init; }
    public DateTime CompletedAt { get; init; }
}

// Ucenik je zavrsio kurs (poruka CourseCompleted je upisana u istoj transakciji).
public sealed class CourseCompletion
{
    public Guid EnrollmentId { get; init; }
    public Guid UserId { get; init; }
    public Guid CourseId { get; init; }
    public DateTime CompletedAt { get; init; }
}

// Napredak pripada ovom servisu i ima svoje migracije, u posebnoj semi iste baze. Semu "public"
// vodi Directus (AppDbContext je samo cita), pa on ove tabele ne vidi i ne menja.
public sealed class ProgressDbContext(DbContextOptions<ProgressDbContext> options) : DbContext(options)
{
    public const string Schema = "progress";

    public DbSet<SectionCompletion> SectionCompletions => Set<SectionCompletion>();
    public DbSet<CourseCompletion> CourseCompletions => Set<CourseCompletion>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public static void Configure(DbContextOptionsBuilder options, string? connectionString) =>
        options.UseNpgsql(connectionString, o => o.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<SectionCompletion>(e =>
        {
            e.ToTable("section_completions");
            e.HasKey(c => new { c.EnrollmentId, c.SectionId });
            e.Property(c => c.EnrollmentId).HasColumnName("enrollment_id");
            e.Property(c => c.SectionId).HasColumnName("section_id");
            e.Property(c => c.UserId).HasColumnName("user_id");
            e.Property(c => c.CourseId).HasColumnName("course_id");
            e.Property(c => c.CompletedAt).HasColumnName("completed_at");
        });

        modelBuilder.Entity<CourseCompletion>(e =>
        {
            e.ToTable("course_completions");
            e.HasKey(c => c.EnrollmentId);
            e.Property(c => c.EnrollmentId).HasColumnName("enrollment_id");
            e.Property(c => c.UserId).HasColumnName("user_id");
            e.Property(c => c.CourseId).HasColumnName("course_id");
            e.Property(c => c.CompletedAt).HasColumnName("completed_at");
        });

        // Isto kao outbox_messages u ostalim servisima.
        modelBuilder.Entity<OutboxMessage>(message =>
        {
            message.ToTable("outbox_messages");
            message.HasKey(m => m.Id);
            message.Property(m => m.Id).HasColumnName("id");
            message.Property(m => m.Type).HasColumnName("type").HasMaxLength(200).IsRequired();
            message.Property(m => m.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
            message.Property(m => m.OccurredAt).HasColumnName("occurred_at").IsRequired();
            message.Property(m => m.ProcessedAt).HasColumnName("processed_at");
            message.Property(m => m.Attempts).HasColumnName("attempts").IsRequired();
            message.Property(m => m.LastError).HasColumnName("last_error").HasMaxLength(2000);
            message.HasIndex(m => m.OccurredAt)
                .HasDatabaseName("IX_outbox_messages_unprocessed")
                .HasFilter("\"processed_at\" IS NULL");
        });
    }
}

// Samo za "dotnet ef migrations"; ne povezuje se na bazu.
public sealed class ProgressDbContextFactory : IDesignTimeDbContextFactory<ProgressDbContext>
{
    public ProgressDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ProgressDbContext>();
        ProgressDbContext.Configure(options, Environment.GetEnvironmentVariable("DB_CONNECTION_STRING") ?? "Host=localhost");
        return new ProgressDbContext(options.Options);
    }
}
