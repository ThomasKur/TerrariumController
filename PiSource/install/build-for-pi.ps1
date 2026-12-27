$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$projectPath = 'PiSource/TerrariumController/TerrariumController.csproj'
$packageDirectory = Join-Path $repoRoot 'dist\terrarium-pi'
$publishDirectory = Join-Path $packageDirectory 'app'
$archivePath = Join-Path $repoRoot 'dist\terrarium-pi.zip'
$installDirectory = Join-Path $repoRoot 'PiSource\install'

Push-Location $repoRoot
try {
    dotnet restore $projectPath
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet restore failed with exit code $LASTEXITCODE."
    }

    dotnet build $projectPath --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE."
    }

    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $packageDirectory) -Force
    if (Test-Path -LiteralPath $packageDirectory) {
        Remove-Item -LiteralPath $packageDirectory -Recurse -Force
    }
    if (Test-Path -LiteralPath $archivePath) {
        Remove-Item -LiteralPath $archivePath -Force
    }
    $null = New-Item -ItemType Directory -Path $publishDirectory -Force

    $publishArgs = @(
        'publish',
        $projectPath,
        '--configuration', 'Release',
        '--runtime', 'linux-arm64',
        '--output', $publishDirectory,
        '--self-contained', 'true'
    )

    dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    if (-not (Test-Path -LiteralPath (Join-Path $publishDirectory 'TerrariumController'))) {
        throw 'The self-contained Linux ARM64 application executable was not generated.'
    }

    foreach ($fileName in @('setup.sh', 'camera.sh', 'camera-server.py', 'terrarium.service', 'terrarium-camera.service')) {
        $content = [System.IO.File]::ReadAllText((Join-Path $installDirectory $fileName))
        $content = $content.Replace("`r`n", "`n")
        [System.IO.File]::WriteAllText(
            (Join-Path $packageDirectory $fileName),
            $content,
            [System.Text.UTF8Encoding]::new($false))
    }

    Compress-Archive -Path $packageDirectory -DestinationPath $archivePath -CompressionLevel Optimal
    Write-Host "Pi package folder: $packageDirectory"
    Write-Host "Pi package archive: $archivePath"
}
finally {
    Pop-Location
}