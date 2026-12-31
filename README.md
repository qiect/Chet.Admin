# Chet.Admin

Chet.Admin 是一个前后端分离的企业级后台管理基础项目。仓库按运行边界组织代码，后端使用 .NET 10 Web API，前端使用 Vue 3、Vite、TypeScript 和 Ant Design Vue。

## 目录结构

```text
Chet.Admin/
├── apps/backend/
│   ├── Chet.Admin.Backend.slnx
│   ├── src/
│   │   ├── Chet.Admin.Api/             # HTTP 表示层和应用入口
│   │   ├── Chet.Admin.Application/     # 用例模型、契约和校验器
│   │   ├── Chet.Admin.Application.Runtime/ # 应用服务运行时和 EF 适配
│   │   ├── Chet.Admin.Domain/          # 领域实体和领域规则
│   │   ├── Chet.Admin.Infrastructure/  # EF Core、SQLite、缓存和外部服务
│   │   └── Chet.Admin.Worker/          # 后台任务和消息消费者
│   ├── tests/
│   │   ├── Chet.Admin.ArchitectureTests/
│   │   ├── Chet.Admin.UnitTests/
│   │   └── Chet.Admin.IntegrationTests/
│   ├── Dockerfile
│   └── docker-compose.yml
├── frontend/
│   ├── apps/web-antd/              # 管理端应用
│   ├── packages/                   # 可复用前端包
│   └── package.json
├── packages/                       # 跨应用契约和共享包
├── deploy/                         # 容器、网关和生产部署边界
├── docs/                           # 架构、开发、部署和 API 文档
└── tools/                          # 重命名和布局维护工具
```

## 分层依赖

```mermaid
flowchart LR
    Api[Chet.Admin.Api] --> Application[Chet.Admin.Application]
    Api --> Runtime[Chet.Admin.Application.Runtime]
    Api --> Infrastructure[Chet.Admin.Infrastructure]
    Infrastructure --> Application
    Application --> Domain[Chet.Admin.Domain]
    Tests[Tests] --> Api
    Tests --> Infrastructure
```

`Domain` 不依赖其他业务层。`Application` 只定义业务用例模型、校验器和端口。`Application.Runtime` 实现当前应用服务和事务编排。`Infrastructure` 实现持久化、缓存和外部服务。`Api` 负责 HTTP、认证、中间件和组合根。控制器不直接操作数据库。

## 快速启动

首次启动会通过 EF Core migration 创建 `apps/backend/src/Chet.Admin.Api/Chet.Admin.db`，随后写入演示数据。数据库文件属于运行产物，已加入忽略规则。

```powershell
# 后端
cd apps\backend
dotnet run --project .\src\Chet.Admin.Api\Chet.Admin.Api.csproj

# 新终端启动前端
cd frontend
pnpm install
pnpm dev:antd
```

默认地址如下：

- 前端：http://localhost:5666
- API：http://localhost:5000
- Swagger：http://localhost:5000/swagger
- 健康检查：http://localhost:5000/api/v1/health
- 就绪检查：http://localhost:5000/api/v1/health/ready

默认演示账号：`admin@example.com / Admin@123`。生产环境必须通过环境变量替换 JWT 密钥和初始账号策略。

## 验证

```powershell
.\tools\verify-stack.ps1 -SkipBuild

dotnet build .\apps\backend\Chet.Admin.Backend.slnx -p:NuGetAudit=false -m:1
dotnet test .\apps\backend\tests\Chet.Admin.ArchitectureTests\Chet.Admin.ArchitectureTests.csproj -p:NuGetAudit=false
dotnet test .\apps\backend\tests\Chet.Admin.UnitTests\Chet.Admin.UnitTests.csproj -p:NuGetAudit=false
dotnet test .\apps\backend\tests\Chet.Admin.IntegrationTests\Chet.Admin.IntegrationTests.csproj -p:NuGetAudit=false

cd frontend
pnpm run build:antd
```

如果本机 Corepack 无法下载 pnpm，可直接使用已安装的本地工具链执行 `node_modules/.bin/turbo.CMD build --filter=@vben/web-antd`。

## 文档入口

- [系统架构](docs/02-系统架构.md)
- [快速开始](docs/03-快速开始.md)
- [后端开发指南](docs/04-后端开发指南.md)
- [前端开发指南](docs/05-前端开发指南.md)
- [API 接口文档](docs/06-API接口文档.md)
- [数据库设计](docs/07-数据库设计.md)
- [部署指南](docs/08-部署指南.md)
- [重命名和布局维护](docs/10-项目重命名指南.md)
- [企业级模板架构](docs/11-企业级模板架构.md)
- [微服务兼容设计](docs/12-微服务兼容设计.md)
