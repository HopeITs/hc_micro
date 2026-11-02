param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$type=$app.GetType('MyWorkApplication.Classes.KoboSyncUserMessages',$true)
$checks=0
function Check($ok,$message){if(!$ok){throw $message};$script:checks++}
foreach($pair in @(@('hcsyria_micro','حلب'),@('hcsyria_micro_d','دمشق'),@('hcsyria_micro_h','حمص'),@('hcsyria_micro_l','اللاذقية'),@('hcsyria_micro_w','وادي النصارى'))){
    $message=$type.GetMethod('MissingProject').Invoke($null,@(1234,$pair[0]))
    Check ($message.Contains('1234') -and $message.Contains($pair[1]) -and $message.Contains('غير موجود')) 'Missing-project message must identify the correct project and governorate'
}
$table=New-Object Data.DataTable
[void]$table.Columns.Add('ID');[void]$table.Columns.Add('Kobo_Submission_ID')
[void]$table.Rows.Add('611','901895962')
foreach($errorText in @('Linked visit is manually edited','Invalid Kobo visit date in today.','Missing or invalid project number.','Unknown or missing Kobo monitoring stage: bad','Unexpected SQL failure')){
    $failure=New-Object InvalidOperationException($errorText)
    $message=$type.GetMethod('ImportError').Invoke($null,@($table.Rows[0],$failure.PSObject.BaseObject))
    Check ($message.Contains('611') -and $message.Contains('901895962')) 'Error must include local and Kobo source IDs'
    Check (!$message.Contains($errorText) -and $message -match '[\u0600-\u06ff]') 'Technical errors must have Arabic user guidance'
}
$details=$type.GetMethod('ErrorDetails').Invoke($null,@((1..20 -join [Environment]::NewLine)))
Check ($details.Contains('Error_Message') -and !$details.Contains("`r`n6`r`n")) 'Long error summaries must show a bounded preview with a path to remaining details'
Add-Type -AssemblyName System.Windows.Forms
$formType=$app.GetType('MyWorkApplication.KoboSyncErrors_Form',$true)
$form=[Activator]::CreateInstance($formType)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
try{
    $load=[Delegate]::CreateDelegate([EventHandler],$form,$formType.GetMethod('Form_Load',$flags))
    $form.remove_Load($load)
    $form.ShowInTaskbar=$false;$form.StartPosition='Manual';$form.Location=New-Object Drawing.Point(-20000,-20000)
    $grid=$formType.GetField('grid',$flags).GetValue($form)
    $details=$formType.GetField('details',$flags).GetValue($form)
    $rows=New-Object Data.DataTable
    [void]$rows.Columns.Add('User_Message');[void]$rows.Rows.Add('رقم المشروع 1234 غير موجود في قاعدة بيانات حلب.')
    $grid.DataSource=$rows
    foreach($width in @(750,1000)){
        $form.Width=$width;$form.Show();$form.PerformLayout();[Windows.Forms.Application]::DoEvents()
        $formType.GetMethod('Selection_Changed',$flags).Invoke($form,@($null,[EventArgs]::Empty))|Out-Null
        Check ($details.Text.Contains('1234')) 'Selected error must show its full readable explanation'
        Check ($grid.ReadOnly -and $details.ReadOnly) 'Error viewer must not edit stored records'
        Check ($details.Right -le $form.ClientSize.Width -and $details.Bottom -le $form.ClientSize.Height) 'Details panel must fit narrow and wide windows'
    }
}finally{$form.Dispose()}
Write-Output "Passed $checks sync error message and viewer checks. No database changes."
