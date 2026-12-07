# Builds the files people download from GitHub Releases into artifacts\release:
#
#   GamerControlPanel-Setup-v<version>.exe     Recommended (about 2 MB). Double-click to install.
#                                              Installs the .NET 10 Desktop Runtime from Microsoft
#                                              only if the PC does not have it yet.
#   GamerControlPanel-v<version>-portable.exe  No install (0.5 MB). Needs the .NET 10 Desktop
#                                              Runtime; if it is missing, Windows shows a link.
#
# A fully self-contained exe would be about 125 MB (the whole .NET + WPF runtime is inside, and
# WPF cannot be trimmed), so it is not built.
#
# Needs: .NET 10 SDK and Inno Setup 6 (winget install JRSoftware.InnoSetup).
# Usage (from the repository folder):
#   powershell -ExecutionPolicy Bypass -File tools\publish.ps1
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\artifacts\release')
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'src\GamerControlPanel.App\GamerControlPanel.App.csproj'
$installerScript = Join-Path $root 'installer\GamerControlPanel.iss'
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = $props.Project.PropertyGroup.Version
$work = Join-Path $root 'artifacts\publish'

function Find-InnoSetupCompiler {
    $candidates = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )
    $found = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $found) {
        throw 'Inno Setup 6 was not found. Install it with: winget install JRSoftware.InnoSetup'
    }
    return $found
}

$iscc = Find-InnoSetupCompiler
Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force $Output -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $Output | Out-Null

Write-Host "Building v$version..."
$appDir = Join-Path $work 'app'
& dotnet publish $project -c Release -r win-x64 --no-self-contained -o $appDir `
    -p:PublishSingleFile=true -p:DebugType=none --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit code $LASTEXITCODE)." }
$appExe = Join-Path $appDir 'GamerControlPanel.exe'

Copy-Item $appExe (Join-Path $Output "GamerControlPanel-v$version-portable.exe")

Write-Host 'Building the installer...'
# Compiled into a temporary folder first, with a few retries: antivirus software sometimes locks
# the new setup file while Inno Setup is still writing its resources.
$setupDir = Join-Path ([IO.Path]::GetTempPath()) ("gcp-setup-" + [Guid]::NewGuid().ToString('N'))
$built = $false
for ($attempt = 1; $attempt -le 4 -and -not $built; $attempt++) {
    & $iscc /Qp "/DAppVersion=$version" "/DSourceExe=$appExe" "/O$setupDir" $installerScript
    if ($LASTEXITCODE -eq 0) {
        $built = $true
    }
    else {
        Write-Host "Inno Setup attempt $attempt failed (exit code $LASTEXITCODE); retrying..."
        Start-Sleep -Seconds (3 * $attempt)
    }
}
if (-not $built) { throw 'Inno Setup failed. If this keeps happening, exclude the temp folder from antivirus scanning.' }
Copy-Item (Join-Path $setupDir '*.exe') $Output -Force
Remove-Item -Recurse -Force $setupDir

Remove-Item -Recurse -Force $work

Write-Host ''
Write-Host "Release files in $((Resolve-Path $Output).Path)"
foreach ($file in Get-ChildItem $Output -File) {
    $hash = (Get-FileHash $file.FullName -Algorithm SHA256).Hash
    Write-Host ("  {0,-42} {1,6:N1} MB  SHA256 {2}" -f $file.Name, ($file.Length / 1MB), $hash)
}
