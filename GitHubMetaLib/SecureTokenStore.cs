using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.Versioning;

namespace GitHubMetaLib;

[SupportedOSPlatform("windows")]
public static class SecureTokenStore
{
    private static readonly string TokenFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GitHubMetaLib",
        "token.dat");

    private static readonly string UserFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GitHubMetaLib",
        "user.dat");

    private static readonly string LegacyWpfTokenFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GitHubMetaWPF",
        "token.dat");

    private static readonly string LegacyConsoleSettingsFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GitHubMetaConsole",
        "appsettings.json");

    public static void SaveToken(string token)
    {
        var normalized = token?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        var directory = Path.GetDirectoryName(TokenFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var raw = Encoding.UTF8.GetBytes(normalized);
        var encrypted = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(TokenFilePath, encrypted);
    }

    /// <summary>Deletes the saved token, including legacy copies that <see cref="LoadToken"/> would otherwise migrate back.</summary>
    public static void DeleteToken()
    {
        foreach (var path in new[] { TokenFilePath, LegacyWpfTokenFilePath, LegacyConsoleSettingsFilePath })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    public static void SaveUser(string user)
    {
        var normalized = user?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(UserFilePath)!);
        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(normalized), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(UserFilePath, encrypted);
    }

    public static string? LoadUser()
    {
        if (!File.Exists(UserFilePath))
        {
            return null;
        }

        try
        {
            var raw = ProtectedData.Unprotect(File.ReadAllBytes(UserFilePath), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(raw);
        }
        catch
        {
            return null;
        }
    }

    public static void DeleteUser()
    {
        if (File.Exists(UserFilePath))
        {
            File.Delete(UserFilePath);
        }
    }

    public static string? LoadToken()
    {
        var token = LoadFromPrimaryStore();
        if (!string.IsNullOrWhiteSpace(token))
        {
            return token;
        }

        return LoadFromLegacyStores();
    }

    private static string? LoadFromPrimaryStore()
    {
        if (!File.Exists(TokenFilePath))
        {
            return null;
        }

        try
        {
            var encrypted = File.ReadAllBytes(TokenFilePath);
            var raw = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(raw);
        }
        catch
        {
            return null;
        }
    }

    private static string? LoadFromLegacyStores()
    {
        try
        {
            if (File.Exists(LegacyWpfTokenFilePath))
            {
                var encrypted = File.ReadAllBytes(LegacyWpfTokenFilePath);
                var raw = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                var token = Encoding.UTF8.GetString(raw);
                if (!string.IsNullOrWhiteSpace(token))
                {
                    SaveToken(token);
                    return token;
                }
            }

            if (File.Exists(LegacyConsoleSettingsFilePath))
            {
                var json = File.ReadAllText(LegacyConsoleSettingsFilePath);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("GitHubTokenProtected", out var protectedToken)
                    && protectedToken.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(protectedToken.GetString()))
                {
                    var encrypted = Convert.FromBase64String(protectedToken.GetString()!);
                    var raw = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                    var token = Encoding.UTF8.GetString(raw);
                    if (!string.IsNullOrWhiteSpace(token))
                    {
                        SaveToken(token);
                        return token;
                    }
                }

                if (root.TryGetProperty("GitHubToken", out var plainToken)
                    && plainToken.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(plainToken.GetString()))
                {
                    var token = plainToken.GetString()!;
                    SaveToken(token);
                    return token;
                }
            }
        }
        catch
        {
            return null;
        }

        return null;
    }
}
