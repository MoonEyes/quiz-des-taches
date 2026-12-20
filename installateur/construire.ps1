# Construit dist\Installer-Quiz-des-taches.exe avec le compilateur C# fourni par Windows (.NET Framework 4).
# Aucun téléchargement : l'archive BepInEx officielle et sa licence sont dans installateur\externe,
# le mod vient de la dernière compilation (src\bin\Release\net6.0\AmongQuiz.dll).
$ErrorActionPreference = "Stop"
$ici = $PSScriptRoot
$racine = Split-Path $ici
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$zip = Join-Path $ici "externe\BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793.zip"
$licence = Join-Path $ici "externe\LICENCE-BepInEx.txt"
$mod = Join-Path $racine "src\bin\Release\net6.0\AmongQuiz.dll"

# Empreinte de l'archive officielle (builds.bepinex.dev, build 793) : on n'embarque rien d'autre.
$attendu = "5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4"
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $attendu) { throw "L'archive BepInEx n'est pas celle attendue." }
foreach ($f in $licence, $mod) { if (-not (Test-Path $f)) { throw "Fichier manquant : $f" } }

$dist = Join-Path $racine "dist"
New-Item -ItemType Directory -Force $dist | Out-Null
$sortie = Join-Path $dist "Installer-Quiz-des-taches.exe"

& $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu "/out:$sortie" `
    /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
    "/resource:$zip,bepinex.zip" "/resource:$licence,LICENCE-BepInEx.txt" "/resource:$mod,AmongQuiz.dll" `
    (Join-Path $ici "Installateur.cs") (Join-Path $ici "MiseAJour.cs")
if ($LASTEXITCODE -ne 0) { throw "La compilation a échoué." }

$taille = [math]::Round((Get-Item $sortie).Length / 1MB, 1)
"Installateur prêt : $sortie ($taille Mo)"
