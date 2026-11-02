param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$type=$app.GetType('MyWorkApplication.Classes.KoboVisitCompletion',$true)
$checks=0
function Check($ok,$message){if(!$ok){throw $message};$script:checks++}
$occurrence=$type.GetMethod('Occurrence')
$dates=[datetime[]]@('2026-01-01','2027-01-01')
Check ($occurrence.Invoke($null,@($dates,[datetime]'2026-10-01')) -eq [datetime]'2026-01-01') 'Completed current cycle must not close a later reminder'
Check ($occurrence.Invoke($null,@($dates,[datetime]'2025-12-20')) -eq [datetime]'2026-01-01') 'An early visit must complete the earliest applicable scheduled occurrence'
Check ($occurrence.Invoke($null,@($dates,[datetime]'2027-01-01')) -eq [datetime]'2027-01-01') 'Exact due dates must match'
$visits=New-Object Data.DataTable
[void]$visits.Columns.Add('Project',[int]);[void]$visits.Columns.Add('Date',[datetime])
foreach($name in @('Number','Kind','Category')){[void]$visits.Columns.Add($name)}
[void]$visits.Columns.Add('IsFinal',[bool])
[void]$visits.Rows.Add(20,[datetime]'2026-10-01','4','o','general',$true)
[void]$visits.Rows.Add(30,[datetime]'2026-10-01','1','o','energy',$false)
[void]$visits.Rows.Add(40,[datetime]'2026-10-01','','O-op','general',$false)
$schedule=New-Object Data.DataTable
[void]$schedule.Columns.Add('MicroProject_ID',[int]);[void]$schedule.Columns.Add('Body');[void]$schedule.Columns.Add('Date',[datetime])
$notifications=New-Object Data.DataTable
[void]$notifications.Columns.Add('رقم المشروع',[int]);[void]$notifications.Columns.Add('نوع الزيارة');[void]$notifications.Columns.Add('التاريخ',[datetime]);[void]$notifications.Columns.Add('حالة الزيارة')
foreach($row in @(@(20,'Visit MFinal-O','2026-10-10'),@(20,'Visit MFinal-O','2027-10-10'),@(20,'Visit Closing-O','2026-10-10'),@(99,'Visit MFinal-O','2026-10-10'),@(30,'Visit M1-O (Solar)','2026-10-10'),@(30,'Visit M1-O','2026-10-10'),@(40,'Visit Opening-O','2026-10-10'),@(20,'Visit M4-O','2026-10-10'))){
    [void]$schedule.Rows.Add($row[0],$row[1],[datetime]$row[2]);[void]$notifications.Rows.Add($row[0],$row[1],[datetime]$row[2],'')
}
$type.GetMethod('PopulateStatesFromData').Invoke($null,@($visits.PSObject.BaseObject,$schedule.PSObject.BaseObject,$notifications.PSObject.BaseObject))|Out-Null
$expected=@('Done','Not Yet','Not Yet','Not Yet','Done','Not Yet','Done','Done')
for($i=0;$i -lt $expected.Count;$i++){Check ($notifications.Rows[$i]['حالة الزيارة'] -eq $expected[$i]) "Notification $i must use actual project/stage/category evidence, not Seen status"}
$filtered=$notifications.Clone();$filtered.ImportRow($notifications.Rows[1])
$type.GetMethod('PopulateStatesFromData').Invoke($null,@($visits.PSObject.BaseObject,$schedule.PSObject.BaseObject,$filtered.PSObject.BaseObject))|Out-Null
Check ($filtered.Rows[0]['حالة الزيارة'] -eq 'Not Yet') 'Filtering the visible year must not change the matched cycle'
Write-Output "Passed $checks visit-completion checks. No database writes."
