$Script:ModulePath = $MyInvocation.MyCommand.Path
$Script:ModuleDirectory = Split-Path -Parent $Script:ModulePath
$ModuleName = Split-Path -Leaf $Script:ModulePath

$mydocuments = [Environment]::GetFolderPath('MyDocuments')
$foldername = "." + $ModuleName
$Script:DataFolder = $mydocuments + "\" + $foldername
if (-not (Test-Path $Script:DataFolder)) {
	New-Item -ItemType Directory -Path $mydocuments -Name $foldername	-force | Out-Null
}

# This houses participant matchups for Secret Santa, and their historical records of past assignments by year.
$Script:ArchiveJsonFile = "SecretSantaDatabase.json"
if (-not (Test-Path $Script:DataFolder/$Script:ArchiveJsonFile)) {
	New-Item -ItemType File -Path $Script:DataFolder/$Script:ArchiveJsonFile | Out-Null
}

# Load private and public functions from the module directories
$PrivateFunction = Get-ChildItem $Script:ModuleDirectory/Private/ -Filter *.ps1 -Recurse
$PrivateFunction | ForEach-Object {. $_.FullName}

$PublicFunctions = Get-ChildItem $Script:ModuleDirectory/Public/ -Filter *.ps1 -Recurse
$PublicFunctions | ForEach-Object {. $_.FullName}

# Aliases to export from this module
# Set-Alias -Name SantaRecipient -Value Add-SecretSantaParticipant
# Set-Alias -Name SantaBuild -Value Build-SecretSantaEvent

Export-ModuleMember -Function ($PublicFunctions | ForEach-Object { $_.BaseName })
