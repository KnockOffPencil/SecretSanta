$Cert = Get-ChildItem -Path Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=KnockOffPencil_Development" }
if ($null -eq $Cert) {
    Write-Error "Certificate not found."
    exit 1
}
$ExePath = ".\bin\Release\net11.0-windows\win-x64\publish\SecretSanta.exe"
if (-Not (Test-Path $ExePath)) {
    Write-Error "Executable not found at $ExePath"
    exit 1
}
Set-AuthenticodeSignature -FilePath $ExePath -Certificate $Cert