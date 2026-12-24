using System.Text.Json;
using System.Text.Json.Serialization;
using Chiya.Api.Data;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Middleware;
using Chiya.Api.Models.Identity;
using Chiya.Api.Options;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerUI;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        // api-reference.md §1 error envelope for [ApiController]'s automatic model-validation 400s.
        options.InvalidModelStateResponseFactory = context =>
        {
            var fieldError = context.ModelState.First(kvp => kvp.Value?.Errors.Count > 0);
            var message = fieldError.Value!.Errors[0].ErrorMessage;
            var response = new ErrorResponse("VALIDATION_ERROR", message, new { field = fieldError.Key });
            return new BadRequestObjectResult(response);
        };
    })
    .AddJsonOptions(options =>
    {
        // Enums as camelCase strings (e.g. "streetStall") — independent of EF's own
        // PascalCase HasConversion<string>() used for the Postgres columns.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        // Omits fields like `attribution` entirely (not `null`) for non-Google places, per api-reference.md §4.1.
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info = new OpenApiInfo
        {
            Title = "Chiya API",
            Version = "v1",
            Description = "Backend for Chiya, a social cataloguing/review app for restaurants and food places. "
                + "See api-reference.md in the repo for the full contract this API is built against.",
        };

        // Bearer JWT auth, per api-reference.md §1 — required on every endpoint except /auth/login/*.
        var bearerScheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "JWT access token issued by /auth/login/*.",
        };
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["Bearer"] = bearerScheme,
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document, null)] = [],
        });

        return Task.CompletedTask;
    });
});

builder.Services.AddDbContext<ChiyaDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("ChiyaDb"),
        npgsqlOptions => npgsqlOptions.UseNetTopologySuite()));

// Identity: credentials/external-login only (AddIdentityCore, not AddIdentity — no cookie/role
// machinery, nothing in api-reference.md needs roles). Profile data lives on the domain User row.
builder.Services.AddIdentityCore<ApplicationUser>(options => options.User.RequireUniqueEmail = true)
    .AddEntityFrameworkStores<ChiyaDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<GoogleOptions>(builder.Configuration.GetSection(GoogleOptions.SectionName));
builder.Services.Configure<PlacesOptions>(builder.Configuration.GetSection(PlacesOptions.SectionName));

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    var signingKey = jwtSection["SigningKey"];
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtSection["Issuer"],
        ValidateAudience = true,
        ValidAudience = jwtSection["Audience"],
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Convert.FromBase64String(signingKey ?? string.Empty)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
    };
    // api-reference.md §1 error envelope — otherwise a missing/expired/invalid bearer token
    // returns ASP.NET Core's default empty 401/403 instead of {"error","message"}.
    options.Events = new JwtBearerEvents
    {
        OnChallenge = async context =>
        {
            context.HandleResponse();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(
                new ErrorResponse("UNAUTHORIZED", "Authentication required"), JsonSerializerOptions.Web));
        },
        OnForbidden = async context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(
                new ErrorResponse("FORBIDDEN", "You do not have permission to perform this action"), JsonSerializerOptions.Web));
        },
    };
});
builder.Services.AddAuthorization();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddKeyedScoped<IExternalIdentityVerifier, GoogleIdentityVerifier>("google");
builder.Services.AddScoped<ICounterService, CounterService>();
builder.Services.AddScoped<IPlaceSubmissionService, PlaceSubmissionService>();
builder.Services.AddScoped<IEntityExistenceChecker, EntityExistenceChecker>();
builder.Services.AddScoped<ITextSanitizer, TextSanitizer>();
builder.Services.AddScoped<IUserProfileService, UserProfileService>();
builder.Services.AddHttpClient<IGooglePlacesClient, GooglePlacesClient>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Default", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
        }
        else
        {
            var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            policy.WithOrigins(allowedOrigins).AllowAnyMethod().AllowAnyHeader();
        }
    });
});

var app = builder.Build();

// Exception middleware first so it wraps everything downstream, including auth failures
// that reach it via a re-thrown exception rather than a JwtBearerEvents handler.
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Chiya API v1");
        options.RoutePrefix = "swagger";
        options.DocExpansion(DocExpansion.List);
    });
}

app.UseHttpsRedirection();

app.UseCors("Default");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
