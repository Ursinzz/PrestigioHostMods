# Instalador do PrestigioHostMods
# Move as versoes antigas para um backup e copia a versao nova para o Among Us.
$ErrorActionPreference = "Stop"
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$origem = Join-Path $aqui "BepInEx\plugins\PrestigioHostMod"

if (-not (Test-Path $origem)) {
    Write-Host "NAO ACHEI a pasta BepInEx\plugins\PrestigioHostMod ao lado deste instalador." -ForegroundColor Red
    Write-Host "Coloque INSTALAR.bat e InstalarPrestigio.ps1 DENTRO da pasta que voce extraiu do GitHub (a que tem a pasta BepInEx)."
    exit 1
}

function Testar-Jogo($p) { return ($p -and (Test-Path (Join-Path $p "Among Us.exe"))) }

function Achar-Jogo {
    $cands = New-Object System.Collections.ArrayList
    [void]$cands.Add("C:\Program Files (x86)\Steam\steamapps\common\Among Us")
    [void]$cands.Add("C:\Program Files\Steam\steamapps\common\Among Us")
    try {
        $steam = (Get-ItemProperty "HKCU:\Software\Valve\Steam").SteamPath
        if ($steam) {
            $steam = $steam -replace "/", "\"
            [void]$cands.Add((Join-Path $steam "steamapps\common\Among Us"))
            $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
            if (Test-Path $vdf) {
                foreach ($linha in Get-Content $vdf) {
                    if ($linha -match '"path"\s+"([^"]+)"') {
                        $lib = $Matches[1] -replace "\\\\", "\"
                        [void]$cands.Add((Join-Path $lib "steamapps\common\Among Us"))
                    }
                }
            }
        }
    } catch { }
    foreach ($c in $cands) { if (Testar-Jogo $c) { return $c } }
    return $null
}

$jogo = Achar-Jogo
if (-not $jogo) {
    Write-Host "Nao achei o Among Us sozinho. Escolha a pasta onde fica o Among Us.exe..." -ForegroundColor Yellow
    Add-Type -AssemblyName System.Windows.Forms
    $d = New-Object System.Windows.Forms.FolderBrowserDialog
    $d.Description = "Escolha a pasta do Among Us (a que tem o Among Us.exe)"
    if ($d.ShowDialog() -eq "OK" -and (Testar-Jogo $d.SelectedPath)) { $jogo = $d.SelectedPath }
}
if (-not $jogo) { Write-Host "Pasta do Among Us nao encontrada. Nada foi alterado." -ForegroundColor Red; exit 1 }
Write-Host "Among Us encontrado em: $jogo"

$plugins = Join-Path $jogo "BepInEx\plugins"
if (-not (Test-Path (Join-Path $jogo "BepInEx"))) {
    Write-Host "O BepInEx NAO esta instalado nessa pasta. Instale o BepInEx antes. Nada foi alterado." -ForegroundColor Red
    exit 1
}
New-Item -ItemType Directory -Force -Path $plugins | Out-Null

# 1) Backup das versoes antigas (nada e apagado, so movido)
$backup = Join-Path $jogo ("BepInEx\_backup_prestigio\" + (Get-Date -Format "yyyyMMdd_HHmmss"))
New-Item -ItemType Directory -Force -Path $backup | Out-Null
$movidos = 0

foreach ($nome in @("PacoteDeMods", "PrestigioHostMod", "PrestigioHostMods")) {
    $p = Join-Path $plugins $nome
    if (Test-Path $p) { Move-Item $p (Join-Path $backup $nome); $movidos++; Write-Host "Movi a pasta antiga: $nome" }
}

Get-ChildItem $plugins -Recurse -Filter *.dll -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -like "PrestigioHostMod*" -or $_.Name -like "MenuMods*" -or $_.Name -like "PrimeiroAVotarMorre*" } |
    ForEach-Object {
        Move-Item $_.FullName (Join-Path $backup $_.Name) -Force
        $movidos++
        Write-Host ("Movi a DLL antiga: " + $_.Name)
    }

# 2) Copia a versao nova
Copy-Item $origem $plugins -Recurse -Force
Write-Host ""
Write-Host "PRONTO! Versao nova instalada em: $plugins\PrestigioHostMod" -ForegroundColor Green
Write-Host "Arquivos antigos movidos para backup: $movidos (pasta $backup)"
Write-Host "Abra o Among Us, crie uma sala e procure o botao MODS no lobby."
