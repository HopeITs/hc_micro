param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$path=(Resolve-Path $AssemblyPath).Path
$dir=Split-Path $path
[void][Reflection.Assembly]::LoadFrom((Join-Path $dir 'MySql.Data.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $dir 'Newtonsoft.Json.dll'))
$app=[Reflection.Assembly]::LoadFrom($path)
$compare=$app.GetType('MyWorkApplication.Classes.KoboConflictImport',$true).GetMethod('CompareSubmissionTimes',[Reflection.BindingFlags]'Static,NonPublic')
$checks=0
function Check($ok,$message){if(!$ok){throw $message};$script:checks++}
function Compare-Source($a,$b){$compare.Invoke($null,@($a,$b))}
$a='{"_submission_time":"2026-11-01T12:00:00Z","_uuid":"a"}'
$b='{"_submission_time":"2026-11-01T12:01:00Z","_uuid":"b"}'
Check ((Compare-Source $b $a) -gt 0) 'Newer Kobo submission must win'
Check ((Compare-Source $a $b) -lt 0) 'Reversed arrival order must keep the same winner'
$same='{"_submission_time":"2026-11-01T15:00:00+03:00","_uuid":"a"}'
Check ((Compare-Source $a $same) -eq 0) 'Submission timestamps must compare as UTC instants'
$tie='{"_submission_time":"2026-11-01T12:00:00Z","_uuid":"b"}'
Check ((Compare-Source $tie $a) -gt 0 -and (Compare-Source $a $tie) -lt 0) 'Equal timestamps must use a stable UUID tie break'
foreach($raw in @('{}','{"_submission_time":"invalid"}')){
    $rejected=$false;try{[void](Compare-Source $raw $a)}catch{$rejected=$true}
    Check $rejected 'Missing or invalid submission time must never invent a winner'
}
Check ($null -eq $app.GetType('MyWorkApplication.KoboSyncConflicts_Form')) 'Conflict-review interface must be removed'
Add-Type -AssemblyName System.Windows.Forms
$form=[Activator]::CreateInstance($app.GetType('MyWorkApplication.KoboSync_Form'),[object[]]@($null))
try{
    $button=$form.GetType().GetField('Review_button',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
    Check ($button.Text -eq 'مطابقة المستفيدين') 'Sync must retain direct beneficiary review access'
}finally{$form.Dispose()}
Write-Output "Passed $checks latest-source and navigation checks. No database changes."
