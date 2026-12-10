using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace GitHubMetaBla.Services;

/// <summary>
/// Encrypts the GitHub sign-in tokens that owners allow to be saved for background refresh (ASP.NET Core Data Protection).
/// </summary>
public sealed class RefreshTokenProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("GitHubMetaBla.BackgroundRefreshToken.v1");

    public string Protect(string token) => _protector.Protect(token);

    /// <summary>The token, or null if it can't be decrypted (for example the server's keys changed).</summary>
    public string? Unprotect(string protectedToken)
    {
        try
        {
            return _protector.Unprotect(protectedToken);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
