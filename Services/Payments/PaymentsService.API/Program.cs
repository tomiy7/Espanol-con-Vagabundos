using System.Text;
using System.Text.Json.Serialization;
using Messaging.Contracts;
using Messaging.RabbitMq;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using PaymentsService.API.Documents;
using PaymentsService.API.Errors;
using PaymentsService.API.Security;
using PaymentsService.Application.Commands;
using PaymentsService.Application.Interfaces;
using PaymentsService.Application.Plans;
using PaymentsService.Application.Promotions;
using PaymentsService.Application.Queries.GetOverduePayments;
using PaymentsService.Application.Queries.GetPaymentsByCourse;
using PaymentsService.Application.Queries.GetPendingPayments;
using PaymentsService.Domain.Plans;
using PaymentsService.Infrastructure.Data;
using PaymentsService.Infrastructure.Documents;
using PaymentsService.Infrastructure.Issuing;
using PaymentsService.Infrastructure.Mails;
using PaymentsService.Infrastructure.Messaging;
using PaymentsService.Infrastructure.Outbox;
using PaymentsService.Infrastructure.Pricing;
using PaymentsService.Infrastructure.Qr;
using PaymentsService.Infrastructure.Repository;
using PaymentsService.Infrastructure.Users;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

var jwtSecret = builder.Configuration["Jwt:Secret"]
                ?? throw new InvalidOperationException("Jwt:Secret is not set. Use User Secrets or environment variables.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = false,
            ValidateAudience = false
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:3000").AllowAnyHeader().AllowAnyMethod());
});

// Podesavanja: rokovi/rate, izdavac, Courses (cene), primalac uplate.
builder.Services.AddOptions<ScheduleRules>().Bind(builder.Configuration.GetSection(ScheduleRules.SectionName))
    .Validate(r => { r.Validate(); return true; }).ValidateOnStart();
builder.Services.Configure<IssuerOptions>(builder.Configuration.GetSection(IssuerOptions.SectionName));
builder.Services.Configure<CoursesServiceOptions>(builder.Configuration.GetSection(CoursesServiceOptions.SectionName));
builder.Services.AddOptions<PaymentReceiverOptions>().Bind(builder.Configuration.GetSection(PaymentReceiverOptions.SectionName))
    .Validate(o => o.IsValid(), "Payments:Receiver:Account is not a valid 18-digit account (control digits do not match).")
    .ValidateOnStart();
builder.Services.AddOptions<PaymentMailOptions>().Bind(builder.Configuration.GetSection(PaymentMailOptions.SectionName))
    .Validate(o => o.IsValid(), "Payments:Mails values must not be negative.").ValidateOnStart();
builder.Services.AddOptions<ServiceAuthOptions>().Bind(builder.Configuration.GetSection(ServiceAuthOptions.SectionName))
    .Validate(o => o.IsValid(), $"ServiceAuth:ApiKey must be at least {ServiceAuthOptions.MinKeyLength} characters long.")
    .ValidateOnStart();
builder.Services.Configure<AuthServiceOptions>(builder.Configuration.GetSection(AuthServiceOptions.SectionName));

// Infrastructure
builder.Services.AddScoped<PaymentRepository>();
builder.Services.AddScoped<IPaymentRepository>(sp => sp.GetRequiredService<PaymentRepository>());
builder.Services.AddScoped<IPlanPaymentQueries>(sp => sp.GetRequiredService<PaymentRepository>());
builder.Services.AddScoped<IPaymentPlanRepository, PaymentPlanRepository>();
builder.Services.AddScoped<IGroupScheduleRepository, GroupScheduleRepository>();
builder.Services.AddScoped<IPromotionRepository, PromotionRepository>();
builder.Services.AddScoped<IAuditTrail, AuditTrail>();
builder.Services.AddScoped<IPaymentMailQueue, PaymentMailQueue>();
builder.Services.AddHttpClient<IUserDirectory, AuthUserDirectory>(c => c.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddSingleton<ISlipAvailability, SlipAvailability>();
builder.Services.AddScoped<PaymentSlips>();
builder.Services.AddScoped<IQrCodeGenerator, IpsQrCodeGenerator>();
builder.Services.AddScoped<IPaymentSlipGenerator, PaymentSlipGenerator>();
builder.Services.AddHttpClient<ICoursePricing, CoursePricingClient>(c => c.Timeout = TimeSpan.FromSeconds(5));

// Izdavac uplatnica: na signal (novi plan) i periodicno (cena jos nije uneta / Courses ne radi).
builder.Services.AddSingleton<PlanIssuerSignal>();
builder.Services.AddSingleton<IPlanIssuerSignal>(sp => sp.GetRequiredService<PlanIssuerSignal>());
builder.Services.AddHostedService<PlanIssuerService>();

// Application
builder.Services.AddScoped<PaymentCommands>();
builder.Services.AddScoped<ReissuePaymentHandler>();
builder.Services.AddScoped<PlanCommands>();
builder.Services.AddScoped<PlanQueries>();
builder.Services.AddScoped<PromotionCommands>();
builder.Services.AddScoped<PromotionQueries>();
builder.Services.AddScoped<GroupEventHandlers>();
builder.Services.AddScoped<IssueAwaitingPlansHandler>();
builder.Services.AddScoped<PaymentMailsHandler>();
builder.Services.AddScoped<GetPendingPaymentsHandler>();
builder.Services.AddScoped<GetPaymentsByCourseHandler>();
builder.Services.AddScoped<GetOverduePaymentsHandler>();

// Poruke iz Groups-a (red "payments"): potvrdjene grupe, kasni clanovi, pomeren datum,
// otkazani upisi i rasformirane grupe. RabbitMq:Enabled=false iskljucuje slusanje.
var rabbitMq = builder.Configuration.GetSection(RabbitMqOptions.SectionName);
if (rabbitMq.GetValue(nameof(RabbitMqOptions.Enabled), true))
{
    builder.Services.AddRabbitMqMessaging(rabbitMq)
        .AddHandler<GroupConfirmed, GroupConfirmedConsumer>()
        .AddHandler<MemberJoinedConfirmedGroup, MemberJoinedConfirmedGroupConsumer>()
        .AddHandler<FirstLessonRescheduled, FirstLessonRescheduledConsumer>()
        .AddHandler<MemberMoved, MemberMovedConsumer>()
        .AddHandler<PaymentPlanChosen, PaymentPlanChosenConsumer>()
        .AddHandler<EnrollmentCancelled, EnrollmentCancelledConsumer>()
        .AddHandler<GroupDissolved, GroupDissolvedConsumer>();

    // Mejlovi: provera uplata upisuje poruke u outbox, a OutboxDispatcher ih salje.
    builder.Services.AddHostedService<PaymentMailService>();
    builder.Services.AddHostedService<OutboxDispatcher>();
}

// Greske: ProblemDetails sa stabilnim "code" poljem (vidi PaymentsExceptionHandler).
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions.TryAdd("code", ErrorCodes.ForStatus(context.ProblemDetails.Status)));
builder.Services.AddExceptionHandler<PaymentsExceptionHandler>();

builder.Services.AddHealthChecks().AddDbContextCheck<PaymentDbContext>();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Unesi JWT token ovako: Bearer {tvoj token}"
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var app = builder.Build();

// Produkcija: migracije su poseban korak pre pokretanja servisa (docker-compose.prod.yml).
if (args is ["migrate"])
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.MigrateAsync();
    return;
}

// Migracije se same primenjuju samo u Development-u (u produkciji je to poseban korak).
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.Migrate();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

// Za WebApplicationFactory u testovima.
public partial class Program;
