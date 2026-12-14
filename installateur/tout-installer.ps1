# Après un clone : installe tout ce qu'il faut, compile le mod, l'installe dans le jeu et construit l'installateur.
# Lancé par Installer.bat (double-clic). Chaque étape est sautée si elle est déjà faite.
param([string]$GameDir)
$ErrorActionPreference = "Stop"
$ici = $PSScriptRoot
$racine = Split-Path $ici

function Etape($texte) { Write-Host "`n== $texte" -ForegroundColor Cyan }

# 1. Le jeu : dossier donné, sinon chaque bibliothèque Steam (comme Installateur.cs).
Etape "Recherche d'Among Us"
if (-not $GameDir) {
    $steam = (Get-ItemProperty HKCU:\Software\Valve\Steam -ErrorAction SilentlyContinue).SteamPath
    if (-not $steam) { $steam = "C:\Program Files (x86)\Steam" }
    $biblios = @($steam)
    $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
    if (Test-Path $vdf) { $biblios += [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"') | % { $_.Groups[1].Value -replace '\\\\', '\' } }
    $GameDir = $biblios | % { Join-Path $_ "steamapps\common\Among Us" } | ? { Test-Path (Join-Path $_ "Among Us.exe") } | Select -First 1
}
if (-not $GameDir -or -not (Test-Path (Join-Path $GameDir "Among Us.exe"))) {
    throw "Among Us introuvable. Relance avec : Installer.bat ""D:\chemin\vers\Among Us"""
}
"Jeu : $GameDir"
if (Get-Process "Among Us" -ErrorAction SilentlyContinue) { throw "Ferme Among Us, puis relance." }

# 2. L'archive BepInEx officielle (non versionnée), vérifiée par son empreinte.
Etape "BepInEx"
$zip = Join-Path $ici "externe\BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793.zip"
$attendu = "5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4"
if (-not (Test-Path $zip) -or (Get-FileHash $zip -Algorithm SHA256).Hash -ne $attendu) {
    "Téléchargement depuis builds.bepinex.dev..."
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest "https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip" -OutFile $zip -UseBasicParsing
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $attendu) { Remove-Item $zip; throw "L'archive BepInEx téléchargée n'est pas celle attendue." }
}
"Archive OK"

# 3. Le SDK .NET (le runtime seul ne compile pas).
Etape "SDK .NET"
$dotnet = "$env:ProgramFiles\dotnet\dotnet.exe"
if (-not ((Test-Path $dotnet) -and (& $dotnet --list-sdks))) {
    "Installation du SDK .NET 8 avec winget..."
    winget install --id Microsoft.DotNet.SDK.8 -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity
    if (-not ((Test-Path $dotnet) -and (& $dotnet --list-sdks))) { throw "Le SDK .NET 8 ne s'est pas installé. Installe-le depuis https://dotnet.microsoft.com/download" }
}
"SDK OK"

# 4. BepInEx dans le jeu.
if (-not (Test-Path (Join-Path $GameDir "BepInEx\core"))) {
    "Pose de BepInEx dans le jeu..."
    Expand-Archive $zip -DestinationPath $GameDir -Force
}

# 5. Premier lancement : BepInEx génère BepInEx\interop, contre lequel le mod se compile.
$interop = Join-Path $GameDir "BepInEx\interop\Assembly-CSharp.dll"
if (-not (Test-Path $interop)) {
    Etape "Premier lancement du jeu (1 à 2 minutes, ne le ferme pas)"
    Start-Process "steam://rungameid/945360"
    $fin = (Get-Date).AddMinutes(10)
    while (-not (Test-Path $interop)) {
        if ((Get-Date) -gt $fin) { throw "BepInEx n'a pas fini en 10 minutes. Regarde $GameDir\BepInEx\LogOutput.log" }
        Start-Sleep 3
    }
    Start-Sleep 5
    Get-Process "Among Us" -ErrorAction SilentlyContinue | Stop-Process
    "Fichiers générés, jeu refermé."
}

# 6. Le mod (le .csproj le copie dans BepInEx\plugins), puis l'installateur.
Etape "Compilation du mod"
& $dotnet build (Join-Path $racine "src\AmongQuiz.csproj") -c Release "-p:GameDir=$GameDir" -nologo -v:q
if ($LASTEXITCODE -ne 0) { throw "La compilation du mod a échoué." }

Etape "Construction de l'installateur"
& (Join-Path $ici "construire.ps1")

Write-Host "`nTerminé ! Lance Among Us depuis Steam." -ForegroundColor Green
