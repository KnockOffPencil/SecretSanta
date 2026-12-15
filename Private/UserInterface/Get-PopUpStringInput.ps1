function Get-PopUpStringInput ($Prompt, $Title, $Default) {
	Add-Type -AssemblyName Microsoft.VisualBasic

	$Output = [Microsoft.VisualBasic.Interaction]::InputBox(
			$Prompt,
			$Title,
			$Default
	)

	return $Output
}