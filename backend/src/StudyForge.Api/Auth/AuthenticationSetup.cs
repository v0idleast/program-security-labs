using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auth;

namespace StudyForge.Api.Auth;

/// <summary>JWT bearer authentication, the authorization defaults and rate limiting for auth endpoints.</summary>
public static class AuthenticationSetup
{
    /// <summary>Rate-limiting policy applied to the credential endpoints (login, register).</summary>
    public const string CredentialsRateLimitPolicy = "credentials";

    /// <summary>Rate-limiting policy for joining groups, so join codes cannot be guessed.</summary>
    public const string JoinGroupRateLimitPolicy = "join-group";

    /// <summary>Authorization policy of the administration: the session was started with a second factor (unless configured otherwise).</summary>
    public const string SecondFactorPolicy = "second-factor";

    public static WebApplicationBuilder AddStudyForgeAuthentication(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
        var signingKey = new SymmetricSecurityKey(ResolveSigningKey(settings, builder.Environment));

        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(signingKey);
        builder.Services.AddSingleton(new RefreshTokenSettings(TimeSpan.FromDays(settings.RefreshTokenDays)));
        builder.Services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
        var twoFactor = builder.Configuration.GetSection(TwoFactorSettings.SectionName).Get<TwoFactorSettings>() ?? new TwoFactorSettings();
        builder.Services.AddSingleton(twoFactor);
        builder.Services.AddDataProtection().SetApplicationName("StudyForge");
        builder.Services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        builder.Services.AddSingleton<ITwoFactorChallengeIssuer, JwtTwoFactorChallengeIssuer>();
        builder.Services.AddScoped<SessionIssuer>();
        builder.Services.AddScoped<SecondFactorVerifier>();
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<AccountSecurityService>();

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKey = signingKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuerSigningKey = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = StudyForgeClaims.Name,
                    RoleClaimType = StudyForgeClaims.Role,
                };
                options.Events = new JwtBearerEvents { OnTokenValidated = EnsureSessionAsync };
            });

        builder.Services.AddAuthorizationBuilder().AddPolicy(SecondFactorPolicy, policy => policy
            .RequireAssertion(context => !twoFactor.RequiredForAdmins || context.User.HasClaim(StudyForgeClaims.SecondFactor, "1")));

        var permitPerMinute = builder.Configuration.GetValue("RateLimiting:CredentialsPerMinute", 10);
        var joinsPerMinute = builder.Configuration.GetValue("RateLimiting:JoinsPerMinute", 10);
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(CredentialsRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitPerMinute, Window = TimeSpan.FromMinutes(1) }));
            options.AddPolicy(JoinGroupRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(StudyForgeClaims.UserId)?.Value ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = joinsPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });

        return builder;
    }

    /// <summary>Refuses tokens of accounts that were blocked (or changed role) after the token was issued.</summary>
    private static async Task EnsureSessionAsync(TokenValidatedContext context)
    {
        var user = context.Principal!;
        var authService = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
        if (!Guid.TryParse(user.FindFirst(StudyForgeClaims.UserId)?.Value, out var userId)
            || !await authService.IsSessionValidAsync(
                userId,
                user.FindFirst(StudyForgeClaims.SessionStamp)?.Value,
                user.FindFirst(StudyForgeClaims.Role)?.Value,
                context.HttpContext.RequestAborted))
        {
            context.Fail("The session has ended.");
        }
    }

    private static byte[] ResolveSigningKey(JwtSettings settings, IWebHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(settings.SigningKey))
        {
            var key = Encoding.UTF8.GetBytes(settings.SigningKey);
            return key.Length >= JwtSettings.MinimumKeyBytes
                ? key
                : throw new InvalidOperationException($"Jwt:SigningKey must be at least {JwtSettings.MinimumKeyBytes} bytes long.");
        }

        if (environment.IsDevelopment())
        {
            // Tokens signed with a per-run key stop working after a restart; the SPA then silently
            // refreshes with its refresh-token cookie, which is stored in the database.
            return RandomNumberGenerator.GetBytes(64);
        }

        throw new InvalidOperationException("Jwt:SigningKey is not configured. Set the Jwt__SigningKey environment variable.");
    }
}
