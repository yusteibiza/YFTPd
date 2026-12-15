param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $ExePath)) {
    throw "No existe el instalador: $ExePath"
}

$mt = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter mt.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $mt) {
    throw "No se encontró mt.exe (Windows SDK) para modificar el manifiesto."
}

$manifest = "$ExePath.manifest.tmp"

& $mt -nologo "-inputresource:$ExePath;#1" "-out:$manifest"
if ($LASTEXITCODE -ne 0) {
    throw "No se pudo extraer el manifiesto del instalador (código $LASTEXITCODE)."
}

try {
    $content = [IO.File]::ReadAllText($manifest)
    if ($content -notmatch 'level="asInvoker"') {
        if ($content -match 'level="requireAdministrator"') {
            return
        }
        throw "El manifiesto no contiene asInvoker ni requireAdministrator."
    }

    $content = $content.Replace('level="asInvoker"', 'level="requireAdministrator"')
    [IO.File]::WriteAllText($manifest, $content, [Text.UTF8Encoding]::new($false))

    & $mt -nologo -manifest $manifest "-outputresource:$ExePath;#1"
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudo incrustar el manifiesto de administrador (código $LASTEXITCODE)."
    }
}
finally {
    Remove-Item $manifest -Force -ErrorAction SilentlyContinue
}
