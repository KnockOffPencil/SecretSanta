$PublicFunctions = Get-ChildItem Public -Filter *.ps1 | ForEach-Object { $_.BaseName } 

New-ModuleManifest `
	-Path SecretSanta.psd1 `
	-RootModule SecretSanta.psm1 `
	-FunctionsToExport $PublicFunctions `
	-AliasesToExport 'santa' `
	-Description 'Secret Santa module' `
	-Author "KnockOffPencil" `
	-Copyright "(c) 2026 KnockOffPencil - All Rights Reserved" `
	-ModuleVersion '1.0.0' `
	-Tag 'SecretSanta' `
	-DefaultCommandPrefix 'SecretSanta' `
	# -AliasesToExport 'SantaRecipient','SantaBuild'
	-LicenseUri 'https://github.com/KnockOffPencil/SecretSanta/blob/main/LICENSE' `
	-ProjectUri 'https://github.com/KnockOffPencil/SecretSanta' `
	-ReleaseNotes 'https://github.com/KnockOffPencil/SecretSanta/blob/main/RELEASE_NOTES.md' `
	-IconUri '' `
	-RequireLicenseAcceptance $false `
	-Description 'Secret Santa module. Generates and manages Secret Santa assignments for participants. Avoids repeating historical matchups.' `
	-Guid 'ee11d821-cbea-4f65-a69f-5157f5b32e6f'
	