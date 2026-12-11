using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FubarDev.FtpServer.AccountManagement;

namespace YFTPd.Core.Servers;

/// <summary>
/// Una única cuenta compartida para FTP y SFTP. La contraseña se compara en tiempo constante.
/// </summary>
public sealed class SharedAccountMembershipProvider : IMembershipProvider
{
    private readonly string _username;
    private readonly byte[] _passwordHash;

    public SharedAccountMembershipProvider(string username, string password)
    {
        _username = username;
        _passwordHash = SHA256.HashData(Encoding.UTF8.GetBytes(password));
    }

    public Task<MemberValidationResult> ValidateUserAsync(string username, string password)
    {
        var userMatches = string.Equals(username, _username, StringComparison.OrdinalIgnoreCase);
        var passwordHash = SHA256.HashData(Encoding.UTF8.GetBytes(password ?? string.Empty));
        var passwordMatches = CryptographicOperations.FixedTimeEquals(passwordHash, _passwordHash);

        if (!userMatches || !passwordMatches)
        {
            return Task.FromResult(new MemberValidationResult(MemberValidationStatus.InvalidLogin));
        }

        var identity = new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Name, _username) },
            authenticationType: "YFTPd");

        return Task.FromResult(new MemberValidationResult(
            MemberValidationStatus.AuthenticatedUser,
            new ClaimsPrincipal(identity)));
    }
}
