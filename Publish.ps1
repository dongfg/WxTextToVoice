param(
    [ValidatePattern('^[0-9]{2}\.(0[1-9]|1[0-2])\.[1-9][0-9]*$')]
    [string] $Version = (& (Join-Path $PSScriptRoot 'Get-ReleaseVersion.ps1'))
)

$ErrorActionPreference = 'Stop'
$dotnet = Join-Path $env:LOCALAPPDATA 'TextToMic\sdk\dotnet.exe'
if ($env:GITHUB_ACTIONS -or !(Test-Path -LiteralPath $dotnet)) { $dotnet = 'dotnet' }

$project = Join-Path $PSScriptRoot 'TextToMic.csproj'
$destination = Join-Path $PSScriptRoot "bin\releases\$Version"
New-Item -ItemType Directory -Path $destination -Force | Out-Null
# Use numeric assembly components but retain the zero-padded month in ProductVersion.
$numeric = ([version]$Version).ToString(3)
$options = @('publish', $project, '-c', 'Release', '-r', 'win-x64',
    "-p:Version=$numeric", "-p:InformationalVersion=$Version",
    '-p:IncludeSourceRevisionInInformationalVersion=false', '-p:DebugType=None')

foreach ($flavor in 'self-contained', 'framework-dependent') {
    $bundled = $flavor -eq 'self-contained'
    # Never reuse a publish directory. Leftover runtime DLLs would break the smaller package.
    $staging = Join-Path $destination ([Guid]::NewGuid().ToString('N'))
    $out = Join-Path $staging 'app'
    $zip = "TextToMic-$Version-win-x64-$flavor.zip"
    New-Item -ItemType Directory -Path $out | Out-Null
    try {
        & $dotnet @options --self-contained $bundled.ToString().ToLowerInvariant() -o $out
        if ($LASTEXITCODE -ne 0) { throw "Publish failed for $flavor" }
        foreach ($item in 'TextToMic.exe','WinRT.Runtime.dll') {
            if (!(Test-Path -LiteralPath (Join-Path $out $item))) { throw "Missing $item" }
        }
        $app = Get-Item -LiteralPath (Join-Path $out 'TextToMic.exe')
        if ($app.VersionInfo.ProductVersion -ne $Version) { throw 'Incorrect product version' }
        foreach ($dll in 'coreclr.dll','hostfxr.dll','PresentationFramework.dll') {
            if ((Test-Path -LiteralPath (Join-Path $out $dll)) -ne $bundled) { throw "Unexpected runtime layout: $dll" }
        }
        $config = Get-Content -LiteralPath (Join-Path $out 'TextToMic.runtimeconfig.json') -Raw | ConvertFrom-Json
        if (!$bundled -and 'Microsoft.WindowsDesktop.App' -notin $config.runtimeOptions.frameworks.name) {
            throw 'Windows Desktop Runtime reference missing'
        }
        $unexpected = Get-ChildItem -LiteralPath $out -Recurse -Filter '*.resources.dll' |
            Where-Object { $_.Directory.Name -ne 'zh-Hans' }
        if ($unexpected) { throw "Unexpected satellite resource: $($unexpected[0].FullName)" }
        if ($bundled -and !(Test-Path -LiteralPath (Join-Path $out 'zh-Hans\PresentationFramework.resources.dll'))) {
            throw 'Simplified Chinese resources missing'
        }
        if (!$bundled) {
            Set-Content -LiteralPath (Join-Path $out 'Download .NET Desktop Runtime 10 x64.url') -Encoding ascii -Value @(
                '[InternetShortcut]', 'URL=https://dotnet.microsoft.com/download/dotnet/10.0'
            )
        }
        $archive = Join-Path $staging $zip
        $compression = if ([IO.Compression.CompressionLevel]::SmallestSize -ne $null) {
            [IO.Compression.CompressionLevel]::SmallestSize
        } else {
            [IO.Compression.CompressionLevel]::Optimal
        }
        [IO.Compression.ZipFile]::CreateFromDirectory($out, $archive, $compression, $false)
        Move-Item -LiteralPath $archive -Destination (Join-Path $destination $zip) -Force
        Write-Host "Created $zip"
    }
    finally {
        $resolved = (Resolve-Path -LiteralPath $staging).Path
        if ((Split-Path -Parent $resolved) -eq (Resolve-Path -LiteralPath $destination).Path -and
            (Split-Path -Leaf $resolved) -match '^[a-f0-9]{32}$') {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
