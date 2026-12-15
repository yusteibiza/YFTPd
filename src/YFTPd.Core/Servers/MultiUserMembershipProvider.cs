using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FubarDev.FtpServer.AccountManagement;
using YFTPd.Core.Models;

namespace YFTPd.Core.Servers;

public static class YFTPdClaimTypes
{
    public const string RootFolder = "urn:yftpd:root-folder";
    public const string ReadOnly = "urn:yftpd:read-only";
    public const string Username = "urn:yftpd:username";
}

/// <summary>
/// Autentica a cualquiera de los usuarios configurados. La carpeta raíz y el
/// permiso de solo lectura viajan en las claims de la sesión para que FTP pueda
/// crear un sistema de archivos distinto para cada cuenta.
/// </summary>
public sealed class MultiUserMembershipProvider : IMembershipProvider
{
    private readonly IReadOnlyList<UserEntry> _users;

    public MultiUserMembershipProvider(IEnumerable<RuntimeUser> users)
    {
        _users = users
            .Where(user => !string.IsNullOrWhiteSpace(user.Username))
            .Select(user => new UserEntry(
                user.Username,
                SHA256.HashData(Encoding.UTF8.GetBytes(user.Password ?? string.Empty)),
                user.RootFolder,
                user.ReadOnly))
            .ToArray();
    }

    public Task<MemberValidationResult> ValidateUserAsync(string username, string password)
    {
        var passwordHash = SHA256.HashData(Encoding.UTF8.GetBytes(password ?? string.Empty));
        UserEntry? match = null;

        foreach (var user in _users)
        {
            // Se comparan todos para que el tiempo no dependa de qué usuario existe.
            var sameName = string.Equals(username, user.Username, StringComparison.OrdinalIgnoreCase);
            var samePassword = CryptographicOperations.FixedTimeEquals(passwordHash, user.PasswordHash);
            if (sameName && samePassword && match is null)
            {
                match = user;
            }
        }

        if (match is null)
        {
            return Task.FromResult(new MemberValidationResult(MemberValidationStatus.InvalidLogin));
        }

        var identity = new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.Name, match.Username),
                new Claim(YFTPdClaimTypes.Username, match.Username),
                new Claim(YFTPdClaimTypes.RootFolder, match.RootFolder),
                new Claim(YFTPdClaimTypes.ReadOnly, match.ReadOnly ? "1" : "0"),
            },
            authenticationType: "YFTPd");

        return Task.FromResult(new MemberValidationResult(
            MemberValidationStatus.AuthenticatedUser,
            new ClaimsPrincipal(identity)));
    }

    private sealed record UserEntry(
        string Username,
        byte[] PasswordHash,
        string RootFolder,
        bool ReadOnly);
}
