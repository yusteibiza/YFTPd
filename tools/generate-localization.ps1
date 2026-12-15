param(
    [string]$OutputPath = ""
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputPath) {
    $OutputPath = Join-Path $root "src\YFTPd.App\Localization\translations.json"
}

$languageCodes = @("en", "ca", "fr", "it", "pt")

# Textos que no están en XAML pero se muestran desde el código.
$dynamicStrings = @(
    "Activo",
    "Detenido",
    "Con error",
    "Sin actividad",
    "Listo para iniciar.",
    "Desactivado en la configuración.",
    "Servidores detenidos",
    "Detenidos",
    "FTP activo",
    "SFTP activo",
    "FTP detenido",
    "SFTP detenido",
    "Tus archivos están disponibles",
    "Listo para compartir archivos",
    "FTP y SFTP activos",
    "Solo FTP",
    "Solo SFTP",
    "Cambios guardados",
    "Guardado",
    "Servidores en marcha",
    "Servidor FTP escuchando",
    "Servidor SFTP escuchando",
    "Reiniciar ahora",
    "Cerrar",
    "Entendido",
    "Cancelar",
    "Continuar",
    "No se pudo iniciar todo",
    "Error al iniciar",
    "Error al detener",
    "Operación fallida",
    "No se pudo guardar",
    "No se pudo abrir la carpeta",
    "No se pudo mostrar el diálogo",
    "No se pudo mostrar la confirmación",
    "No se pudo copiar al portapapeles",
    "No se pudo abrir el selector de carpetas",
    "No se pudo abrir el selector de archivos",
    "Registro guardado",
    "No se pudo guardar el registro",
    "Idioma actualizado",
    "La interfaz se ha cambiado al idioma seleccionado.",
    "Idioma",
    "Elige el idioma de la interfaz. El cambio se aplica al instante y se guarda para las próximas veces que abras YFTPd.",
    "La ayuda, los botones y los mensajes cambian con el idioma.",
    "Así se verá (claro)",
    "Así se verá (oscuro)",
    "Así se verá (el tema del sistema)",
    "Activo desde las",
    "1 entrada",
    "entradas",
    "Puerto",
    "conectados",
    "YFTPd — Servidor FTP y SFTP",
    "Tema actualizado",
    "Color actualizado",
    "El color se ha aplicado al instante.",
    "Color guardado",
    "Se aplicará al reiniciar YFTPd.",
    "Aplicar color de énfasis",
    "El color se aplicará a todos los controles al reiniciar YFTPd. Si hay servidores en marcha, se detendrán. ¿Quieres reiniciar ahora?",
    "Más tarde",
    "Más recientes primero",
    "Más antiguos primero",
    "Abrir YFTPd",
    "Iniciar servidores",
    "Detener servidores",
    "Reiniciar servidores",
    "Abrir carpeta raíz",
    "Salir",
    "Servidores iniciados",
    "Los servidores están en marcha.",
    "Servidores detenidos",
    "Los servidores se han detenido.",
    "Servidores reiniciados",
    "Los cambios se han aplicado.",
    "YFTPd sigue ejecutándose en la bandeja del sistema.",
    "La opción de bandeja del sistema se ha actualizado.",
    "No hay ningún usuario activo con carpeta raíz.",
    "Automática (predeterminada)",
    "predeterminada",
    "Tarjeta de red guardada",
    "Reinicia los servidores para aplicar la dirección local al modo pasivo FTP.",
    "No se pudo cambiar el color",
    "No se pudo cambiar el tema",
    "Tema aplicado",
    "No se pudo guardar la preferencia.",
    "No se pudo guardar el color",
    "No se pudo guardar el color.",
    "Preferencia guardada",
    "Datos guardados",
    "Contraseña generada",
    "Contraseña copiada",
    "Copiado",
    "Vista previa",
    "La apariencia se ha aplicado a toda la aplicación.",
    "Se está aplicando el nuevo color de énfasis.",
    "El idioma se aplicará al reiniciar la ventana.",
    "Los servidores se iniciarán al abrir YFTPd.",
    "Los servidores no se iniciarán automáticamente.",
    "La cuenta se usará la próxima vez que inicies los servidores.",
    "La nueva cuenta ya está activa.",
    "El servidor FTP ya no acepta conexiones.",
    "El servidor SFTP ya no acepta conexiones.",
    "Las conexiones activas se han cerrado.",
    "Ya puedes conectarte con tu cliente FTP o SFTP.",
    "El servidor FTP se detuvo porque está desactivado.",
    "El servidor SFTP se detuvo porque está desactivado.",
    "El servidor está desactivado.",
    "El puerto ya está en uso.",
    "El puerto de la carpeta raíz no es válido.",
    "Revisa la configuración",
    "Revisa los datos",
    "No se puede iniciar",
    "Carpeta no disponible",
    "No se pudo preparar la carpeta",
    "No se pudo preparar el archivo",
    "Puerto ocupado",
    "FTP desactivado",
    "SFTP desactivado",
    "FTP en marcha",
    "SFTP en marcha",
    "FTP reiniciado",
    "SFTP reiniciado",
    "FTP detenido",
    "SFTP detenido",
    "Servidores reiniciados",
    "No se pudo reiniciar todo",
    "Error al reiniciar",
    "Servidor FTP detenido.",
    "Servidor SFTP detenido.",
    "Servidor FTP iniciado.",
    "Servidor SFTP iniciado.",
    "Nuevo usuario",
    "Revisa los datos y pulsa Guardar usuario.",
    "No se puede eliminar",
    "Debe quedar al menos un usuario activo.",
    "Eliminar usuario",
    "Eliminar",
    "Usuario eliminado",
    "La cuenta se ha eliminado.",
    "Los datos se aplicarán al reiniciar los servidores.",
    "Usuario guardado",
    "No se pudo elegir la carpeta",
    "Pulsa Guardar usuario para aplicarla.",
    "Aplicar cambios",
    "Los usuarios y permisos se aplicarán a los servidores. Si hay conexiones abiertas, se cerrarán. ¿Quieres reiniciarlos ahora?",
    "Los usuarios y permisos ya están activos.",
    "Gestionar usuarios y carpetas",
    "Usuarios y carpetas"
)

