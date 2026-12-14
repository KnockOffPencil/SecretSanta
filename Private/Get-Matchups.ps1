function Get-Matchups {
	<#
		.SYNOPSIS
		Generates Secret Santa matchups for the given participants.

		DESCRIPTION
		This function takes a list of participants and generates Secret Santa assignments,
		ensuring that no participant is assigned to themselves and that historical matchups
		are considered to avoid repeated pairings.

		.PARAMETER Participants
		The list of participants for Secret Santa.

		.OUTPUTS
		PSCustomObject
		The function returns an array of PSCustomObject, each containing a 'Giver' and 'Recipient' property.
	#>
	#>
	param(
		[parameter(
			Mandatory,
			helpMessage="Enter the members for Secret Santa."
		)]
		[array]$Participants,

		[parameter(
			Mandatory=$false,
			helpMessage="Enter the historical matchups for Secret Santa."
		)]
		[array]$HistoricalMatchups,

		[parameter(
			Mandatory,
			helpMessage="Enter the year for Secret Santa."
		)]
		[int]$Year,

		[parameter(
			Mandatory=$false,
			helpMessage="Enter the spread for Secret Santa. This determines how far back historical matchups are considered."
		)]
		[int]$Spread
	)
	begin{
		[bool]$flag = $false
		[int]$Attempts = 0
		[int]$MaxAttempts = $participants.Count * 10
		$HistoricalMatchups | ForEach-Object {
			# Convert the recipient from Base64 to plain text
			$_ | Add-Member -MemberType NoteProperty -Name 'Recipient' -Value ([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($_.Recipient))) -Force
		}
	}
	process{
		do {
			$Attempts++
			Write-Progress -Activity "Generating Secret Santa Matchups" -Status "Attempt $Attempts of $MaxAttempts" -PercentComplete (($Attempts / $MaxAttempts) * 100)
			[array]$Output = @() # Stores the generated matchups for the current attempt
			[array]$Done = @() #Mark members who have already been assigned as recipients

			foreach ($Giver in $Participants){
				[array]$ReceiversforGiver = @() # Stores potential receivers for the current giver

				ForEach ($Member in $Participants) {

					if (Get-SkipMatch $Giver $Member $Year $Spread $HistoricalMatchups) {continue}

					# Add the current member to the list of potential receivers for the current giver.
					$ReceiversforGiver += $Member

					# If there are no available receivers for the current giver, something is wrong and we need to restart the assignment process.
					if ($ReceiversforGiver.Count -eq 0) {
						Write-Host -f Yellow "No available receivers for $Giver. Consider lowering the spread."
						$output = @()
						$flag = $true
						# empty output array to start over
						break # Exit the recipient loop for the current giver
					}
				}

				# If a Giver managed to not get assigned a recipient, we need to restart the assignment process.
				if($Output.Count -eq 0){break}

				# Select a random recipient from the list of potential receivers for the current giver.
				if($ReceiversforGiver.Count -eq 0){$flag = $true} else {$Recipient = Get-Random $ReceiversforGiver}


				# Remove the selected recipient from the list of potential receivers for the current giver.
				$Done += $Recipient

				$Output += [PSCustomObject]@{
					'Giver' = $Giver;
					'Recipient' = $Recipient;
					'Year' = $Year
				}
			}
			$flag = $true # If you made it here, it means a valid assignment was generated
		} until (
			$flag -or $Attempts -ge $MaxAttempts
		)
	}
	end{
		Write-Progress -Activity "Generating Secret Santa Matchups" -Completed -Status "Completed"
		return $Output
	}

}