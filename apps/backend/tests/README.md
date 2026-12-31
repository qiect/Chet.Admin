# 后端测试结构

测试按质量层级和业务模块组织，测试文件与生产模块保持同名，便于定位覆盖范围。

```text
tests/
├── Chet.Admin.ArchitectureTests/
│   └── LayerDependencyTests.cs
├── Chet.Admin.UnitTests/
│   └── Modules/
│       ├── Identity/
│       ├── Authorization/
│       ├── Organization/
│       ├── SystemSettings/
│       ├── Audit/
│       ├── Files/
│       └── Shared/
└── Chet.Admin.IntegrationTests/
    └── Modules/
        ├── Identity/
        ├── Authorization/
        ├── Organization/
        ├── SystemSettings/
        ├── Audit/
        └── Files/
```

- `ArchitectureTests` 验证项目引用方向，防止 Application 重新依赖 EF Core、Infrastructure 或 Runtime。
- `UnitTests` 使用 mock 或纯内存对象验证应用服务的业务分支、异常、映射和副作用。
- `IntegrationTests` 使用隔离数据库和 `WebApplicationFactory` 验证服务组合、认证、数据库协作和模块 API。
- API 测试通过 `ApiModuleTestBase` 复用登录和鉴权流程，每个模块单独声明自己的 endpoint 场景。

新增业务模块时，至少同时创建对应的 `UnitTests/Modules/<Module>` 和 `IntegrationTests/Modules/<Module>` 目录，避免把不同模块继续堆到共享测试文件中。
