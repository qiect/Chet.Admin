namespace Chet.Admin.Application.Modules.Identity.Contracts
{
    /// <summary>
    /// 密码服务接口，定义密码哈希、校验与密码策略验证操作
    /// </summary>
    public interface IPasswordService
    {
        /// <summary>
        /// 对密码进行哈希处理，生成不可逆的密码摘要
        /// </summary>
        /// <param name="password">明文密码，不能为空且长度至少为 6 位</param>
        /// <returns>可直接持久化的密码哈希字符串</returns>
        /// <exception cref="ArgumentException">密码为空或长度不足时抛出</exception>
        string Hash(string password);

        /// <summary>
        /// 校验明文密码与已存储的密码哈希是否匹配
        /// </summary>
        /// <param name="password">待校验的明文密码</param>
        /// <param name="hash">已存储的密码哈希</param>
        /// <returns>匹配返回 true；参数为空、哈希格式无效或密码不匹配时返回 false</returns>
        bool Verify(string password, string hash);

        /// <summary>
        /// 按应用配置的密码策略校验密码复杂度，不符合策略时抛出异常
        /// </summary>
        /// <param name="password">待校验的明文密码</param>
        /// <exception cref="Chet.Admin.Application.Common.BadRequestException">密码长度、字符类型等不满足密码策略时抛出</exception>
        void Validate(string password);
    }
}
