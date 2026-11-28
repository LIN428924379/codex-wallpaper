$ErrorActionPreference = 'Stop'

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The Windows 64-bit .NET Framework compiler was not found.'
}

$versionSource = Join-Path $PSScriptRoot 'AppInfo.cs'
$versionMatch = [regex]::Match((Get-Content -LiteralPath $versionSource -Raw -Encoding UTF8), 'Version\s*=\s*"([^"]+)"')
if (-not $versionMatch.Success) {
    throw "Cannot read the version number from $versionSource."
}
$version = $versionMatch.Groups[1].Value

$output = Join-Path $PSScriptRoot "CodexWallpaper-v$version.exe"
$options = @(
    '/nologo'
    '/codepage:65001'
    '/target:winexe'
    '/platform:x64'
    '/optimize+'
    '/warnaserror+'
    "/out:$output"
    "/win32manifest:$(Join-Path $PSScriptRoot 'app.manifest')"
    "/win32icon:$(Join-Path $PSScriptRoot 'app.ico')"
    "/resource:$(Join-Path $PSScriptRoot 'WallpaperTheme.xaml'),WallpaperTheme.xaml"
    "/resource:$(Join-Path $PSScriptRoot 'app-icon.png'),app-icon.png"
    "/resource:$(Join-Path $PSScriptRoot 'WallpaperView.xaml'),WallpaperView.xaml"
    "/resource:$(Join-Path $PSScriptRoot 'WallpaperWorkshop.xaml'),WallpaperWorkshop.xaml"
    "/reference:$(Join-Path $wpf 'WindowsBase.dll')"
    "/reference:$(Join-Path $wpf 'PresentationCore.dll')"
    "/reference:$(Join-Path $wpf 'PresentationFramework.dll')"
    '/reference:System.Xaml.dll'
    '/reference:System.Web.Extensions.dll'
    '/reference:System.Windows.Forms.dll'
    '/reference:System.Drawing.dll'
    (Join-Path $PSScriptRoot 'AppInfo.cs')
    (Join-Path $PSScriptRoot 'NativeWindows.cs')
    (Join-Path $PSScriptRoot 'CodexProbe.cs')
    (Join-Path $PSScriptRoot 'WallpaperSource.cs')
    (Join-Path $PSScriptRoot 'WallpaperSettings.cs')
    (Join-Path $PSScriptRoot 'CodexAppearance.cs')
    (Join-Path $PSScriptRoot 'BackdropShade.cs')
    (Join-Path $PSScriptRoot 'MediaBrightness.cs')
    (Join-Path $PSScriptRoot 'WallpaperUi.cs')
    (Join-Path $PSScriptRoot 'WallpaperApp.cs')
)
& $compiler @options
if ($LASTEXITCODE -ne 0) {
    throw "Build failed ($LASTEXITCODE)."
}
Write-Output $output
