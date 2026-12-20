using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using EVCharge.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EVCharge.Api.Infrastructure;

public static class RateLimits
{
    /// <summary>Endpoints that take a password or a code: limited per client IP.</summary>
    public const string Auth = "auth";
}

public static class ApiServiceCollectionExtensions
{
    public const string CorsPolicy = "clients";

    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration config)
    {
        services
            .AddControllers(options =>
            {
                // Validation errors are keyed by JSON names ("email"), as clients send them.
                options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
            })
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
            {
                var problem = new ValidationProblemDetails(context.ModelState)
                {
                    Title = "Girdiğiniz bilgileri kontrol edin.",
                    Status = StatusCodes.Status400BadRequest,
                };
                problem.Extensions["code"] = "validation_failed";
                return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
            });

        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier);
            if (context.ProblemDetails.Status == StatusCodes.Status401Unauthorized
                && !context.ProblemDetails.Extensions.ContainsKey("code"))
            {
                context.ProblemDetails.Title = "Bu işlem için giriş yapmalısınız.";
                context.ProblemDetails.Extensions["code"] = "unauthenticated";
            }
            else if (context.ProblemDetails.Status == StatusCodes.Status403Forbidden
                && !context.ProblemDetails.Extensions.ContainsKey("code"))
            {
                context.ProblemDetails.Title = "Bu işlem için yetkiniz yok.";
                context.ProblemDetails.Extensions["code"] = "forbidden";
            }
        });
        services.AddExceptionHandler<ProblemExceptionHandler>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                // Keep claim names as they are in the token ("sub", "role") instead of mapping them.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = TokenService.SigningKey(jwt.Value),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = "name",
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        // Secure by default: every endpoint needs a signed-in user unless it says [AllowAnonymous].
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        var authPermits = config.GetValue("RateLimiting:AuthPermitsPerMinute", 10);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimits.Auth, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPermits,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
            options.OnRejected = async (context, ct) =>
            {
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                var problem = new ProblemDetails
                {
                    Title = "Çok fazla deneme yaptınız. Lütfen bir dakika sonra tekrar deneyin.",
                    Status = StatusCodes.Status429TooManyRequests,
                };
                problem.Extensions["code"] = "too_many_requests";
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = problem,
                });
            };
        });

        // Browsers only: the Expo web build and, later, the manager panel. Native apps need no CORS.
        var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()));

        services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
        services.AddHealthChecks();

        return services;
    }
}
