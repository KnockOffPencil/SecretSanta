Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

# Create window
$Form = New-Object System.Windows.Forms.Form
$Form.Text = "My PowerShell GUI"
$Form.Size = New-Object System.Drawing.Size(350,200)
$Form.StartPosition = "CenterScreen"

# Create label
$Label = New-Object System.Windows.Forms.Label
$Label.Text = "Enter your name:"
$Label.Location = New-Object System.Drawing.Point(20,20)
$Label.AutoSize = $true
$Form.Controls.Add($Label)

# Create textbox
$TextBox = New-Object System.Windows.Forms.TextBox
$TextBox.Location = New-Object System.Drawing.Point(20,50)
$TextBox.Width = 280
$Form.Controls.Add($TextBox)

# Create button
$Button = New-Object System.Windows.Forms.Button
$Button.Text = "Submit"
$Button.Location = New-Object System.Drawing.Point(20,90)

$Button.Add_Click({
    Write-Host "Entered: $($TextBox.Text)"
    $Form.Close()
})

$Form.Controls.Add($Button)

# Display window
[void]$Form.ShowDialog()
