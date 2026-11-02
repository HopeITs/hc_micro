param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$path=(Resolve-Path $AssemblyPath).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $path) 'Newtonsoft.Json.dll'))
$app=[Reflection.Assembly]::LoadFrom($path)
$type=$app.GetType('MyWorkApplication.Classes.KoboLegacyVisitContent',$true)
$lookup=New-Object Data.DataTable
foreach($name in @('Q_ID','Q_Name','Q_Type','A_ID','A_Name','A_Mark')){[void]$lookup.Columns.Add($name)}
[void]$lookup.Rows.Add('35','هل توجد خطط مستقبلية للمشروع ؟','3o','901','نعم','3')
[void]$lookup.Rows.Add('35','هل توجد خطط مستقبلية للمشروع ؟','3o','902','لا','0')
$catalog=Get-Content (Join-Path $PSScriptRoot '../MyWorkApplication/KoboQuestionCatalog.json') -Raw -Encoding UTF8|ConvertFrom-Json
$uid='aYCc7VCGeP77BE9zUTMceV'
$fields=$catalog.$uid.fields
$plan=$fields|Where-Object path -eq 'group_tl5ny44/plans'
$code=($plan.choices|Where-Object label -eq 'نعم').code
$data=New-Object Newtonsoft.Json.Linq.JObject
$data.Add($plan.path,[Newtonsoft.Json.Linq.JValue]::new([string]$code))
$data.Add('group_tl5ny44/income',[Newtonsoft.Json.Linq.JValue]::new('120.50'))
$data.Add('text_ak4sm49',[Newtonsoft.Json.Linq.JValue]::new('Original beneficiary note'))
function Build { $type.GetMethod('Build').Invoke($null,@($uid,$data.ToString(),$args[0],$lookup.PSObject.BaseObject)) }
$result=Build 'o'
if($result.Answers.Rows.Count -ne 1 -or $result.Answers.Rows[0].Answer_ID -ne 901){throw 'Verified future-plan wording must resolve real local answer IDs'}
if($result.Profit -ne 120.5 -or !$result.Notes.Contains('Original beneficiary note')){throw 'Net profit and original notes must be stored'}
if((Build 'v').Answers.Rows.Count -ne 0){throw 'Other-project questions must not map into vehicle answers'}
$data[$plan.path]=[Newtonsoft.Json.Linq.JValue]::new('unknown-code')
if((Build 'o').Answers.Rows.Count -ne 0){throw 'Unknown choices must not be guessed'}
$lookup.Rows.Add('36','هل توجد خطط مستقبلية للمشروع ؟','3o','903','نعم','3')|Out-Null
$data[$plan.path]=[Newtonsoft.Json.Linq.JValue]::new([string]$code)
if((Build 'o').Answers.Rows.Count -ne 0){throw 'Ambiguous legacy questions must not be guessed'}
'Kobo legacy content: 5 focused checks passed. No database writes.'
