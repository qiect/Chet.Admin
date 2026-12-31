namespace Chet.Admin.Application.Modules.Identity.Contracts
{
    public interface IPasswordService
    {
        string Hash(string password);
        bool Verify(string password, string hash);
        void Validate(string password);
    }
}
