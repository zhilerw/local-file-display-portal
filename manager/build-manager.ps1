param(
  [string]$OutputPath = (Join-Path (Split-Path -Parent $PSScriptRoot) "Local File Display Portal Manager.exe")
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$sourcePaths = @(
  (Join-Path $PSScriptRoot "PortalController.cs"),
  (Join-Path $PSScriptRoot "FilePortalManager.Wpf.cs")
)
$iconPath = Join-Path $PSScriptRoot "assets\portal-manager.ico"
$manifestPath = Join-Path $PSScriptRoot "app.manifest"
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$compiler = Join-Path $framework "csc.exe"

if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
  throw "The .NET Framework C# compiler was not found: $compiler"
}
foreach ($sourcePath in $sourcePaths) {
  if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
    throw "The manager source file was not found: $sourcePath"
  }
}
if (-not (Test-Path -LiteralPath $iconPath -PathType Leaf)) {
  throw "The application icon was not found: $iconPath"
}
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
  throw "The application manifest was not found: $manifestPath"
}

$temporarySources = @()
try {
  foreach ($sourcePath in $sourcePaths) {
    $temporarySource = Join-Path ([IO.Path]::GetTempPath()) (([IO.Path]::GetFileNameWithoutExtension($sourcePath)) + "." + [Guid]::NewGuid().ToString("N") + ".cs")
    $source = [IO.File]::ReadAllText($sourcePath)
    [IO.File]::WriteAllText($temporarySource, $source, (New-Object Text.UTF8Encoding($true)))
    $temporarySources += $temporarySource
  }

  $arguments = @(
    "/nologo",
    "/target:winexe",
    "/langversion:5",
    "/platform:anycpu",
    "/optimize+",
    "/debug-",
    "/win32icon:$iconPath",
    "/win32manifest:$manifestPath",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:$framework\System.Xaml.dll",
    "/reference:$framework\WPF\WindowsBase.dll",
    "/reference:$framework\WPF\PresentationCore.dll",
    "/reference:$framework\WPF\PresentationFramework.dll",
    "/out:$OutputPath"
  ) + $temporarySources

  & $compiler $arguments
  if ($LASTEXITCODE -ne 0) {
    throw "Manager compilation failed with exit code $LASTEXITCODE"
  }
}
finally {
  foreach ($temporarySource in $temporarySources) {
    if (Test-Path -LiteralPath $temporarySource) {
      Remove-Item -LiteralPath $temporarySource -Force
    }
  }
}

Write-Host "Generated: $OutputPath"
Write-Host "Project root: $projectRoot"
