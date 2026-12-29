$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Add-Type -Path @((Join-Path $root 'Content/Tablet/TabletCheckoutService.cs'), (Join-Path $PSScriptRoot 'checkout_probe.cs'))
[CheckoutProbe]::Validate()
'PASS: locked products and oversized orders rejected before charging. Boundary and stackable orders accepted.'
