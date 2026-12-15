using Microsoft.AspNetCore.Identity;
using ServeSphere.Domain.Entities;

namespace ServeSphere.Application.Authentication;

public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> _passwordHasher = new();

    public string Hash(User user, string password)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrEmpty(password);

        return _passwordHasher.HashPassword(user, password);
    }

    public bool Verify(User user, string password)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrEmpty(password);

        return user.PasswordHash is not null
            && _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password)
                != PasswordVerificationResult.Failed;
    }
}
