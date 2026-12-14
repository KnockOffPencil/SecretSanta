function Get-SkipMatch ($Giver, $Member, $Year, $Spread, $HistoricalMatchups){
	return $HistoricalMatchups | Where-Object {
		($_.Giver -eq $Giver -and $_.Recipient -eq $Member) -and
		(
			$_.Year -lt $Year -and 
			$_.Year -ge $Year.addYears(-$Spread)
		)
	}
}