$files = Get-ChildItem (Join-Path $root "src\YFTPd.App") -Recurse -Filter *.xaml |
    Where-Object { $_.FullName -notmatch "\\bin\\|\\obj\\" }

$values = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$attributePattern = '(?:Text|Content|Header|PlaceholderText|HelpTitle|HelpText|Title|Description|Message|OnContent|OffContent)="([^"]+)"'

foreach ($file in $files) {
    $text = [System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8)
    foreach ($match in [regex]::Matches($text, $attributePattern)) {
        $value = [System.Net.WebUtility]::HtmlDecode($match.Groups[1].Value).Trim()
        if (-not $value) { continue }
        if ($value.StartsWith("{")) { continue }
        if ($value -match '^[\d\s\.,;:•—–\-+…]+$') { continue }
        if ($value -match '://') { continue }
        if ($value -in @("FTP", "SFTP", "YFTPd", "SSH", "yftpd", "FTP + SFTP")) { continue }
        [void]$values.Add($value)
    }
}

foreach ($value in $dynamicStrings) {
    [void]$values.Add($value)
}

$sources = $values | Sort-Object
Write-Host "Textos a traducir: $($sources.Count)" -ForegroundColor Cyan

function Translate-Batch {
    param(
        [string]$Language,
        [string[]]$Batch
    )

    $joined = $Batch -join "`n"
    $arguments = @(
        "-sS", "--max-time", "60", "-G",
        "https://translate.googleapis.com/translate_a/single",
        "--data-urlencode", "client=gtx",
        "--data-urlencode", "sl=es",
        "--data-urlencode", "tl=$Language",
        "--data-urlencode", "dt=t",
        "--data-urlencode", "q=$joined"
    )

    for ($attempt = 1; $attempt -le 3; $attempt++) {
        $raw = & curl.exe @arguments 2>$null
        if ($LASTEXITCODE -eq 0 -and $raw) {
            try {
                $parsed = $raw | ConvertFrom-Json
                $translated = (($parsed[0] | ForEach-Object { $_[0] }) -join "") -replace "`r", ""
                $lines = $translated -split "`n"
                if ($lines.Count -eq $Batch.Count) {
                    return $lines
                }
            }
            catch {
                # Reintentar.
            }
        }

        Start-Sleep -Milliseconds (500 * $attempt)
    }

    # Fallback: una petición por texto para no perder la traducción completa.
    $result = @()
    foreach ($item in $Batch) {
        $arguments = @(
            "-sS", "--max-time", "60", "-G",
            "https://translate.googleapis.com/translate_a/single",
            "--data-urlencode", "client=gtx",
            "--data-urlencode", "sl=es",
            "--data-urlencode", "tl=$Language",
            "--data-urlencode", "dt=t",
            "--data-urlencode", "q=$item"
        )
        $raw = & curl.exe @arguments 2>$null
        try {
            $parsed = $raw | ConvertFrom-Json
            $translated = (($parsed[0] | ForEach-Object { $_[0] }) -join "").Trim()
            if ($translated) { $result += $translated } else { $result += $item }
        }
        catch {
            $result += $item
        }

        Start-Sleep -Milliseconds 200
    }

    return $result
}

