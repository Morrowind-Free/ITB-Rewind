param(
    [string]$Configuration = 'Release',
    [string]$Output = 'artifacts'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$dotnet = if ($env:DOTNET) { $env:DOTNET } else { 'dotnet' }
$version = (Get-Content (Join-Path $repo 'VERSION') -Raw).Trim()
$license = Join-Path $repo 'LICENSE'
$readme = Join-Path $repo 'docs/README-portable.txt'
if (-not (Test-Path -LiteralPath $license)) { throw 'missing LICENSE' }
if (-not (Test-Path -LiteralPath $readme)) { throw 'missing docs/README-portable.txt' }

$rids = @('win-x64', 'win-arm64', 'osx-x64', 'osx-arm64', 'linux-x64', 'linux-arm64')
$outDir = Join-Path $repo $Output
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function New-PortableZip {
    param(
        [string]$SourceDir,
        [string]$ZipPath
    )

    Add-Type -AssemblyName System.IO.Compression | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem | Out-Null

    $stream = [System.IO.File]::Open($ZipPath, [System.IO.FileMode]::CreateNew)
    $zip = New-Object System.IO.Compression.ZipArchive($stream, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in Get-ChildItem -LiteralPath $SourceDir -File) {
            $entry = $zip.CreateEntry($file.Name, [System.IO.Compression.CompressionLevel]::Optimal)
            # Unix mode: 0755 for the extensionless binary, 0644 otherwise.
            $mode = if ($file.Name -eq 'rewind') { 0x81ED } else { 0x81A4 }
            $entry.ExternalAttributes = ($mode -shl 16)
            $sourceStream = [System.IO.File]::OpenRead($file.FullName)
            $output = $entry.Open()
            try { $sourceStream.CopyTo($output) } finally { $output.Dispose(); $sourceStream.Dispose() }
        }
    } finally {
        $zip.Dispose()
        $stream.Dispose()
    }

    # .NET on Windows marks entries as MS-DOS; unzip needs Unix to honor the mode.
    $bytes = [System.IO.File]::ReadAllBytes($ZipPath)
    $eocd = -1
    for ($i = $bytes.Length - 22; $i -ge 0; $i--) {
        if ($bytes[$i] -eq 0x50 -and $bytes[$i + 1] -eq 0x4b -and $bytes[$i + 2] -eq 0x05 -and $bytes[$i + 3] -eq 0x06) {
            $eocd = $i
            break
        }
    }
    if ($eocd -lt 0) { throw "invalid zip: $ZipPath" }
    $cdSize = [BitConverter]::ToInt32($bytes, $eocd + 12)
    $cdOff = [BitConverter]::ToInt32($bytes, $eocd + 16)
    $pos = $cdOff
    $end = $cdOff + $cdSize
    while ($pos -lt $end) {
        if ([BitConverter]::ToUInt32($bytes, $pos) -ne 0x02014b50) { throw 'invalid zip central directory' }
        $bytes[$pos + 5] = 3
        $nameLen = [BitConverter]::ToUInt16($bytes, $pos + 28)
        $extraLen = [BitConverter]::ToUInt16($bytes, $pos + 30)
        $commentLen = [BitConverter]::ToUInt16($bytes, $pos + 32)
        $name = [System.Text.Encoding]::UTF8.GetString($bytes, $pos + 46, $nameLen)
        $mode = if ($name -eq 'rewind') { 0x81ED } else { 0x81A4 }
        $attr = [BitConverter]::GetBytes([int]($mode -shl 16))
        [Array]::Copy($attr, 0, $bytes, $pos + 38, 4)
        $pos += 46 + $nameLen + $extraLen + $commentLen
    }
    [System.IO.File]::WriteAllBytes($ZipPath, $bytes)
}

$tmpRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('rewind-pack-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmpRoot | Out-Null
$sums = New-Object System.Collections.Generic.List[string]
try {
    foreach ($rid in $rids) {
        $publishDir = Join-Path $tmpRoot "publish-$rid"
        $stage = Join-Path $tmpRoot "stage-$rid"
        New-Item -ItemType Directory -Force -Path $publishDir, $stage | Out-Null

        & $dotnet publish (Join-Path $repo 'src/Rewind.Desktop/Rewind.Desktop.csproj') `
            -c $Configuration -r $rid --self-contained true -o $publishDir `
            -p:DebugType=embedded --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw "publish failed for $rid" }

        $exeName = if ($rid -like 'win-*') { 'rewind.exe' } else { 'rewind' }
        $exePath = Join-Path $publishDir $exeName
        if (-not (Test-Path -LiteralPath $exePath)) { throw "missing $exeName for $rid" }

        Copy-Item -LiteralPath $exePath -Destination (Join-Path $stage $exeName)
        Copy-Item -LiteralPath $license -Destination (Join-Path $stage 'LICENSE')
        Copy-Item -LiteralPath $readme -Destination (Join-Path $stage 'README-portable.txt')

        $zipName = "rewind-$version-$rid.zip"
        $zip = Join-Path $tmpRoot $zipName
        New-PortableZip -SourceDir $stage -ZipPath $zip

        $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        $sums.Add("$hash  $zipName")
    }

    $sumFile = Join-Path $tmpRoot 'SHA256SUMS.txt'
    $utf8 = New-Object System.Text.UTF8Encoding $false
    [System.IO.File]::WriteAllText($sumFile, (($sums -join "`n") + "`n"), $utf8)
    foreach ($artifact in Get-ChildItem -LiteralPath $tmpRoot -File) {
        Copy-Item -LiteralPath $artifact.FullName -Destination $outDir -Force
    }
    Write-Host "Wrote $($rids.Count) packages to $outDir"
} finally {
    $tempBase = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
    $fullTmp = [System.IO.Path]::GetFullPath($tmpRoot)
    if ($fullTmp.StartsWith($tempBase, [System.StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $fullTmp)) {
        Remove-Item -LiteralPath $fullTmp -Recurse -Force
    }
}
