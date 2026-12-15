Function Get-SecretSantaMatchups {
	Param(
		[parameter(Mandatory=$false)]
		[ValidateScript({ Test-Path $_ })]
		[string]$ArchiveJsonFile
	)

	if (-not $ArchiveJsonFile) {
		$ArchiveJsonFile = "$script:DataFolder/$Script:ArchiveJsonFile"
	}
	
	$ArchiveJson = Get-Content $ArchiveJsonFile | ConvertFrom-Json

	if($ArchiveJson){
		$ArchiveJson | ForEach-Object {
			# Convert the recipient from Base64 to plain text within array
			$_ | Add-Member -MemberType NoteProperty -Name 'Recipient' -Value ([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($_.Recipient))) -Force
		}
		return $ArchiveJson
	}else{
		return @()
	}
}