using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Renci.SshNet;
using YFTPd.Core.Models;
using YFTPd.Core.Services;
using YFTPd.Core.Servers;
using YFTPd.Core.Validation;

var failures = new List<string>();
var passes = 0;
var output = Console.Out;

void Print(string message = "") => output.WriteLine(message);

void Check(bool condition, string description)
{
    if (condition)
    {
        passes++;
        Print("  [OK] " + description);
    }
    else
    {
        failures.Add(description);
        Print("  [FALLO] " + description);
    }
}

static int GetFreePort()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    return ((IPEndPoint)listener.LocalEndpoint).Port;
}

static (int Start, int End) GetFreePortRange(int count)
{
    for (var attempt = 0; attempt < 50; attempt++)
    {
        var start = 40000 + Random.Shared.Next(0, 100) * 100;
        var end = start + count - 1;
        var allFree = true;
        for (var port = start; port <= end; port++)
        {
            if (!NetworkUtilities.IsPortAvailable(port))
            {
                allFree = false;
                break;
            }
        }

        if (allFree)
        {
            return (start, end);
        }
    }

    throw new InvalidOperationException("No se encontró un rango de puertos libre.");
}

var testRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
var configRoot = Path.Combine(testRoot, "config");
var dataRoot = Path.Combine(testRoot, "data");
var hostKeys = Path.Combine(testRoot, "hostkeys");
Directory.CreateDirectory(testRoot);
Directory.CreateDirectory(dataRoot);

var log = new LogService();
var settingsService = new SettingsService(configRoot);
var password = settingsService.Current.Password;

Console.WriteLine("== Filtro de registro SFTP ==");
var filterLog = new LogService();
using (var filterWriter = new SftpConsoleWriter(filterLog))
{
    filterWriter.WriteLine("[STACKTRACE] at System.Net.Sockets...");
    filterWriter.WriteLine("   at System.Net.Sockets.Socket.ReceiveAsync(...)");
    filterWriter.WriteLine("Client connected (Active: 1)");
}

Check(filterLog.Snapshot().Count == 1, "El registro SFTP filtra trazas y conserva eventos útiles.");

Print("== Configuración y protección de contraseña ==");
Check(password.Length >= 8, "Se generó una contraseña inicial.");
Check(settingsService.Current.Username == "yftpd", "El usuario por defecto está presente.");
var storedJson = File.ReadAllText(settingsService.SettingsPath);
Check(!storedJson.Contains(password, StringComparison.Ordinal), "La contraseña no queda en claro en settings.json.");
var reloaded = new SettingsService(configRoot);
Check(reloaded.Current.Password == password, "La contraseña se descifra correctamente al recargar.");

var ftpPort = GetFreePort();
var sftpPort = GetFreePort();
while (sftpPort == ftpPort)
{
    sftpPort = GetFreePort();
}

var passive = GetFreePortRange(12);

var runtime = new RuntimeSettings
{
    RootFolder = dataRoot,
    Username = "tester",
    Password = "SuperSecret123",
    ReadOnly = false,
    FtpEnabled = true,
    FtpPort = ftpPort,
    FtpPassivePortStart = passive.Start,
    FtpPassivePortEnd = passive.End,
    FtpMaxConnections = 10,
    SftpEnabled = true,
    SftpPort = sftpPort,
    SftpMaxConnections = 10,
    SftpIdleTimeoutSeconds = 120,
};

await using var manager = new ServerManager(log, hostKeys);

Print($"== Inicio de servidores (FTP {ftpPort}, SFTP {sftpPort}) ==");
var startResult = await manager.StartEnabledAsync(runtime);
foreach (var error in startResult.Errors)
{
    Print("  Error: " + error);
}

Check(startResult.FtpStarted, "El servidor FTP arrancó.");
Check(startResult.SftpStarted, "El servidor SFTP arrancó.");
Check(manager.FtpStatus.IsRunning, "El estado interno de FTP es 'en ejecución'.");
Check(manager.SftpStatus.IsRunning, "El estado interno de SFTP es 'en ejecución'.");

