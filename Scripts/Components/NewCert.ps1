$Cert = New-SelfSignedCertificate `
    -Type CodeSigningCert `
    -Subject "CN=KnockOffPencil_Development" `
    -FriendlyName "KnockOffPencil Local Code Signing" `
    -CertStoreLocation "Cert:\CurrentUser\My" `
    -HashAlgorithm SHA256 `
    -KeyAlgorithm RSA `
    -KeyLength 3072 `
    -KeyExportPolicy NonExportable `
    -NotAfter (Get-Date).AddYears(2)
$Cert | Format-List Subject, Thumbprint, NotAfter, HasPrivateKey