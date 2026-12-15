$Script:ModulePath = $MyInvocation.MyCommand.Path
$Script:ModuleDirectory = Split-Path -Parent $Script:ModulePath
$ModuleName = Split-Path -Leaf $Script:ModulePath

$mydocuments = [Environment]::GetFolderPath('MyDocuments')
$foldername = "." + $ModuleName
$Script:DataFolder = $mydocuments + "\" + $foldername
if (-not (Test-Path $Script:DataFolder)) {
	New-Item -ItemType Directory -Path $mydocuments -Name $foldername	-force | Out-Null
}


$Script:ArchiveJsonFile = "SecretSantaArchive.json"
if (-not (Test-Path $Script:DataFolder/$Script:ArchiveJsonFile)) {
	New-Item -ItemType File -Path $Script:DataFolder/$Script:ArchiveJsonFile | Out-Null
}

$Script:ParticipantsFile = "SecretSantaParticipants.txt"
if (-not (Test-Path $Script:DataFolder/$Script:ParticipantsFile)) {
	New-Item -ItemType File -Path $Script:DataFolder/$Script:ParticipantsFile | Out-Null
}


$PrivateFunction = Get-ChildItem $Script:ModuleDirectory/Private/ -Filter *.ps1
$PrivateFunction | ForEach-Object {. $_.FullName}

$PublicFunctions = Get-ChildItem $Script:ModuleDirectory/Public/ -Filter *.ps1
$PublicFunctions | ForEach-Object {. $_.FullName}

Export-ModuleMember -Function ($PublicFunctions | ForEach-Object { $_.BaseName })
