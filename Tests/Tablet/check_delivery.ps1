$ErrorActionPreference = 'Stop'
$modRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Add-Type -Path @((Join-Path $modRoot 'Content/Tablet/Delivery/TabletDeliveryOrderSystem.cs'), (Join-Path $PSScriptRoot 'delivery_probe.cs'))
[DeliveryQueueProbe]::Validate()
'PASS: Order allocation, drone delivery and ownership.'
