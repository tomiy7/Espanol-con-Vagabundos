using System.Text;
using CoursesService.API.Access;
using CoursesService.API.Data;
using CoursesService.API.Errors;
using CoursesService.API.Options;
using CoursesService.API.Outbox;
using CoursesService.API.Progress;
using CoursesService.API.Repositories;
using Messaging.RabbitMq;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Sema baze (courses, lessons, sections, tasks) pripada Directus-u - ovde se samo cita.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// Napredak ucenika: svoje tabele i migracije, u semi "progress" iste baze.
builder.Services.AddDbContext<ProgressDbContext>(options =>
    ProgressDbContext.Configure(options, builder.Configuration.GetConnectionString("Default")));

// RabbitMQ: zavrsen kurs ide Groups-u kroz outbox. RabbitMq:Enabled=false iskljucuje slanje
// (outbox se i dalje upisuje, pa se nista ne gubi).
var rabbitMq = builder.Configuration.GetSection(RabbitMqOptions.SectionName);
if (rabbitMq.GetValue(nameof(RabbitMqOptions.Enabled), true))
{
    builder.Services.AddRabbitMqMessaging(rabbitMq);
    builder.Services.AddHostedService<OutboxDispatcher>();
}

var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Jwt:Secret not found");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Token se cuva da bi se prosledio Groups-u pri proveri pristupa lekciji.
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = false,
            ValidateAudience = false
        };
    });

builder.Services.AddAuthorization();

// CORS - dozvoli frontend na localhost:3000
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:3000").AllowAnyHeader().AllowAnyMethod());
});

builder.Services.Configure<PricingOptions>(builder.Configuration.GetSection(PricingOptions.Section));
builder.Services.Configure<PreviewOptions>(builder.Configuration.GetSection(PreviewOptions.Section));
builder.Services.Configure<GroupsServiceOptions>(builder.Configuration.GetSection(GroupsServiceOptions.Section));
builder.Services.Configure<PaymentsServiceOptions>(builder.Configuration.GetSection(PaymentsServiceOptions.Section));
builder.Services.Configure<DirectusOptions>(builder.Configuration.GetSection(DirectusOptions.Section));

builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<CourseProgress>();

// Pristup lekcijama odlucuje Groups (upis + broj otkljucanih lekcija).
builder.Services.AddHttpClient<IGroupsAccessClient, GroupsAccessClient>(c => c.Timeout = TimeSpan.FromSeconds(5));

// E-knjiga: Payments kaze da li je placena, Directus daje fajl.
builder.Services.AddHttpClient<EbookFiles>(c => c.Timeout = TimeSpan.FromSeconds(10));

// Greske: ProblemDetails sa stabilnim "code" poljem, i za odgovore koje pravi sam ASP.NET (401/403/404).
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions.TryAdd("code", ErrorCodes.ForStatus(context.ProblemDetails.Status)));

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Produkcija: migracije su poseban korak pre pokretanja servisa (docker-compose.prod.yml).
// Odnose se samo na semu "progress"; tabele kurseva pravi Directus.
if (args is ["migrate"])
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ProgressDbContext>().Database.MigrateAsync();
    return;
}

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<ProgressDbContext>().Database.Migrate();

    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

// Za WebApplicationFactory u testovima.
public partial class Program;
