<#
.SYNOPSIS
  Read-only drift check between a firmware POI catalog and C# breakpoint names / POI dictionaries in emu-v2.

.DESCRIPTION
  Loads <tree>/build/<target>-points-of-interest.json and scans C# sources for:
    - .AddBreakpoint("<name>", 0x<addr>)
    - [0x<addr>] = "<POI_ID> (...)"   (e.g. Cpu118Board.KnownPointsOfInterest)
  Each reference is classified:
    OK        name equals the POI id or one of its marker names
    ALIAS     a POI exists at the address but the C# name differs (migrate to the POI id)
    ID_DRIFT  a dictionary entry names a POI id that differs from the catalog id at that address
    NO_POI    no POI block covers the address (author one, or accept as a temporary literal)
  Exit code is always 0; this is a report, not a gate.

.EXAMPLE
  # from project root
  pwsh scripts/poi-drift-check.ps1 -Target cpu-118
  pwsh scripts/poi-drift-check.ps1 -Target cpu-118 -OutFile .temp/poi-drift-cpu118.csv
#>
[CmdletBinding()]
param(
    [ValidateSet('cpu-107', 'cpu-118')]
    [string] $Target = 'cpu-118',
    [ValidateSet('firmware-mod', 'firmware-port')]
    [string] $FirmwareTrack = 'firmware-mod',
    [string] $EmulatorRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path,
    [string[]] $ScanPaths,
    [string] $OutFile
)

$ErrorActionPreference = 'Stop'

$tree = if ($FirmwareTrack -eq 'firmware-port') {
    Join-Path $EmulatorRoot "firmware-port/$Target-port"
} else {
    Join-Path $EmulatorRoot "firmware-mod/$Target-mod"
}
$catalogPath = Join-Path $tree "build/$Target-points-of-interest.json"
if (-not (Test-Path $catalogPath)) {
    throw "Catalog not found: $catalogPath. Run 'python tools/pipeline/poi_extractor.py extract $Target' in $tree first."
}

if (-not $ScanPaths) {
    $ScanPaths = @(
        "emu-v2/$Target",
        'emu-v2/common',
        'emu-v2/tooling'
    )
}

$catalog = Get-Content $catalogPath -Raw | ConvertFrom-Json
$byAddr = @{}
foreach ($poi in $catalog.points_of_interest) {
    $addrStr = if ($poi.decompile_address) { $poi.decompile_address } else { $poi.rom_address }
    if (-not $addrStr) { continue }
    $addr = [Convert]::ToUInt32(($addrStr -replace '^0x', ''), 16)
    $names = @($poi.id) + @($poi.markers | Where-Object { $_ } | ForEach-Object { $_.name })
    $byAddr[$addr] = [pscustomobject]@{ Id = $poi.id; Names = $names }
}

$files = foreach ($p in $ScanPaths) {
    $full = Join-Path $EmulatorRoot $p
    if (Test-Path $full) {
        Get-ChildItem $full -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' }
    }
}

$patterns = @(
    @{ Kind = 'AddBreakpoint'; Regex = 'AddBreakpoint\(\s*"(?<name>[^"]+)"\s*,\s*0x(?<addr>[0-9A-Fa-f]+)' },
    @{ Kind = 'PoiDictionary'; Regex = '\[\s*0x(?<addr>[0-9A-Fa-f]+)\s*\]\s*=\s*"(?<name>(CPU107|CPU118)_[A-Z0-9_]+|POI_IF373_[A-Z0-9_]+)' }
)

$rows = foreach ($f in $files) {
    foreach ($pat in $patterns) {
        $hits = Select-String -Path $f.FullName -Pattern $pat.Regex -AllMatches
        foreach ($h in $hits) {
            foreach ($m in $h.Matches) {
                $addr = [Convert]::ToUInt32($m.Groups['addr'].Value, 16)
                $name = $m.Groups['name'].Value
                $poi = $byAddr[$addr]
                $status = if (-not $poi) { 'NO_POI' }
                          elseif ($poi.Names -contains $name) { 'OK' }
                          elseif ($pat.Kind -eq 'PoiDictionary') { 'ID_DRIFT' }
                          else { 'ALIAS' }
                [pscustomobject]@{
                    Status  = $status
                    Address = ('0x{0:X8}' -f $addr)
                    CsName  = $name
                    PoiId   = if ($poi) { $poi.Id } else { '' }
                    Kind    = $pat.Kind
                    Source  = ('{0}:{1}' -f [IO.Path]::GetRelativePath($EmulatorRoot, $f.FullName), $h.LineNumber)
                }
            }
        }
    }
}

$sorted = @($rows | Sort-Object Status, Address, Source)
$summary = $sorted | Group-Object Status | ForEach-Object { '{0}={1}' -f $_.Name, $_.Count }
Write-Host ("[poi-drift-check] target={0} catalog_pois={1} refs={2} {3}" -f $Target, $byAddr.Count, $sorted.Count, ($summary -join ' '))
$sorted | Format-Table -AutoSize | Out-String -Width 240 | Write-Host

if ($OutFile) {
    $outFull = if ([IO.Path]::IsPathRooted($OutFile)) { $OutFile } else { Join-Path $EmulatorRoot $OutFile }
    New-Item -ItemType Directory -Force -Path (Split-Path $outFull) | Out-Null
    $sorted | Export-Csv -NoTypeInformation -Path $outFull
    Write-Host "[poi-drift-check] wrote $outFull"
}
