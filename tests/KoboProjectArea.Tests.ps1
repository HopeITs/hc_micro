param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$resolve=$app.GetType('MyWorkApplication.Classes.KoboVisitCompletion',$true).GetMethod('ProjectArea')
$catalog=Get-Content (Join-Path $PSScriptRoot '../MyWorkApplication/KoboQuestionCatalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$checks=0
foreach($form in $catalog.PSObject.Properties){
    $field=$form.Value.fields | Where-Object {$_.label.Trim() -match '^(\u0639\u0646\u0648\u0627\u0646|\u0627\u0644\u0639\u0646\u0648\u0627\u0646)(\s*-.*)?$' -and $_.choices.Count -gt 0} | Select-Object -First 1
    if(!$field){continue}
    $answer=$field.choices[0]
    $payload=@{};$payload[$field.path]=$answer.code
    $raw=[string]($payload | ConvertTo-Json -Compress)
    if($resolve.Invoke($null,@([string]$form.Name,$raw)) -cne $answer.label.Trim()){throw "Failed to decode the project area for form $($form.Name)"}
    $checks++
    if($resolve.Invoke($null,@([string]$form.Name,'{}')) -ne ''){throw 'Missing answers must leave the local project area unchanged'}
    $checks++
}
if($checks -eq 0){throw 'No Kobo address mappings tested'}
if($resolve.Invoke($null,@('unknown-form','{}')) -ne ''){throw 'Unknown forms must leave the local project area unchanged'}
Write-Output "Passed $($checks+1) Kobo project-area checks."
