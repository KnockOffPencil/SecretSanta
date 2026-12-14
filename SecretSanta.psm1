$Script:ModulePath = $MyInvocation.MyCommand.Path
$Script:ModuleDirectory = Split-Path -Parent $Script:ModulePath
$Script:ModuleName = Split-Path -Leaf $Script:ModulePath
$Script:DataFolder = "[Environment]::GetFolderPath('MyDocuments')/.$Script:ModuleName"
$Script:ArchiveJsonFile = "SecretSantaArchive.json"
if (-not (Test-Path $Script:DataFolder)) {
	New-Item -ItemType Directory -Path $Script:DataFolder | Out-Null
}

Get-ChildItem $Script:ModuleDirectory/Private/ -Filter *.ps1 | ForEach-Object {
	. $_.FullName
}

$PublicFunctions = Get-ChildItem $Script:ModuleDirectory/Public/ -Filter *.ps1
$PublicFunctions | ForEach-Object {. $_.FullName}

Export-ModuleMember -Function ($PublicFunctions | ForEach-Object { $_.BaseName })
