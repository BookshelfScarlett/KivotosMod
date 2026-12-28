#requires -Version 7.0
$ErrorActionPreference = 'Stop'

Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    dotnet run --project Tests/MikaFinale/MikaFinale.csproj -c Release -- --timeline-only
    if ($LASTEXITCODE) { throw 'Mika EX timeline checks failed.' }

    dotnet run --project Tests/MeteorRain/MeteorRain.csproj -c Release
    if ($LASTEXITCODE) { throw 'Meteor trajectory checks failed.' }

    # Each suite defines its own Terraria stubs. Keep them in separate processes.
    foreach ($suite in 'Shield', 'Tablet') {
        $scripts = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $suite) -Filter 'check_*.ps1' -File
        foreach ($script in $scripts) {
            pwsh -NoProfile -NonInteractive -File $script.FullName
            if ($LASTEXITCODE) { throw "$($script.Name) failed." }
        }
    }
}
finally {
    Pop-Location
}
