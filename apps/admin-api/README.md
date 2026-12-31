# Chet.Admin Backend

后端使用 .NET 10 Web API 和 EF Core 10，解决方案文件是 `Chet.Admin.slnx`。

## 项目职责

- `Chet.Admin.Api`：HTTP API、JWT、Swagger、过滤器、中间件，是唯一的组合根。
- `Chet.Admin.Application`：用例服务、契约、DTO、验证器和 Mapster 映射；通过 `IApplicationDbContext`、仓储与 `IUnitOfWork` 访问数据，不引用 Infrastructure 或 Api。
- `Chet.Admin.Domain`：领域实体，零外部依赖。
- `Chet.Admin.Infrastructure`：SQLite、EF Core migration、仓储、Redis 缓存、结构化日志和种子数据。
- `Chet.Admin.Worker`：后台任务宿主，默认运行审计日志定期清理（`Worker:AuditCleanup`）。
- `tests`：架构测试、单元测试和集成测试。

依赖方向：`Api -> Application, Infrastructure`；`Infrastructure -> Application, Domain`；`Application -> Domain`。`tests/Chet.Admin.ArchitectureTests` 会校验这些约束。

NuGet 版本集中在 `Directory.Packages.props`，SDK 固定在 `global.json`，分析器与 `TreatWarningsAsErrors` 在 `Directory.Build.props` 统一开启。

## 本地运行

```powershell
dotnet restore .\Chet.Admin.slnx -p:RestoreDisableParallel=true -m:1
dotnet run --project .\src\Chet.Admin.Api\Chet.Admin.Api.csproj
```

默认监听 `http://localhost:5000`。启动阶段执行 `src/Chet.Admin.Infrastructure/Persistence/Migrations` 下的 migration，并在非 `Production` 环境写入幂等种子数据（`Production` 默认不播种，可用 `Seed__Enabled=true` 显式开启）。运行时产物统一放在 `src/Chet.Admin.Api/data/`（数据库、DataProtection 密钥、上传文件）和 `logs/`。

## 配置

配置文件是 `src/Chet.Admin.Api/appsettings.json`。生产环境必须通过环境变量提供 JWT 密钥；`appsettings.json` 中的占位密钥只用于本地开发和测试，在 `Production` 环境下会被拒绝启动。

```text
ConnectionStrings__DefaultConnection=Data Source=/data/Chet.Admin.db
DataProtection__KeysPath=/data/keys
AppSettings__Storage__UploadsPath=/data/uploads
AppSettings__Jwt__SecretKey=<32+ chars strong secret>
AppSettings__Captcha__Enabled=true
AppSettings__Redis__Enabled=false
RateLimiting__Enabled=true
RateLimiting__TrustedProxies__0=10.0.0.10
Cors__AllowedOrigins__0=https://admin.example.com
AllowedHosts=admin.example.com
```

SQLite 适合单实例部署，多实例部署应切换到支持共享连接的数据库；`Chet.Admin.Worker` 与 API 共用同一数据库时应避免同时写入。

限流默认信任直连地址，只有配置在 `RateLimiting:TrustedProxies` 中的反向代理才会采信 `X-Forwarded-For` / `X-Real-IP`。

## 安全基线

- 不提供公开自助注册，账号由管理员通过 `POST /api/v1/users` 创建；新账号或管理员重置密码后需修改密码。
- 所有业务接口按菜单/按钮权限码校验（`[RequirePermission("...")]`，JWT 中 `permission` 声明或 `admin` 角色）。
- 用户、部门、审计日志查询与用户写操作均受数据范围约束（`All / Self / Dept / DeptAndChild / Custom`），默认角色数据范围为 `Self`。
- 登录默认要求图形验证码（`AppSettings:Captcha:Enabled`）；连续失败 5 次锁定 15 分钟，管理员可通过 `POST /api/v1/users/{id}/unlock` 解锁。
- 登出、改密、强制下线、角色/菜单权限变更会递增用户 `TokenVersion`，旧访问令牌立即失效；刷新令牌仅以 SHA-256 摘要存库，登出/改密/强制下线时清除。
- 密码策略由 `AppSettings:PasswordPolicy` 统一校验；密码过期或被要求改密时，除改密/登出/个人信息外的接口返回 403。
- 上传文件校验扩展名白名单、服务端 Content-Type 与文件头签名，并存放在 `AppSettings:Storage:UploadsPath`；审计日志对请求体中的密码/令牌字段脱敏。

## 数据库迁移

```powershell
dotnet ef migrations add MigrationName `
  --project .\src\Chet.Admin.Infrastructure\Chet.Admin.Infrastructure.csproj `
  --startup-project .\src\Chet.Admin.Api\Chet.Admin.Api.csproj `
  --output-dir Persistence\Migrations

dotnet ef database update `
  --project .\src\Chet.Admin.Infrastructure\Chet.Admin.Infrastructure.csproj `
  --startup-project .\src\Chet.Admin.Api\Chet.Admin.Api.csproj
```

应用启动时只执行已提交的 migration。不要在生产环境使用 `EnsureCreated` 代替 migration。

## 测试

测试目录按业务模块组织，具体约定见 [`tests/README.md`](tests/README.md)。

```powershell
dotnet build .\Chet.Admin.slnx -p:NuGetAudit=false -m:1
dotnet test .\tests\Chet.Admin.ArchitectureTests\Chet.Admin.ArchitectureTests.csproj -p:NuGetAudit=false
dotnet test .\tests\Chet.Admin.UnitTests\Chet.Admin.UnitTests.csproj -p:NuGetAudit=false
dotnet test .\tests\Chet.Admin.IntegrationTests\Chet.Admin.IntegrationTests.csproj -p:NuGetAudit=false
```

## Worker

```powershell
dotnet run --project .\src\Chet.Admin.Worker\Chet.Admin.Worker.csproj
```

默认每小时清理一次 90 天前的审计日志，通过 `Worker__AuditCleanup__Enabled`、`IntervalMinutes`、`RetentionDays` 调整。

## Docker

```powershell
$env:JWT_SECRET_KEY = "<32+ chars strong secret>"
docker compose up --build api
docker compose --profile with-worker up --build
docker compose --profile with-redis --profile with-worker up --build
```

Docker 构建上下文是 `apps/admin-api`，镜像同时发布 API 与 Worker：API 入口为 `Chet.Admin.Api.dll`，Worker 入口为 `worker/Chet.Admin.Worker.dll`。SQLite 数据和日志分别挂载到 Docker volume。
