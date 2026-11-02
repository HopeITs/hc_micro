param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$type=$app.GetType('MyWorkApplication.Classes.VisitorStatistics',$true)
$table=New-Object Data.DataTable
foreach($name in @('Event_ID','Stage','UserName')){[void]$table.Columns.Add($name)}
[void]$table.Columns.Add('UserID',[int])
[void]$table.Rows.Add('v:1','Opening','A',10)
[void]$table.Rows.Add('v:1','Opening','A',10)
[void]$table.Rows.Add('v:1','Opening','B',20)
[void]$table.Rows.Add('m:1','M4','A',10)
[void]$table.Rows.Add('r:1','M','A',10)
[void]$table.Rows.Add('v:2','Closing',[DBNull]::Value,[DBNull]::Value)
$result=$type.GetMethod('Build').Invoke($null,[object[]](,$table.PSObject.BaseObject))
if($result.Tables[0].Rows.Count -ne 2){throw 'Visitors must not be multiplied by visit joins'}
if($result.Tables[0].Rows[0]['مجموع الزيارات'] -ne 3){throw 'Duplicate visitor assignments must count once per visit'}
if($result.Tables[1].Rows[0]['total visit'] -ne 2 -or $result.Tables[1].Rows[0]['sum op'] -ne 1){throw 'Two visitors on one opening must still be one opening visit'}
if($result.Tables[2].Rows[0]['total mevisit'] -ne 2 -or $result.Tables[2].Rows[0]['sum m4'] -ne 1){throw 'Unnumbered visits must contribute to total, not be guessed as M4'}
$empty=$type.GetMethod('Build').Invoke($null,[object[]](,$table.Clone().PSObject.BaseObject))
if($empty.Tables[0].Rows.Count -ne 0 -or $empty.Tables[2].Rows[0]['total mevisit'] -ne 0){throw 'Empty statistics must return zero totals'}
Add-Type -AssemblyName System.Windows.Forms
$formType=$app.GetType('MyWorkApplication.Visit_Forms.Visits_Statistics',$true)
$form=[Activator]::CreateInstance($formType,[object[]]@($null))
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
try{
    $load=[Delegate]::CreateDelegate([EventHandler],$form,$formType.GetMethod('Visits_Statistics_Load',$flags))
    $form.remove_Load($load)
    $form.ShowInTaskbar=$false;$form.StartPosition='Manual';$form.Location=New-Object Drawing.Point(-20000,-20000)
    $form.Show();[Windows.Forms.Application]::DoEvents()
    $formType.GetMethod('DateFrom_dateTimePicker_ValueChanged',$flags).Invoke($form,@($null,[EventArgs]::Empty))|Out-Null
    if($formType.GetField('statisticsRequest',$flags).GetValue($form) -ne 0){throw 'Initialization events must not start duplicate database requests'}
    $formType.GetMethod('ApplyStatistics',$flags).Invoke($form,[object[]](,$result))|Out-Null
    if($formType.GetField('sumAll_label',$flags).GetValue($form).Text -ne '4'){throw 'Screen must bind all three result sets correctly'}
}finally{$form.Close();$form.Dispose()}
Write-Output 'Visitor statistics: 7 aggregation and form checks passed. No database writes.'