Print("== FTP: login, subida, descarga, listado y borrado ==");
try
{
    using var ftp = new FtpTestClient("127.0.0.1", ftpPort);
    Check(ftp.ConnectAndLogin("tester", "SuperSecret123"), "Login FTP correcto.");
    Check(ftp.SendCommand("PWD").StartsWith("257"), "PWD responde 257.");

    var content = Encoding.UTF8.GetBytes("Hola desde la prueba de integración de YFTPd.\n");
    Check(ftp.Upload("hola.txt", content), "STOR sube un archivo.");
    var downloaded = ftp.Download("hola.txt");
    Check(downloaded.SequenceEqual(content), "RETR devuelve exactamente el mismo contenido.");
    Check(ftp.List().Contains("hola.txt", StringComparison.OrdinalIgnoreCase), "LIST muestra el archivo subido.");
    Check(ftp.Delete("hola.txt"), "DELE elimina el archivo.");
    ftp.Quit();
}
catch (Exception ex)
{
    failures.Add("Prueba FTP: " + ex.Message);
    Print("  [FALLO] Excepción FTP: " + ex);
}

Print("== SFTP: login, subida, descarga, listado y borrado ==");
try
{
    using var sftp = new SftpClient("127.0.0.1", sftpPort, "tester", "SuperSecret123");
    sftp.Connect();
    Check(sftp.IsConnected, "Conexión SFTP establecida.");
    Check(sftp.ListDirectory("/") is not null, "ListDirectory responde.");

    var content = Encoding.UTF8.GetBytes("Contenido de prueba SFTP.");
    using (var upload = new MemoryStream(content))
    {
        sftp.UploadFile(upload, "/sftp-hola.txt", canOverride: true);
    }

    Check(sftp.ListDirectory("/").Any(e => e.Name == "sftp-hola.txt"), "ListDirectory muestra el archivo subido.");

    using (var download = new MemoryStream())
    {
        sftp.DownloadFile("/sftp-hola.txt", download);
        Check(download.ToArray().SequenceEqual(content), "La descarga SFTP coincide con la subida.");
    }

    sftp.DeleteFile("/sftp-hola.txt");
    Check(!sftp.Exists("/sftp-hola.txt"), "El archivo se eliminó por SFTP.");
    sftp.Disconnect();
}
catch (Exception ex)
{
    failures.Add("Prueba SFTP: " + ex.Message);
    Print("  [FALLO] Excepción SFTP: " + ex);
}

Print("== SFTP: no debe aceptar una clave pública no registrada ==");
try
{
    using var wrongPasswordClient = new SftpClient("127.0.0.1", sftpPort, "tester", "ContraseñaIncorrecta123");
    var wrongPasswordAccepted = false;
    try
    {
        wrongPasswordClient.Connect();
        wrongPasswordAccepted = wrongPasswordClient.IsConnected;
    }
    catch
    {
        wrongPasswordAccepted = false;
    }

    Check(!wrongPasswordAccepted, "SFTP rechaza una contraseña incorrecta.");
}
catch (Exception ex)
{
    failures.Add("Prueba de contraseña incorrecta SFTP: " + ex.Message);
    Print("  [FALLO] Excepción en la prueba de contraseña incorrecta: " + ex);
}

try
{
    using var rsa = RSA.Create(2048);
    var privateKeyPem = rsa.ExportRSAPrivateKeyPem();
    using var keyFile = new PrivateKeyFile(new MemoryStream(Encoding.UTF8.GetBytes(privateKeyPem)));
    using var publicKeyClient = new SftpClient(new ConnectionInfo(
        "127.0.0.1",
        sftpPort,
        "tester",
        new AuthenticationMethod[] { new PrivateKeyAuthenticationMethod("tester", keyFile) }));

    var accepted = false;
    try
    {
        publicKeyClient.Connect();
        accepted = publicKeyClient.IsConnected;
    }
    catch
    {
        accepted = false;
    }

    Check(!accepted, "SFTP rechaza claves públicas que no están registradas.");
}
catch (Exception ex)
{
    failures.Add("Prueba de clave pública SFTP: " + ex.Message);
    Print("  [FALLO] Excepción en la prueba de clave pública: " + ex);
}

Print("== Varios usuarios con carpetas raíz distintas ==");
await manager.StopAllAsync();
var dataRoot2 = Path.Combine(testRoot, "data-otro");
Directory.CreateDirectory(dataRoot2);
var multiRuntime = runtime with
{
    Users = new[]
    {
        new RuntimeUser("tester", "SuperSecret123", dataRoot, false),
        new RuntimeUser("otro", "OtraClave456", dataRoot2, false),
    },
};
var multiStart = await manager.StartEnabledAsync(multiRuntime);
Check(multiStart.Success, "Los servidores arrancan con dos usuarios.");

