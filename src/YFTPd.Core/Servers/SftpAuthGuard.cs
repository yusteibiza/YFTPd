using System.Collections.Concurrent;
using System.Reflection;
using FxSsh;
using FxSsh.Services;
using SFTPServer.Services;

namespace YFTPd.Core.Servers;

/// <summary>
/// SFTPServerLib 1.0.2 acepta cualquier clave pública para un usuario existente
/// (no comprueba que la clave esté registrada). YFTPd solo admite contraseña,
/// así que este guardia reemplaza el manejador de autenticación de la librería
/// y deja pasar únicamente usuario + contraseña válidos.
/// </summary>
internal static class SftpAuthGuard
{
    public static void Install(SftpServer server, UserManager userManager)
    {
        var field = typeof(SftpServer).GetField("_sshServer", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(server) is not SshServer sshServer)
        {
            throw new InvalidOperationException(
                "No se pudo activar la protección de autenticación de SFTP. " +
                "La versión de SFTPServerLib no es compatible.");
        }

        var sessions = new ConcurrentDictionary<Session, byte>();

        void AttachToSession(Session session)
        {
            if (!sessions.TryAdd(session, 0))
            {
                return;
            }

            session.ServiceRegistered += (_, service) =>
            {
                if (service is not UserAuthService userAuthService)
                {
                    return;
                }

                var authField = typeof(UserAuthService).GetField(
                    nameof(UserAuthService.UserAuth),
                    BindingFlags.Instance | BindingFlags.NonPublic);

                if (authField is null)
                {
                    throw new InvalidOperationException(
                        "No se pudo proteger la autenticación SFTP: cambió la implementación de FxSsh.");
                }

                authField.SetValue(userAuthService, null);

                userAuthService.UserAuth += (_, args) =>
                {
                    UserAccount? account = null;
                    var passwordOk = userManager.AuthenticatePassword(args.Username, args.Password, out account);
                    args.Result = string.Equals(args.AuthMethod, "password", StringComparison.Ordinal) && passwordOk;
                };
            };
        }

        // La librería se engancha en ConnectionAccepted y ConnectionEstablished;
        // nosotros hacemos lo mismo después para quedar al final de la lista.
        sshServer.ConnectionAccepted += (_, session) => AttachToSession(session);
        sshServer.ConnectionEstablished += (_, session) => AttachToSession(session);
    }
}
