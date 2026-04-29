namespace ClickEntrega.Services
{
    public interface IPasswordHasherService
    {
        string Hash(string plainPassword);
        bool Verify(string plainPassword, string passwordHash);
        bool NeedsRehash(string passwordHash);
    }

    public class PasswordHasherService : IPasswordHasherService
    {
        public string Hash(string plainPassword)
        {
            return BCrypt.Net.BCrypt.HashPassword(plainPassword);
        }

        public bool Verify(string plainPassword, string passwordHash)
        {
            if (string.IsNullOrWhiteSpace(passwordHash))
            {
                return false;
            }

            if (!passwordHash.StartsWith("$2", StringComparison.Ordinal))
            {
                return plainPassword == passwordHash;
            }

            return BCrypt.Net.BCrypt.Verify(plainPassword, passwordHash);
        }

        public bool NeedsRehash(string passwordHash)
        {
            return !passwordHash.StartsWith("$2", StringComparison.Ordinal);
        }
    }
}
