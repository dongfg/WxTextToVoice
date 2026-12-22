$ErrorActionPreference = 'Stop'
$source = 'https://huggingface.co/csukuangfj/vits-melo-tts-zh_en/resolve/a0d5c6a264c0ef92d70d8661d8cc502d79627cd6'
$folder = Join-Path $PSScriptRoot 'Models\Melo'
foreach ($line in Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Models\Melo.sha256')) {
    $hash, $file = $line -split '  ', 2
    $path = Join-Path $folder $file
    if ((Test-Path -LiteralPath $path) -and (Get-FileHash -LiteralPath $path).Hash -eq $hash) { continue }
    New-Item -ItemType Directory -Path (Split-Path $path) -Force | Out-Null
    Write-Host "Downloading MeloTTS: $file"
    $part = "$path.part"
    try {
        curl.exe --fail --location --retry 3 --silent --show-error "$source/$file" --output $part
        if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $part).Hash -ne $hash) {
            throw "Unable to verify $file"
        }
        Move-Item -LiteralPath $part -Destination $path -Force
    }
    finally {
        if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part }
    }
}
Write-Host 'MeloTTS model and dictionaries verified.'
