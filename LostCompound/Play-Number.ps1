function New-PlayNumber {
    param([string]$Folder, [string]$Extension)

    [IO.Directory]::CreateDirectory($Folder) | Out-Null
    $number = 0
    foreach ($entry in Get-ChildItem -LiteralPath $Folder) {
        if ($entry.Extension -eq $Extension -and $entry.BaseName -match '^\d+$') {
            $number = [Math]::Max($number, [int]$entry.BaseName)
        }
    }
    # Reserve the name before launching the game, including concurrent launches.
    while ($true) {
        $number++
        $name = '{0:D3}' -f $number
        $path = Join-Path $Folder ($name + $Extension)
        try {
            if ($Extension) {
                [IO.File]::Open($path, [IO.FileMode]::CreateNew).Dispose()
                return $path
            }
            New-Item -Path $path -ItemType Directory -ErrorAction Stop | Out-Null
            return $name
        }
        catch {
            if (-not (Test-Path -LiteralPath $path)) { throw }
        }
    }
}
