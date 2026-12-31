# Chet.Admin Backend

后端使用 .NET 10 Web API 和 EF Core，解决方案文件是 `Chet.Admin.Backend.slnx`。

## 项目职责

- `Chet.Admin.Api` 提供 HTTP API、JWT、Swagger、过滤器和中间件。
- `Chet.Admin.Application` 提供应用模型、验证器和接口契约。
- `Chet.Admin.Application.Runtime` 承载应用服务实现、事务编排和 ORM 适配。
- `Chet.Admin.Domain` 保存领域实体和跨基础设施的业务模型。
- `Chet.Admin.Infrastructure` 提供 SQLite、EF Core migration、仓储、Redis 和结构化日志。
- `Chet.Admin.Worker` 预留定时任务、消息消费和 outbox 投递。
- `tests` 包含单元测试和集成测试。

`Chet.Admin.Application.Runtime` 是普通类库项目，不需要单独创建同名解决方案文件夹。它引用纯 Application 和 Domain，Infrastructure 负责提供数据库实现。

## 本地运行

```powershell
dotnet restore .\Chet.Admin.Backend.slnx -p:RestoreDisableParallel=true -m:1
dotnet run --project .\src\Chet.Admin.Api\Chet.Admin.Api.csproj
```

默认监听 `http://localhost:5000`。启动阶段执行 `src/Chet.Admin.Infrastructure/Persistence/Migrations` 下的 migration，并执行幂等种子数据。数据库文件位于 `src/Chet.Admin.Api/Chet.Admin.db`，属于本地运行产物。

## 配置

配置文件是 `src/Chet.Admin.Api/appsettings.json`。生产环境通过环境变量覆盖：

```text
ConnectionStrings__DefaultConnection=Data Source=/data/Chet.Admin.db
AppSettings__Jwt__SecretKey=<strong-secret>
AppSettings__Redis__Enabled=false
Cors__AllowedOrigins__0=https://admin.example.com
```

JWT 密钥、连接字符串和 CORS 来源不应写入源代码。SQLite 适合单实例部署，多实例部署应切换到支持共享连接的数据库。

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
dotnet build .\Chet.Admin.Backend.slnx -p:NuGetAudit=false -m:1
dotnet test .\tests\Chet.Admin.ArchitectureTests\Chet.Admin.ArchitectureTests.csproj -p:NuGetAudit=false
dotnet test .\tests\Chet.Admin.UnitTests\Chet.Admin.UnitTests.csproj -p:NuGetAudit=false
dotnet test .\tests\Chet.Admin.IntegrationTests\Chet.Admin.IntegrationTests.csproj -p:NuGetAudit=false
```

## Docker

```powershell
docker compose up --build api
docker compose --profile with-redis up --build
```

Docker 构建上下文是当前 `apps/backend` 目录，Dockerfile 只复制当前四个项目的 csproj 和源代码。API 容器监听 8080，SQLite 数据和日志分别挂载到 Docker volume。
