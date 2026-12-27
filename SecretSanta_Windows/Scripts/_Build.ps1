<#
.SYNOPSIS
Build and optionally sign the SecretSanta project executable.

.example
.\Scripts\_Build.ps1 -Configuration Debug

This is defaulting to the Debug configuration if no configuration is specified.

.EXAMPLE
.\Scripts\_Build.ps1 -Configuration Release

Run this to build release version and sign the executable.

.EXAMPLE
.\Scripts\_Build.ps1 -Configuration Release -CertName "KnockOffPencil_Development"

Run this to build release version and sign the executable with the specified certificate.

#>
param (
  [validateSet("Debug", "Release")]
  [parameter(
    helpMessage="Specify the build configuration: Debug or Release."
  )]
  [string]$Configuration = "Debug",

  [parameter(
    helpMessage="Specify the certificate subject name for signing the executable."
  )]
  [string]$CertName = "KnockOffPencil_Development"
)


#Region Functions
function Build-SecretSanta (
  [string]$Configuration = "Debug"
) {
  Write-Host "Building SecretSanta project..."
  $null = dotnet publish .\SecretSanta.csproj `
    -c $Configuration `
    -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true
	return ".\bin\$Configuration\net11.0-windows\win-x64\publish\SecretSanta.exe"		
}

function Sign-SecretSanta (
  [string]$CertName = $CertName,
  [string]$ExePath
) {
  $Cert = Get-ChildItem -Path Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=$CertName" }
  Write-Host "Signing SecretSanta executable..."
  if ($null -eq $Cert) {
      Write-Error "Certificate not found."
      exit 1
  }
  if (-Not (Test-Path $ExePath)) {
      Write-Error "Executable not found at $ExePath"
      exit 2
  }
  Set-AuthenticodeSignature -FilePath $ExePath -Certificate $Cert
}
#EndRegion Functions

#Region Main
$ExePath = Build-SecretSanta $Configuration
$Folder = Split-Path $ExePath
if ($Configuration -eq "Release") {
  Sign-SecretSanta $CertName $ExePath
}
Invoke-Item $Folder
#EndRegion Main
