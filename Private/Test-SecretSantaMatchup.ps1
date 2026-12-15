function Test-SecretSantaMatchup ($Giver, $Member, $Year, $Spread, $HistoricalMatchups){
	<#
	.SYNOPSIS
		Tests if a given Secret Santa matchup has occurred within the specified historical spread.

	.DESCRIPTION
		This function checks the historical matchups to determine if the specified giver has previously been assigned the specified recipient within the given year and spread.
	#>
	return $HistoricalMatchups | Where-Object {
		($_.Giver -eq $Giver -and $_.Recipient -eq $Member) -and
		(
			$_.Year -lt [int]$Year -and 
			$_.Year -ge ([int]$Year - [int]$Spread)
		)
	}
}