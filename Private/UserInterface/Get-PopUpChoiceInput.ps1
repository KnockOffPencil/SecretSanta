function Get-PopUpChoiceInput ($Prompt, $Title, $Default, $button, $Question) {
	Add-Type -AssemblyName System.Windows.Forms

	$Result = [System.Windows.Forms.MessageBox]::Show(
			"Do you want to continue?",
			"Confirmation",
			"YesNo",
			"Question"
	)

	if ($Result -eq "Yes") {
			Write-Host "Continuing..."
	}
}