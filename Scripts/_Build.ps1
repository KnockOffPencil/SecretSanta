param (
  [validateSet("Debug", "Release")]
  [parameter(
    Mandatory=$true,
    helpMessage="Specify the build configuration: Debug or Release."
  )]
  [string]$Configuration = "Debug",

  [parameter(
    Mandatory=$true,
    helpMessage="Specify the certificate subject name for signing the executable."
  )]
  [string]$CertName = "KnockOffPencil_Development"
)

#Region Functions
function Build-SecretSanta (
  [string]$Configuration = "Debug"
) {
  Write-Host "Building SecretSanta project..."
  dotnet publish .\SecretSanta.csproj `
    -c $Configuration `
    -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true
}

function Sign-SecretSanta (
  [string]$CertName = $CertName,
  [string]$ExePath = ".\bin\$Configuration\net11.0-windows\win-x64\publish\SecretSanta.exe"
) {
  $Cert = Get-ChildItem -Path Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=$CertName" },
  Write-Host "Signing SecretSanta executable..."
  if ($null -eq $Cert) {
      Write-Error "Certificate not found."
      exit 1
  }
  if (-Not (Test-Path $ExePath)) {
      Write-Error "Executable not found at $ExePath"
      exit 1
  }
  Set-AuthenticodeSignature -FilePath $ExePath -Certificate $Cert
}
#EndRegion Functions

#Region Main
Build-SecretSanta $Configuration
if ($Configuration -eq "Release") {
  Sign-SecretSanta
}
#EndRegion Main