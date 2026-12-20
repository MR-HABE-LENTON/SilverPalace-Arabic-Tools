param(
    [string]$Version = "1.0.1.16-ar.1",
    [string]$GameVersion = "1.0.1.16",
    [string]$Win64Dir = "C:\Games\SilverPalaceLauncherGlobal\Silver Palace\SilverPalace\Binaries\Win64",
    [string]$Repo = "MR-HABE-LENTON/SilverPalace-Arabic-Tools"
)

$ErrorActionPreference = "Stop"
$dll = Join-Path $Win64Dir "xinput1_4.dll"
$pak = Join-Path $Win64Dir "pakchunk99999-ViMod-WindowsClient_99_P.pak"

if (!(Test-Path $dll)) { throw "Missing $dll" }
if (!(Test-Path $pak)) { throw "Missing $pak" }

$dllHash = (Get-FileHash $dll -Algorithm SHA256).Hash.ToLower()
$pakHash = (Get-FileHash $pak -Algorithm SHA256).Hash.ToLower()
$tag = "v$Version"

Write-Host "DLL SHA-256: $dllHash"
Write-Host "PAK SHA-256: $pakHash"

$manifestPath = Join-Path $PSScriptRoot "..\manifest.json"
$manifest = Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$manifest.generated_at_utc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
$manifest.translation.version = $Version
$manifest.translation.game_version = $GameVersion
foreach ($f in $manifest.translation.files) {
    if ($f.name -eq "xinput1_4.dll") {
        $f.sha256 = $dllHash
        $f.url = "https://github.com/$Repo/releases/download/$tag/xinput1_4.dll"
    }
    if ($f.name -eq "pakchunk99999-ViMod-WindowsClient_99_P.pak") {
        $f.sha256 = $pakHash
        $f.url = "https://github.com/$Repo/releases/download/$tag/pakchunk99999-ViMod-WindowsClient_99_P.pak"
    }
}
$manifest | ConvertTo-Json -Depth 10 | Set-Content $manifestPath -Encoding UTF8

gh release create $tag $dll $pak --repo $Repo --title "تعريب Silver Palace ($Version)" --notes "تحديث التعريب العربي الكامل لإصدار اللعبة $GameVersion مع خط الأندلس المكبّر (+12%)."
Write-Host "Published release $tag successfully!"
