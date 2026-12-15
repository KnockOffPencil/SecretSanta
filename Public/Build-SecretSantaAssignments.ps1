function Build-SecretSantaAssignments {
	<#
	SYNOPSIS
		Build Secret Santa assignments for the given participants.

	DESCRIPTION
		This function generates Secret Santa matchups for the specified participants, taking into account historical matchups to avoid repeating the same pairings. The results are saved to individual files and an archive file for future reference.

		#>
	[CmdletBinding(
		SupportsShouldProcess=$true
	)]
	
	Param(
		[parameter(
			Mandatory,
			helpMessage="Enter the family members for Secret Santa. Also stored locally in the participants file at in Documents/SecretSanta/Participants.txt",
			ValueFromPipeline=$true,
			ValueFromPipelineByPropertyName=$true,
			Position=0
		)]
		[string[]]$Participants,

		[parameter(
			mandatory=$false,
			helpMessage="Enter the year for Secret Santa. Necessary for historical logging to help same person not getting the same person again.",
			position=1
		)]
		[int]$Year,

		[parameter(
			Mandatory,
			helpMessage="Archive file for Secret Santa assignments. This file will store the historical matchups so participants don't repeatedly get the same person."
		)]
		[string]$ArchiveJsonFile,

		[parameter(
			mandatory=$false,
			helpMessage="Enter the output directory for Secret Santa files."
		)]
		[string]$Outpath,
		[parameter(
			mandatory=$false,
			helpMessage="Enter the spread for Secret Santa. This determines how far back historical matchups are considered."
		)]
		[int]$Spread = 1

	)

	#Region --- Default Values ---
	if (-not $Participants) {
		$Participants = Get-Content $Script:DataFolder/$Script:ParticipantsFile
	}	
	if (-not $Year) {
		$Year = (Get-Date -uformat "%Y")
	}
	if (-not $ArchiveJsonFile) {
		$ArchiveJsonFile = "$Script:DataFolder/Secret_Santa_Matchups.json"
	}
	if (-not $Outpath) {
		$Outpath = $Script:DataFolder/$year
	}
	#EndRegion Default Values


	$HistoricalMatchups = Get-SecretSantaMatchup -ArchiveJsonFile $ArchiveJsonFile

	$Output = Set-SecretSantaMatchup `
		-Participants $Participants `
		-Year $Year `
		-Spread $Spread `
		-HistoricalMatchups $HistoricalMatchups

	if($Output.Count -eq 0){throw "Failed to generate Secret Santa matchups. Consider adjusting the spread or checking the participants list."}

	# Generate individual assignment files for each participant
	foreach ($object in $Output){
		$person = $object.Giver
		Out-File -InputObject $object -FilePath "$Outpath\$person.txt"
	}

	# Save the generated matchups to the archive file for historical reference.
	Save-SecretSantaMatchup -Matchups $Output -Outpath $Outpath -Year $Year

	Invoke-Item -Path $Outpath
}