try
{
    using var ftpTester = new FtpTestClient("127.0.0.1", ftpPort);
    Check(ftpTester.ConnectAndLogin("tester", "SuperSecret123"), "Login FTP del primer usuario.");
    Check(ftpTester.Upload("solo-tester.txt", Encoding.UTF8.GetBytes("tester")), "El primer usuario sube a su carpeta.");
    ftpTester.Quit();

    using var ftpOtro = new FtpTestClient("127.0.0.1", ftpPort);
    Check(ftpOtro.ConnectAndLogin("otro", "OtraClave456"), "Login FTP del segundo usuario.");
    Check(!ftpOtro.List().Contains("solo-tester.txt", StringComparison.OrdinalIgnoreCase), "El segundo usuario no ve la carpeta del primero.");
    Check(ftpOtro.Upload("solo-otro.txt", Encoding.UTF8.GetBytes("otro")), "El segundo usuario sube a su propia carpeta.");
    ftpOtro.Quit();

    Check(File.Exists(Path.Combine(dataRoot, "solo-tester.txt")), "El archivo del primer usuario está en su raíz.");
    Check(File.Exists(Path.Combine(dataRoot2, "solo-otro.txt")), "El archivo del segundo usuario está en su raíz.");
    Check(!File.Exists(Path.Combine(dataRoot, "solo-otro.txt")), "El segundo usuario no escribió en la raíz del primero.");
}
catch (Exception ex)
{
    failures.Add("Varios usuarios FTP: " + ex.Message);
    Print("  [FALLO] Excepción FTP multiusuario: " + ex);
}

try
{
    using var sftpOtro = new SftpClient("127.0.0.1", sftpPort, "otro", "OtraClave456");
    sftpOtro.Connect();
    Check(!sftpOtro.Exists("/solo-tester.txt"), "El segundo usuario SFTP no ve el archivo del primero.");
    using (var upload = new MemoryStream(Encoding.UTF8.GetBytes("otro sfpt")))
    {
        sftpOtro.UploadFile(upload, "/solo-otro-sftp.txt", canOverride: true);
    }

    Check(sftpOtro.Exists("/solo-otro-sftp.txt"), "El segundo usuario SFTP sube a su carpeta.");
    sftpOtro.Disconnect();

    using var sftpTester = new SftpClient("127.0.0.1", sftpPort, "tester", "SuperSecret123");
    sftpTester.Connect();
    Check(!sftpTester.Exists("/solo-otro-sftp.txt"), "El primer usuario SFTP no ve el archivo del segundo.");
    sftpTester.Disconnect();
}
catch (Exception ex)
{
    failures.Add("Varios usuarios SFTP: " + ex.Message);
    Print("  [FALLO] Excepción SFTP multiusuario: " + ex);
}

Print("== Permisos de solo lectura por usuario ==");
await manager.StopAllAsync();
var perUserReadOnly = multiRuntime with
{
    Users = new[]
    {
        new RuntimeUser("tester", "SuperSecret123", dataRoot, false),
        new RuntimeUser("otro", "OtraClave456", dataRoot2, true),
    },
};
var perUserStart = await manager.StartEnabledAsync(perUserReadOnly);
Check(perUserStart.Success, "Los servidores arrancan con permisos distintos por usuario.");

try
{
    using var ftpOtro = new FtpTestClient("127.0.0.1", ftpPort);
    Check(ftpOtro.ConnectAndLogin("otro", "OtraClave456"), "Login FTP del usuario de solo lectura.");
    Check(!ftpOtro.TryUpload("no-permitido.txt", Encoding.UTF8.GetBytes("x")), "FTP aplica solo lectura a ese usuario.");
    ftpOtro.Quit();
    Check(!File.Exists(Path.Combine(dataRoot2, "no-permitido.txt")), "El archivo rechazado no se escribió en su raíz.");
}
catch (Exception ex)
{
    failures.Add("Solo lectura por usuario FTP: " + ex.Message);
    Print("  [FALLO] Excepción FTP de solo lectura por usuario: " + ex);
}

