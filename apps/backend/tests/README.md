# 后端测试结构

测试按质量层级和业务模块组织，测试文件与生产模块保持同名，便于定位覆盖范围。

```text
tests/
├── Chet.Admin.ArchitectureTests/
│   └── LayerDependencyTests.cs
├── Chet.Admin.UnitTests/
│   ├── Common/          # 映射等跨模块测试
│   └── Modules/
│       ├── Identity/
│       ├── Authorization/
│       ├── Organization/
│       ├── SystemSettings/
│       ├── Audit/
│       └── Files/
└── Chet.Admin.IntegrationTests/
    ├── Modules/
    │   ├── ApiModuleTestBase.cs
    │   ├── ApiSmokeTests.cs
    │   ├── Identity/
    │   ├── Authorization/
    │   ├── Organization/
    │   ├── SystemSettings/
    │   ├── Audit/
    │   └── Files/
    └── Properties/
```

- 测试文件的命名空间与所在目录保持一致（如 `Chet.Admin.UnitTests.Modules.Identity`），测试类名与生产类同名加 `Tests` 后缀。
- `ArchitectureTests` 验证项目引用方向：Domain 零依赖、Application 不引用 Infrastructure/Api、Api 为组合根。
- `UnitTests` 使用 mock 或纯内存对象验证应用服务的业务分支、异常、映射和副作用。
- `IntegrationTests` 使用隔离的 SQLite 数据库和 `WebApplicationFactory` 验证服务组合、认证、数据库协作和模块 API。
- API 测试通过 `ApiModuleTestBase` 复用登录和鉴权流程，每个模块单独声明自己的 endpoint 场景。

新增业务模块时，至少同时创建对应的 `UnitTests/Modules/<Module>` 和 `IntegrationTests/Modules/<Module>` 目录，避免把不同模块继续堆到共享测试文件中。
