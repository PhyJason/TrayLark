# Run after build.cmd and tests\test.cmd. Package only explicit release files.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$exe = Get-Item -LiteralPath '.\build\TrayLark.exe'
if ($exe.VersionInfo.ProductName -ne 'TrayLark' -or $exe.VersionInfo.FileVersion -ne '1.4.0.0') {
    throw 'Unexpected app product or version.'
}
$base = 'TrayLark-1.4.0-windows-x64'
$stage = Join-Path $PWD ('build\packages\' + [guid]::NewGuid().ToString('N') + '\' + $base)
$docs = Join-Path $stage 'docs'
New-Item -ItemType Directory -Path $docs -Force | Out-Null
New-Item -ItemType Directory -Path 'dist' -Force | Out-Null
Copy-Item -LiteralPath $exe.FullName, 'README.md', 'LICENSE', 'CHANGELOG.md' -Destination $stage
Copy-Item -LiteralPath 'docs\traylark.svg','docs\overview.svg' -Destination $docs
foreach ($name in @('preview','settings','guide')) {
    $png = Join-Path $docs ($name + '.png')
    $p = Start-Process -FilePath $exe.FullName -ArgumentList @('--poster',('"{0}"' -f $png)) -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath $png) -or (Get-Item $png).Length -lt 4096) {
        if (Test-Path -LiteralPath ($png + '.error')) { Get-Content ($png + '.error') }
        throw "Cannot render $name"
    }
}
$zip = Join-Path $PWD ('dist\' + $base + '.zip')
Compress-Archive -LiteralPath $stage -DestinationPath $zip -CompressionLevel Optimal -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$check = [System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    $files = @($check.Entries | Where-Object { $_.Name -ne '' })
    if ($files.Count -ne 9 -or @($files | Where-Object { $_.Name -eq 'TrayLark.exe' }).Count -ne 1) {
        throw 'Unexpected release contents.'
    }
} finally { $check.Dispose() }
$digest = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$hashLine = $digest + '  ' + $base + '.zip'
Set-Content -LiteralPath 'dist\SHA256SUMS.txt' -Value $hashLine -Encoding ASCII
Write-Output $hashLine
