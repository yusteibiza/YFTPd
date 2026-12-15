param(
    [Parameter(Mandatory = $true)]
    [string]$InnoSetupDir
)

$ErrorActionPreference = "Stop"

$mt = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter mt.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $mt) {
    throw "No se encontró mt.exe (Windows SDK) para modificar el manifiesto."
}

foreach ($name in @("SetupLdr.e32", "SetupLdr.e64")) {
    $loader = Join-Path $InnoSetupDir $name
    if (-not (Test-Path $loader)) {
        continue
    }

    $backup = "$loader.yftpd-original"
    if (-not (Test-Path $backup)) {
        Copy-Item $loader $backup -Force
    }

    $manifest = "$loader.manifest.tmp"
    & $mt -nologo "-inputresource:$loader;#1" "-out:$manifest"
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudo extraer el manifiesto de $name (código $LASTEXITCODE)."
    }

    try {
        $content = [IO.File]::ReadAllText($manifest)
        if ($content -match 'level="requireAdministrator"') {
            continue
        }

        if ($content -notmatch 'level="asInvoker"') {
            throw "El manifiesto de $name no contiene asInvoker ni requireAdministrator."
        }

        $content = $content.Replace('level="asInvoker"', 'level="requireAdministrator"')
        [IO.File]::WriteAllText($manifest, $content, [Text.UTF8Encoding]::new($false))

        & $mt -nologo -manifest $manifest "-outputresource:$loader;#1"
        if ($LASTEXITCODE -ne 0) {
            throw "No se pudo incrustar el manifiesto de administrador en $name (código $LASTEXITCODE)."
        }
    }
    finally {
        Remove-Item $manifest -Force -ErrorAction SilentlyContinue
    }
}