try
{
    using var sftpOtro = new SftpClient("127.0.0.1", sftpPort, "otro", "OtraClave456");
    sftpOtro.Connect();
    var denied = false;
    try
    {
        using var upload = new MemoryStream(Encoding.UTF8.GetBytes("x"));
        sftpOtro.UploadFile(upload, "/no-permitido-sftp.txt", canOverride: true);
    }
    catch
    {
        denied = true;
    }

    Check(denied, "SFTP aplica solo lectura solo a ese usuario.");
    sftpOtro.Disconnect();
}
catch (Exception ex)
{
    failures.Add("Solo lectura por usuario SFTP: " + ex.Message);
    Print("  [FALLO] Excepción SFTP de solo lectura por usuario: " + ex);
}

Print("== Modo de solo lectura ==");
await manager.StopAllAsync();
var readOnlyRuntime = runtime with { ReadOnly = true, FtpPort = ftpPort, SftpPort = sftpPort };
var readOnlyStart = await manager.StartEnabledAsync(readOnlyRuntime);
Check(readOnlyStart.Success, "Los servidores arrancan en modo de solo lectura.");

try
{
    using var ftp = new FtpTestClient("127.0.0.1", ftpPort);
    Check(ftp.ConnectAndLogin("tester", "SuperSecret123"), "Login FTP en solo lectura.");
    var denied = !ftp.TryUpload("no-debe-existir.txt", Encoding.UTF8.GetBytes("x"));
    Check(denied, "FTP rechaza la subida en solo lectura.");
    Check(!File.Exists(Path.Combine(dataRoot, "no-debe-existir.txt")), "El archivo rechazado no existe en disco.");
    ftp.Quit();
}
catch (Exception ex)
{
    failures.Add("Solo lectura FTP: " + ex.Message);
    Print("  [FALLO] Excepción FTP solo lectura: " + ex);
}

try
{
    using var sftp = new SftpClient("127.0.0.1", sftpPort, "tester", "SuperSecret123");
    sftp.Connect();
    var denied = false;
    try
    {
        using var upload = new MemoryStream(Encoding.UTF8.GetBytes("x"));
        sftp.UploadFile(upload, "/no-debe-existir-sftp.txt", canOverride: true);
    }
    catch (Exception)
    {
        denied = true;
    }

    Check(denied, "SFTP rechaza la subida en solo lectura.");
    Check(!File.Exists(Path.Combine(dataRoot, "no-debe-existir-sftp.txt")), "El archivo SFTP rechazado no existe.");
    sftp.Disconnect();
}
catch (Exception ex)
{
    failures.Add("Solo lectura SFTP: " + ex.Message);
    Print("  [FALLO] Excepción SFTP solo lectura: " + ex);
}

await manager.StopAllAsync();
Check(!manager.AnyRunning, "Todos los servidores se detuvieron.");
Check(NetworkUtilities.IsPortAvailable(ftpPort), "El puerto FTP quedó libre.");
Check(NetworkUtilities.IsPortAvailable(sftpPort), "El puerto SFTP quedó libre.");

var logSnapshot = log.Snapshot();
Check(logSnapshot.Any(e => e.Source == "FTP"), "Se capturaron registros FTP.");
Check(logSnapshot.Any(e => e.Source == "SFTP"), "Se capturaron registros SFTP.");

try
{
    Directory.Delete(testRoot, recursive: true);
}
catch
{
    // La limpieza no debe hacer fallar la prueba.
}

Print();
Print($"Resultado: {passes} correctas, {failures.Count} fallidas.");
if (failures.Count > 0)
{
    foreach (var failure in failures)
    {
        Print(" - " + failure);
    }

    return 1;
}

return 0;

internal sealed class FtpTestClient : IDisposable
{
    private readonly TcpClient _control;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly string _host;

    public FtpTestClient(string host, int port)
    {
        _host = host;
        _control = new TcpClient();
        _control.Connect(host, port);
        _control.ReceiveTimeout = 10000;
        var stream = _control.GetStream();
        _reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        _writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
    }

    public bool ConnectAndLogin(string username, string password)
    {
        var greet = ReadResponse();
        if (!greet.StartsWith("220"))
        {
            return false;
        }

        var user = SendCommand("USER " + username);
        if (!user.StartsWith("331") && !user.StartsWith("230"))
        {
            return false;
        }

        if (user.StartsWith("331"))
        {
            var pass = SendCommand("PASS " + password);
            if (!pass.StartsWith("230"))
            {
                return false;
            }
        }

        return true;
    }

    public string SendCommand(string command)
    {
        _writer.WriteLine(command);
        return ReadResponse();
    }

