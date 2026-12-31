# Deployment boundary

当前部署单元是 `apps/admin-api` API、可选的 `apps/admin-api` Worker、前端管理端和 Redis。随着模块拆分为微服务，在这里按服务维护 Docker、Compose、Kubernetes 和网关配置。

部署文件应只描述运行边界，不保存业务代码和环境密钥。生产环境的连接字符串、JWT 密钥、消息队列地址和 CORS 来源通过密钥管理系统注入。