$translations = [ordered]@{}
foreach ($language in $languageCodes) {
    Write-Host "Traduciendo a $language..." -ForegroundColor Cyan
    $map = [ordered]@{}

    $batch = [System.Collections.Generic.List[string]]::new()
    $batchLength = 0

    function Flush-Batch {
        if ($batch.Count -eq 0) { return }
        $translated = @(Translate-Batch -Language $language -Batch $batch.ToArray())
        for ($i = 0; $i -lt $batch.Count; $i++) {
            $map[$batch[$i]] = $translated[$i].Trim()
        }
        $batch.Clear()
        $script:batchLength = 0
        Start-Sleep -Milliseconds 250
    }

    foreach ($source in $sources) {
        if ($batch.Count -ge 10 -or ($batchLength + $source.Length) -gt 3500) {
            Flush-Batch
        }

        $batch.Add($source)
        $batchLength += $source.Length + 1
    }

    Flush-Batch
    $translations[$language] = $map
}

# Correcciones de contexto para etiquetas cortas que un traductor genérico
# interpreta como sustantivos o adjetivos aislados.
$overrides = @{
    "Activo" = @("Active", "Actiu", "Actif", "Attivo", "Ativo")
    "Detenido" = @("Stopped", "Detingut", "Arrêté", "Fermo", "Parado")
    "Detenidos" = @("Stopped", "Detinguts", "Arrêtés", "Fermi", "Parados")
    "Con error" = @("Error", "Amb error", "En erreur", "In errore", "Com erro")
    "Inicio" = @("Home", "Inici", "Accueil", "Home", "Início")
    "Claro" = @("Light", "Clar", "Clair", "Chiaro", "Claro")
    "Oscuro" = @("Dark", "Fosc", "Sombre", "Scuro", "Escuro")
    "Sistema" = @("System", "Sistema", "Système", "Sistema", "Sistema")
    "Iniciar" = @("Start", "Iniciar", "Démarrer", "Avvia", "Iniciar")
    "Detener" = @("Stop", "Aturar", "Arrêter", "Ferma", "Parar")
    "Limpiar" = @("Clear", "Netejar", "Effacer", "Pulisci", "Limpar")
    "Conectados" = @("Connected", "Connectats", "Connectés", "Connessi", "Conectados")
    "Aplicación" = @("Application", "Aplicació", "Application", "Applicazione", "Aplicação")
    "Cómo se guarda" = @("How it is stored", "Com es guarda", "Comment est stocké", "Come viene salvato", "Como é guardado")
    "Clave de host" = @("Host key", "Clau d'amfitrió", "Clé d'hôte", "Chiave host", "Chave do host")
    "Entendido" = @("Got it", "Entesos", "Compris", "Capito", "Entendido")
    "Registro" = @("Logs", "Registre", "Journal", "Registro", "Registro")
    "Así se verá (claro)" = @("Preview (light)", "Així es veurà (clar)", "Aperçu (clair)", "Anteprima (chiara)", "Pré-visualização (claro)")
    "Así se verá (oscuro)" = @("Preview (dark)", "Així es veurà (fosc)", "Aperçu (sombre)", "Anteprima (scura)", "Pré-visualização (escuro)")
    "Así se verá (el tema del sistema)" = @("Preview (system theme)", "Així es veurà (tema del sistema)", "Aperçu (thème système)", "Anteprima (tema di sistema)", "Pré-visualização (tema do sistema)")
    "entradas" = @("entries", "entrades", "entrées", "voci", "entradas")
}

for ($index = 0; $index -lt $languageCodes.Count; $index++) {
    $language = $languageCodes[$index]
    foreach ($key in $overrides.Keys) {
        if ($translations[$language].Contains($key)) {
            $translations[$language][$key] = $overrides[$key][$index]
        }
    }
}

$directory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$json = $translations | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText($OutputPath, $json, [System.Text.UTF8Encoding]::new($false))

Write-Host "Generado $OutputPath" -ForegroundColor Green