    public bool Upload(string fileName, byte[] content)
    {
        if (!EnterPassive(out var dataClient))
        {
            return false;
        }

        using (dataClient)
        {
            var response = SendCommand("STOR " + fileName);
            if (!response.StartsWith("150") && !response.StartsWith("125"))
            {
                return false;
            }

            var stream = dataClient.GetStream();
            stream.Write(content);
            stream.Flush();
            dataClient.Client.Shutdown(SocketShutdown.Send);
            var final = ReadResponse();
            return final.StartsWith("226") || final.StartsWith("250");
        }
    }

    public bool TryUpload(string fileName, byte[] content)
    {
        try
        {
            if (!EnterPassive(out var dataClient))
            {
                return false;
            }

            using (dataClient)
            {
                var response = SendCommand("STOR " + fileName);
                if (!response.StartsWith("150") && !response.StartsWith("125"))
                {
                    return false;
                }

                var stream = dataClient.GetStream();
                stream.Write(content);
                stream.Flush();
                dataClient.Client.Shutdown(SocketShutdown.Send);
                var final = ReadResponse();
                return final.StartsWith("226") || final.StartsWith("250");
            }
        }
        catch
        {
            return false;
        }
    }

    public byte[] Download(string fileName)
    {
        if (!EnterPassive(out var dataClient))
        {
            throw new InvalidOperationException("No se pudo entrar en modo pasivo.");
        }

        using (dataClient)
        {
            var response = SendCommand("RETR " + fileName);
            if (!response.StartsWith("150") && !response.StartsWith("125"))
            {
                throw new InvalidOperationException("RETR falló: " + response);
            }

            using var memory = new MemoryStream();
            dataClient.GetStream().CopyTo(memory);
            var final = ReadResponse();
            if (!final.StartsWith("226") && !final.StartsWith("250"))
            {
                throw new InvalidOperationException("RETR no terminó correctamente: " + final);
            }

            return memory.ToArray();
        }
    }

    public string List()
    {
        if (!EnterPassive(out var dataClient))
        {
            throw new InvalidOperationException("No se pudo entrar en modo pasivo.");
        }

        using (dataClient)
        {
            var response = SendCommand("LIST");
            if (!response.StartsWith("150") && !response.StartsWith("125"))
            {
                throw new InvalidOperationException("LIST falló: " + response);
            }

            using var reader = new StreamReader(dataClient.GetStream(), Encoding.UTF8);
            var text = reader.ReadToEnd();
            var final = ReadResponse();
            if (!final.StartsWith("226") && !final.StartsWith("250"))
            {
                throw new InvalidOperationException("LIST no terminó correctamente: " + final);
            }

            return text;
        }
    }

    public bool Delete(string fileName) => SendCommand("DELE " + fileName).StartsWith("250");

    public void Quit()
    {
        try
        {
            SendCommand("QUIT");
        }
        catch
        {
            // Ignorado.
        }
    }

    public void Dispose()
    {
        _reader.Dispose();
        _writer.Dispose();
        _control.Dispose();
    }

    private bool EnterPassive(out TcpClient dataClient)
    {
        var response = SendCommand("PASV");
        if (!response.StartsWith("227"))
        {
            dataClient = null!;
            return false;
        }

        var start = response.IndexOf('(');
        var end = response.IndexOf(')');
        if (start < 0 || end < 0)
        {
            dataClient = null!;
            return false;
        }

        var parts = response[(start + 1)..end].Split(',');
        if (parts.Length != 6)
        {
            dataClient = null!;
            return false;
        }

        var port = (int.Parse(parts[4]) << 8) | int.Parse(parts[5]);
        dataClient = new TcpClient();
        dataClient.Connect(_host, port);
        return true;
    }

    private string ReadResponse()
    {
        var first = _reader.ReadLine() ?? throw new IOException("El servidor FTP cerró la conexión.");
        if (first.Length < 4)
        {
            return first;
        }

        var builder = new StringBuilder(first);
        if (first[3] == '-')
        {
            var terminator = first[..3] + " ";
            while (true)
            {
                var line = _reader.ReadLine();
                if (line is null)
                {
                    break;
                }

                builder.Append('\n').Append(line);
                if (line.StartsWith(terminator, StringComparison.Ordinal))
                {
                    break;
                }
            }
        }

        return builder.ToString();
    }
}
