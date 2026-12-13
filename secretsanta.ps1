
Clear-Host

[array]$Family = @(
    "Clint",
    "Bernice",
    "David",
    "Jeffrey"
)


[array]$Done = @()

[switch]$flag1 = $true

while($flag1){
    
    $flag1 = $null

    [array]$Output = @()

    foreach ($Giver in $Family){

        [array]$Receivers = @()

        ForEach ($FamilyMember in $family) {

            if($FamilyMember -ne $Giver){

                $flag = $true

                foreach($Member in $Done){
                
                    if($Member -eq $FamilyMember){

                        $flag = $null

                    }
                

                }

                if($flag){$Receivers += $FamilyMember}

            }

        }

        $Recipient = Get-Random $Receivers

        $Done += $Recipient

        if($null -eq $Recipient){$falg1 = $true}

        $Output += [PSCustomObject]@{

            'Giver' = $Giver;
            'Recipient' = $Recipient

        }

    }
}

foreach ($object in $Output){

    $person = $object.Giver
    
    Out-File -InputObject $object -FilePath ".\$person.txt"

}
