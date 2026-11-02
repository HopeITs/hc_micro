param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$service=$app.GetType('MyWorkApplication.Classes.TaskBoardData',$true)
$checks=0
function Check($ok,$message){if(!$ok){throw $message};$script:checks++}
Add-Type -AssemblyName System.Windows.Forms
$formType=$app.GetType('MyWorkApplication.TaskBoard_Form',$true)
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
foreach($mode in @('f','a')){
    $sql=$service.GetMethod('Query').Invoke($null,@($mode))
    Check (!$sql.Contains('limit 1') -and $sql.Contains('MIN(TMP_ID)')) 'Task states must be read once, using first-record semantics for duplicate keys'
    Check ($sql.Contains('mps.Current_State=1')) 'Historical project states must not enter the board'
    Check (($mode -eq 'a') -or $sql.Contains('mps.State_ID IN (1,4,5,7,8)')) 'Funded project state selection must stay unchanged'
    $names=@([regex]::Matches($sql,'AS `([^`]+)`')|ForEach-Object {$_.Groups[1].Value})
    Check ($names.Count -eq $(if($mode -eq 'f'){31}else{17})) 'All existing columns must remain in the same schema'
    Check ($names[0] -eq 'رقم المشروع' -and $names[-1] -eq 'رقم المستفيد') 'Project and person identifiers must retain their column positions'
    Check ($names[15] -eq $(if($mode -eq 'f'){'تاريخ بداية المشروع'}else{'تاريخ التقديم'})) 'Date must stay in column 15 for existing formatting and editing rules'
    $table=New-Object Data.DataTable
    for($i=0;$i -lt $names.Count;$i++){
        $columnType=if($i -eq 15){[datetime]}elseif($i -ge 7 -and $i -lt $names.Count-1){[int]}else{[string]}
        [void]$table.Columns.Add($names[$i],$columnType)
    }
    $row=$table.NewRow()
    for($i=0;$i -lt $names.Count;$i++){
        $row[$i]=if($i -eq 15){[datetime]'2026-11-02'}elseif($i -ge 7 -and $i -lt $names.Count-1){0}else{'Test'}
    }
    $row[0]='20';$row[4]='قيد التنفيذ';$row[$names.Count-1]='101';$row[7]=1
    $table.Rows.Add($row)
    $form=[Activator]::CreateInstance($formType,[object[]]@($null))
    try{
        $load=[Delegate]::CreateDelegate([EventHandler],$form,$formType.GetMethod('ProjectsTasks_Load',$flags));$form.remove_Load($load)
        $closing=[Delegate]::CreateDelegate([Windows.Forms.FormClosingEventHandler],$form,$formType.GetMethod('ProjectsTasks_FormClosing',$flags));$form.remove_FormClosing($closing)
        $form.ShowInTaskbar=$false;$form.StartPosition='Manual';$form.Location=New-Object Drawing.Point(-20000,-20000)
        $formType.GetField('taskType',$flags).SetValue($form,$mode)
        $formType.GetField('MySS',$flags).SetValue($form,[Activator]::CreateInstance($app.GetType('MyWorkApplication.Classes.MySqlComponents')))
        $form.Show();[Windows.Forms.Application]::DoEvents()
        $formType.GetField('user_mode',$flags).SetValue($form,$true)
        $filter=$formType.GetMethod('State_comboBox_SelectedIndexChanged',$flags)
        $filter.Invoke($form,@($null,[EventArgs]::Empty))|Out-Null
        Check ($null -eq $formType.GetField('MP_dataGridView',$flags).GetValue($form).DataSource) 'Filter events before grid binding must safely return'
        $donors=New-Object Data.DataTable;[void]$donors.Columns.Add('ID',[int]);[void]$donors.Columns.Add('Name_abb');[void]$donors.Rows.Add(1,'Donor')
        $types=New-Object Data.DataTable;[void]$types.Columns.Add('ID',[int]);[void]$types.Columns.Add('Name');[void]$types.Rows.Add(1,'Project type')
        $formType.GetMethod('Bind_All_ComboBoxes',$flags).Invoke($form,@($donors.PSObject.BaseObject,$types.PSObject.BaseObject))|Out-Null
        Check ($formType.GetField('user_mode',$flags).GetValue($form)) 'Dropdown initialization must suppress filters and restore the previous mode'
        $formType.GetMethod($(if($mode -eq 'f'){'bind_f_tasks'}else{'bind_a_tasks'}),$flags).Invoke($form,[object[]](,$table.PSObject.BaseObject))|Out-Null
        $filter.Invoke($form,@($null,[EventArgs]::Empty))|Out-Null
        $grid=$formType.GetField('MP_dataGridView',$flags).GetValue($form)
        Check ($grid.Columns.Count -eq $names.Count) 'Rendering must not add or remove task columns'
        Check ($formType.GetField('Counter_textBox',$flags).GetValue($form).Text -eq '1') 'Project count must use loaded data without another database query'
        Check ($grid.Columns[7] -is [Windows.Forms.DataGridViewImageColumn]) 'Existing task checkmark presentation must remain'
        Check ($null -ne $grid.Rows[0].Cells[7].Value -and $table.Rows[0][7] -eq 1) 'Rendering must preserve the underlying editable task state'
    }finally{$form.Close();$form.Dispose()}
}
Write-Output "Task Board: $checks query-contract and rendering checks passed. No database access."
