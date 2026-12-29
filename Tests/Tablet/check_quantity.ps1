$ErrorActionPreference = 'Stop'
$modRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Add-Type -Path @((Join-Path $modRoot 'Content/Tablet/TabletUiSystem.Quantity.cs'), (Join-Path $PSScriptRoot 'quantity_probe.cs'))
[KivotosMod.Content.Tablet.TabletUiSystem]::ValidateQuantity()
'PASS: Tablet quantity input and keyboard focus.'
