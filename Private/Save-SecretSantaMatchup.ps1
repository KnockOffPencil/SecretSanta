function Save-SecretSantaMatchup {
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
	
	foreach ($Matchup in $Matchups) {
		$Giver = $Matchup.Giver
		$Recipient = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($Matchup.Recipient))
		$Year = $Year
		$Output = "Giver: $Giver, Recipient: $Recipient, Year: $Year"
		Out-File -InputObject $Output -FilePath "$Outpath\$Giver.txt" -Append
	}
	
}


