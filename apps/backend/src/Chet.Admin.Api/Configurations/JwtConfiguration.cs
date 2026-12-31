using Chet.Admin.Api.Middleware;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;

namespace Chet.Admin.Api.Configurations;

public static class JwtConfiguration
{
    public const string MustChangePasswordItemKey = "MustChangePassword";

    public static void ConfigureJwt(this IServiceCollection services, AppSettings appSettings)
    {
        if (appSettings?.Jwt != null && appSettings.Jwt.Enabled)
        {
            var secretKey = appSettings.Jwt.SecretKey;
            if (string.IsNullOrWhiteSpace(secretKey) || secretKey.Length < 32)
            {
                throw new InvalidOperationException("AppSettings:Jwt:SecretKey must be configured with at least 32 characters.");
            }

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = appSettings.Jwt.Issuer,
                        ValidAudience = appSettings.Jwt.Audience,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey))
                    };

                    options.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = async context =>
                        {
                            var securityToken = context.SecurityToken;
                            var principal = context.Principal;
                            if (securityToken == null || principal == null)
                            {
                                return;
                            }

                            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier)
                                          ?? principal.FindFirst(JwtRegisteredClaimNames.Sub);
                            if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
                            {
                                return;
                            }

                            var onlineUserService = context.HttpContext.RequestServices.GetService<IOnlineUserService>();
                            if (onlineUserService != null && onlineUserService.IsTokenRevoked(userId, securityToken.ValidFrom))
                            {
                                context.Fail("Token has been revoked");
                                return;
                            }

                            var dbContext = context.HttpContext.RequestServices.GetService<IApplicationDbContext>();
                            if (dbContext == null)
                            {
                                return;
                            }

                            var user = await dbContext.Users
                                .AsNoTracking()
                                .FirstOrDefaultAsync(u => u.Id == userId, context.HttpContext.RequestAborted);
                            if (user == null)
                            {
                                context.Fail("User no longer exists");
                                return;
                            }

                            var versionClaim = principal.FindFirst("token_version")?.Value;
                            if (!int.TryParse(versionClaim, out var tokenVersion) || tokenVersion != user.TokenVersion)
                            {
                                context.Fail("Token has been revoked");
                                return;
                            }

                            var settings = context.HttpContext.RequestServices.GetService<AppSettings>();
                            var mustChangePassword = user.MustChangePassword;
                            if (!mustChangePassword
                                && settings?.PasswordPolicy?.ExpirationDays > 0
                                && user.PasswordChangedAt.HasValue)
                            {
                                mustChangePassword = (DateTime.UtcNow - user.PasswordChangedAt.Value).TotalDays
                                    > settings.PasswordPolicy.ExpirationDays;
                            }

                            context.HttpContext.Items[MustChangePasswordItemKey] = mustChangePassword;
                        },
                        OnChallenge = context =>
                        {
                            context.HandleResponse();
                            context.Response.StatusCode = 401;
                            context.Response.ContentType = "application/json";

                            var message = "未授权访问，请先登录";
                            if (context.AuthenticateFailure is SecurityTokenExpiredException)
                            {
                                message = "登录已过期，请重新登录";
                            }
                            else if (context.AuthenticateFailure is SecurityTokenException)
                            {
                                message = "认证失败，请重新登录";
                            }

                            var response = new { success = false, message, statusCode = 401 };
                            return context.Response.WriteAsJsonAsync(response);
                        }
                    };
                });
        }
        else
        {
            services.AddAuthentication(options =>
            {
                options.DefaultScheme = "AllowAll";
            })
            .AddScheme<AuthenticationSchemeOptions, AllowAllAuthenticationHandler>("AllowAll", null);
        }

        services.AddAuthorization();
    }

    public static void ConfigureAuthMiddleware(this WebApplication app, AppSettings appSettings)
    {
        if (appSettings?.Jwt != null && appSettings.Jwt.Enabled)
        {
            app.UseAuthentication();
            app.UseMiddleware<PasswordChangeRequiredMiddleware>();
            app.UseAuthorization();
        }
    }
}

public class AllowAllAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public AllowAllAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> optionsMonitor, ILoggerFactory logger, UrlEncoder encoder) : base(optionsMonitor, logger, encoder)
    { }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, "Anonymous"),
            new Claim(ClaimTypes.Role, "Guest")
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
