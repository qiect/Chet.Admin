# Deployment boundary

当前部署单元是 `apps/admin-api` API、可选的 `apps/admin-api` Worker、前端管理端（`apps/admin-web`）和 Redis。

部署文件只描述运行边界，不保存业务代码和环境密钥。生产环境的连接字符串、JWT 密钥、CORS 来源通过密钥管理系统或环境变量注入。

> 微服务版本（YARP 网关 + 独立服务 + RabbitMQ）位于独立仓库：<https://github.com/qiect/Chet.Admin.Microservices>
