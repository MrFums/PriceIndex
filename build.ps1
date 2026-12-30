param(
    [ValidateSet('5.0', '4.1')] [string[]] $Spt = @('5.0', '4.1'),
    [string] $SPTPath = '',
    [switch] $NoInstall
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'PriceIndex\PriceIndex.csproj'
if ($SPTPath -and $Spt.Count -ne 1) { throw '-SPTPath is one SPT folder, so say which version it is with -Spt 5.0 or -Spt 4.1.' }

$folders = @{}
foreach ($v in $Spt) {
    $pathFile = Join-Path $root $(if ($v -eq '5.0') { 'spt-path.txt' } else { 'spt41-path.txt' })
    $folder = $SPTPath
    if (-not $folder -and (Test-Path $pathFile)) { $folder = (Get-Content $pathFile -Raw).Trim() }
    $needs = if ($v -eq '5.0') { 'BepInEx\interop\Assembly-CSharp.dll' } else { 'EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll' }
    if (-not $folder -or -not (Test-Path (Join-Path $folder $needs))) {
        $hint = if ($v -eq '5.0') { ' Start the game once first, so BepInEx can make BepInEx\interop.' } else { '' }
        throw "Point the script at your SPT $v folder: -Spt $v -SPTPath D:\SPT, or put the path in $(Split-Path $pathFile -Leaf).$hint"
    }
    $folders[$v] = $folder
}

$userDotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
$dotnet = if (Test-Path $userDotnet) { $userDotnet } else { 'dotnet' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

foreach ($v in $Spt) {
    & $dotnet build $project -c Release --nologo "-p:Spt=$v" "-p:SPTPath=$($folders[$v])"
    if ($LASTEXITCODE -ne 0) { throw "Build for SPT $v failed." }

    $dll = Join-Path $root "PriceIndex\bin\$v\PriceIndex.dll"
    $version = [Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3)
    $wide = [Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($dll))
    $odd = [Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($dll), 1, (Get-Item $dll).Length - 1)
    if (-not $wide.Contains($version) -and -not $odd.Contains($version)) {
        throw "Version mismatch for SPT ${v}: PriceIndex.csproj says $version, Plugin.cs doesn't."
    }

    $stage = Join-Path $root "dist\$v\PriceIndex-$version$(if ($v -eq '5.0') { '-spt5' })"
    $plugins = Join-Path $stage 'BepInEx\plugins\PriceIndex'
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Force $plugins | Out-Null
    Copy-Item $dll $plugins
    Copy-Item (Join-Path $root 'LICENSE') $plugins

    $zip = "$stage.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    $archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        Get-ChildItem $stage -Recurse -File | ForEach-Object {
            $entry = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry) | Out-Null
        }
    }
    finally {
        $archive.Dispose()
    }
    Write-Host "Packed $zip"
    Write-Host "SHA-256 PriceIndex.dll: $((Get-FileHash $dll -Algorithm SHA256).Hash)"

    if (-not $NoInstall) {
        $dest = Join-Path $folders[$v] 'BepInEx\plugins\PriceIndex'
        New-Item -ItemType Directory -Force $dest | Out-Null
        Copy-Item $dll $dest -Force
        Write-Host "Installed to $dest"
    }
}
