function Out-SecretSantaMatchup {
	param(
		[parameter(
			Mandatory,
			helpMessage="Enter the matchups array to store."
		)]
		[array]$Matchups,

		[parameter(
			Mandatory,
			helpMessage="Enter the output path for storing matchups."
		)]
		[string]$Outpath,

		[parameter(
			Mandatory,
			helpMessage="Enter the year for the matchups."
		)]
		[int]$Year
	)
	
	# This is the file given to givers, containing their assigned recipients
	foreach ($Matchup in $Matchups) {
		$Giver = $Matchup.Giver
		$Recipient = $Matchup.Recipient
		$Year = $Year
		$Output = "Giver: $Giver, Recipient: $Recipient, Year: $Year"
		Out-File -InputObject $Output -Path "$Script:DataFolder/$Script:ParticipantsFile"
	}
}


