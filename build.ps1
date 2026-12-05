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
    # A oficina (onde trabalhamos) e G:\JADE\dev.
    $dests = @(
        "G:\JADE\dev\BepInEx\plugins",
        "C:\Users\User\AppData\Local\Temp\opencode\jade-test\BepInEx\plugins"
    )
    foreach ($dest in $dests) {
        if (Test-Path (Split-Path $dest -Parent)) {
            New-Item -ItemType Directory -Force -Path $dest | Out-Null
            Copy-Item $dll (Join-Path $dest "PackDoTio.dll") -Force
            Write-Host "PackDoTio.dll instalado em $dest"
        }
    }
} else {
    Write-Host "FALHA NA COMPILACAO - DLL antiga removida, nada copiado"
}