function Add-SecretSantaParticipant {
	<#
	.SYNOPSIS
		Add a participant to the Secret Santa participants list.

	.DESCRIPTION
		This function adds a new participant to the existing list of Secret Santa participants.

	.PARAMETER Participant
		The name of the participant to add.

	.PARAMETER ParticipantsFile
		The file containing the current list of participants.
	#>
	param(
		[parameter(Mandatory=$true)]
		[string]$Name,

		[parameter(Mandatory=$true)]
		[string]$ParticipantsFile
	)

	if (-not (Test-Path $ParticipantsFile)) {
		New-Item -ItemType File -Path $ParticipantsFile -Force
	}

	Add-Content -Path $ParticipantsFile -Value $Name
	
}