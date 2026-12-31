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

/// <summary>
/// JWT 认证配置扩展类：注册 JWT Bearer 认证、令牌校验事件及认证中间件。
/// </summary>
/// <remarks>
/// 当 <see cref="AppSettings.Jwt"/> 未启用时，回退注册 <see cref="AllowAllAuthenticationHandler"/> 以允许匿名访问。
/// </remarks>
public static class JwtConfiguration
{
    /// <summary>
    /// <see cref="HttpContext.Items"/> 中的键名，用于暂存当前用户是否必须修改密码的标记，供后续中间件读取。
    /// </summary>
    public const string MustChangePasswordItemKey = "MustChangePassword";

    /// <summary>
    /// 配置 JWT Bearer 认证及授权服务。
    /// </summary>
    /// <param name="services">依赖注入服务集合。</param>
    /// <param name="appSettings">应用配置，其中 <see cref="AppSettings.Jwt"/> 决定认证开关与令牌校验参数。</param>
    /// <exception cref="InvalidOperationException">
    /// 当 JWT 已启用但密钥为空或长度不足 32 个字符时抛出。
    /// </exception>
    /// <remarks>
    /// 令牌校验通过后会依次检查令牌是否已被吊销、用户是否仍然存在、令牌版本是否与用户当前版本一致，
    /// 并计算密码是否过期，将「必须修改密码」标记写入 <see cref="HttpContext.Items"/>。
    /// 认证失败时统一输出 401 的 JSON 响应。
    /// </remarks>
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

    /// <summary>
    /// 按配置顺序挂载认证、强制改密校验与授权中间件；仅在 JWT 启用时生效。
    /// </summary>
    /// <param name="app">Web 应用程序实例。</param>
    /// <param name="appSettings">应用配置，用于判断是否启用 JWT 认证。</param>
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

/// <summary>
/// 允许所有请求通过认证的占位处理器：为每个请求生成匿名用户主体，仅用于未启用 JWT 的开发或测试场景。
/// </summary>
public class AllowAllAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>
    /// 初始化允许所有请求通过的认证处理器。
    /// </summary>
    /// <param name="optionsMonitor">认证方案选项监视器。</param>
    /// <param name="logger">日志记录器工厂。</param>
    /// <param name="encoder">响应输出的 URL 编码器。</param>
    public AllowAllAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> optionsMonitor, ILoggerFactory logger, UrlEncoder encoder) : base(optionsMonitor, logger, encoder)
    { }

    /// <summary>
    /// 始终返回认证成功，并构造包含 <c>Anonymous</c> 用户名与 <c>Guest</c> 角色的用户主体。
    /// </summary>
    /// <returns>表示认证成功的认证结果。</returns>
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
