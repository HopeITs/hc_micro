param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$type=$app.GetType('MyWorkApplication.Classes.KoboProductionSchedule',$true)
$checks=0
function Check($ok,$message){if(!$ok){throw $message};$script:checks++}
function Next($stage,$answer){return $type.GetMethod('NextStage').Invoke($null,@($stage,$answer))}
Check ((Next 1 $true) -eq 4) 'M1 with production must lead to Final'
Check ((Next 1 $false) -eq 2) 'M1 without production must lead to M2'
Check ((Next 2 $true) -eq 4) 'M2 with production must lead to Final'
Check ((Next 2 $false) -eq 4) 'M2 without production must still lead to Final: maximum three monitoring visits'
Check ((Next 2 $null) -eq 4) 'No third intermediate monitoring visit may be generated'
Check ((Next 4 $true) -eq 0) 'Final must not generate another visit'
Check ((Next 4 $false) -eq 0) 'Final without production must not generate another visit'
Check ((Next 1 $null) -eq 0) 'A missing M1 answer must not be treated as No'
$rejected=$false;try{Next 3 $true|Out-Null}catch{$rejected=$true}
Check $rejected 'Unexpected intermediate stages must not be guessed'
foreach($pair in @(@('2026-08-31','2027-02-28'),@('2027-08-31','2028-02-29'),@('2026-01-15','2026-07-15'))){
    Check ($type.GetMethod('NextDate').Invoke($null,@([datetime]$pair[0])) -eq [datetime]$pair[1]) 'Follow-up dates must use calendar months, including leap years'
}
$parse=$app.GetType('MyWorkApplication.Classes.KoboMonitoringImporter').GetMethod('ParseSubmission')
foreach($category in @('agriculture','livestock')){
    $path=if($category -eq 'agriculture'){'production_data/production_achieved'}else{'production_data/production_started'}
    foreach($answer in @('yes','no','نعم','لا','', 'unknown')){
        $data=$parse.Invoke($null,@('{"'+$path+'":"'+$answer+'"}'))
        $actual=$type.GetMethod('ProductionStarted').Invoke($null,@($data,$category))
        if($answer -in @('yes','نعم')){Check ($actual -eq $true) "Read $category Yes"}
        elseif($answer -in @('no','لا')){Check ($actual -eq $false) "Read $category No"}
        else{Check ($null -eq $actual) "Reject missing/unknown $category production answer"}
    }
}
foreach($name in @('مشاريع زراعية','ثروة حيوانية','تربية المواشي','Agriculture','Livestock')){
    Check ($type.GetMethod('IsProductionProject').Invoke($null,@($name))) "Production project classifier: $name"
}
Check (!$type.GetMethod('IsProductionProject').Invoke($null,@('مشاريع صغيرة'))) 'General project scheduling must remain unchanged'
Check (!$type.GetMethod('IsProductionProject').Invoke($null,@('طاقة شمسية'))) 'Solar scheduling must remain unchanged'
foreach($pair in @(@('مشاريع زراعية','agriculture'),@('مشاريع حيوانية','livestock'),@('مشاريع صغيرة','general'))){
    Check ($type.GetMethod('FinalCategory').Invoke($null,@('general','final',$pair[0])) -eq $pair[1]) 'Shared Final forms must use the actual project type for scheduling'
}
Check ($type.GetMethod('FinalCategory').Invoke($null,@('general','monitoring','مشاريع زراعية')) -eq 'general') 'Do not reinterpret ordinary general monitoring forms'
Check ($type.GetMethod('FinalCategory').Invoke($null,@('vehicle','final','مشاريع زراعية')) -eq 'vehicle') 'Do not change explicitly mapped vehicle forms'
Write-Output "Passed $checks production-scheduling checks. No database writes."
