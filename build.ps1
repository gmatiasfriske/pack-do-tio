$dotnet = "C:\Users\User\AppData\Local\Temp\opencode\dotnet-sdk6\dotnet.exe"
$proj = "G:\JADE\mods\pack-do-tio\src\PackDoTio.csproj"
$dll = "G:\JADE\mods\pack-do-tio\src\bin\Release\net6.0\PackDoTio.dll"

# Apagar DLL antiga ANTES de compilar, para que um build com erro
# nao deixe uma DLL velha ser copiada achando que e a nova.
Remove-Item $dll -Force -ErrorAction SilentlyContinue

& $dotnet build $proj -c Release
$ok = $LASTEXITCODE -eq 0 -and (Test-Path $dll)

if ($ok) {
    # ATENCAO: NUNCA instalar em G:\JADE\Project Jade (pasta do jogo limpo, sem mod, do usuario).
    # A oficina e G:\JADE\Project Jade-Dev. O launcher oficial pode gerenciar
    # o jogo em game-<id>\vX.Y; lemos o installed.json para achar o exe atual.
    $gameDir = "G:\JADE\Project Jade-Dev"
    $installedPath = "G:\JADE\Project Jade-Dev\installed.json"
    if (Test-Path $installedPath) {
        try {
            $installed = Get-Content $installedPath -Raw | ConvertFrom-Json
            if ($installed.Executable) { $gameDir = Split-Path $installed.Executable -Parent }
        } catch { }
    }
    $dests = @(
        (Join-Path $gameDir "BepInEx\plugins"),
        "C:\Users\User\AppData\Local\Temp\opencode\jade-test\BepInEx\plugins"
    )
    foreach ($dest in $dests) {
        if (Test-Path (Split-Path $dest -Parent)) {
            New-Item -ItemType Directory -Force -Path $dest | Out-Null
            Copy-Item $dll (Join-Path $dest "PackDoTio.dll") -Force
            $game = Split-Path (Split-Path $dest -Parent) -Parent
            $config = Join-Path $game "BepInEx\config"
            New-Item -ItemType Directory -Force -Path $config | Out-Null
            $cfgDir = Join-Path $config "pack-do-tio"
            New-Item -ItemType Directory -Force -Path $cfgDir | Out-Null
            $cfgSrc = Join-Path $PSScriptRoot "config.json"
            if (Test-Path $cfgSrc) { Copy-Item $cfgSrc (Join-Path $cfgDir "config.json") -Force }
            $zoomSrc = Join-Path $PSScriptRoot "zoom.txt"
            if (Test-Path $zoomSrc) { Copy-Item $zoomSrc (Join-Path $cfgDir "zoom.txt") -Force }
            $versao = "3.1"
            $fv = (Get-Item $dll).VersionInfo.FileVersion
            if ($fv) {
                $partes = $fv.Split('.')
                if ($partes.Length -ge 2) { $versao = "$($partes[0]).$($partes[1])" }
            }
            Set-Content -Path (Join-Path $config "pack-do-tio-version.txt") -Value $versao -Encoding ASCII
            Write-Host "PackDoTio.dll instalado em $dest"
        }
    }
} else {
    Write-Host "FALHA NA COMPILACAO - DLL antiga removida, nada copiado"
}