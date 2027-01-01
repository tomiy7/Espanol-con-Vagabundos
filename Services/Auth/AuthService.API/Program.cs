using System.Text;
using AuthService.API.Data;
using AuthService.API.Outbox;
using AuthService.API.Repositories;
using AuthService.API.Services;
using Messaging.RabbitMq;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// CORS - dozvoli frontend na localhost:3000
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("Default")
    )
);

// JWT
var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException(
        "Jwt:Secret nije postavljen. Proveri appsettings.json, User Secrets, ili environment varijable."
    );

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSecret)
            ),

            ValidateIssuer = false,
            ValidateAudience = false
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddPublicAccountRateLimit(builder.Configuration);

// Repositories
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

// Services
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<UserTokenService>();

// Poruke (RabbitMQ): mejlovi za potvrdu naloga i novu lozinku idu kroz outbox
// (UserTokenService upisuje dogadjaj u istoj transakciji, OutboxDispatcher salje),
// a salje ih Notifications servis. RabbitMq:Enabled=false iskljucuje slanje
// (outbox i dalje upisuje, pa se nista ne gubi).
var rabbitMq = builder.Configuration.GetSection(RabbitMqOptions.SectionName);
if (rabbitMq.GetValue(nameof(RabbitMqOptions.Enabled), true))
{
    builder.Services.AddRabbitMqMessaging(rabbitMq);
    builder.Services.AddHostedService<OutboxDispatcher>();
}

// Greske: { error, message } umesto 500 sa detaljima (vidi AuthExceptionHandler).
builder.Services.AddExceptionHandler<AuthExceptionHandler>();
builder.Services.AddProblemDetails();

// Controllers + OpenAPI
builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger + JWT Authorization
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "JWT Authorization header using the Bearer scheme."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("bearer", document)] = []
    });
});

var app = builder.Build();

// Produkcija: migracije su poseban korak pre pokretanja servisa (docker-compose.prod.yml).
if (args is ["migrate"])
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    return;
}

// Development: migracije se primenjuju same na startu (kao u Groups i Notifications).
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// Swagger
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwagger();
    app.UseSwaggerUI();
}

// Middleware
app.UseExceptionHandler();
app.UseCors("Frontend");
app.UseRateLimiter();

app.UseAuthentication();
// Posle UseAuthentication: servisni kljuc (ServiceAuth:ApiKey) vazi samo za citanje korisnika.
app.UseMiddleware<ServiceApiKeyMiddleware>();
app.UseAuthorization();

app.MapControllers();

app.Run();