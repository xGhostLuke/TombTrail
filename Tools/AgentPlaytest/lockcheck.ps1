# Exit 0: no lock or stale file removed. Exit 3: a running Unity really holds the project.
# Repo root = two levels above Tools\AgentPlaytest.
$f = Join-Path $PSScriptRoot "..\..\Temp\UnityLockfile"
if (-not (Test-Path $f)) { exit 0 }
try {
    $s = [IO.File]::Open($f, 'Open', 'ReadWrite', 'None'); $s.Close()
    Remove-Item $f -Force
    Write-Output "stale lockfile removed"
    exit 0
} catch { exit 3 }
