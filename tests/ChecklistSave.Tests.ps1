param([string]$AssemblyPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if ($AssemblyPath) {
    $assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
    $type = $assembly.GetType('MyWorkApplication.Classes.CheckList', $true)
} else {
    # Compile the production class against the real connector, without opening a database.
    $connector = Join-Path $root 'packages/MySql.Data.8.0.31/lib/net48/MySql.Data.dll'
    [void][Reflection.Assembly]::LoadFrom($connector)
    $source = [IO.File]::ReadAllText((Join-Path $root 'MyWorkApplication/Classes/CheckList.cs'))
    $source = $source -replace '(?m)^using (DocumentFormat\.[^;]+|static Google\.[^;]+|System.Windows.Controls.Primitives);\r?\n', ''
    $source += @'
namespace MyWorkApplication {
    internal static class Program {
        internal static MySql.Data.MySqlClient.MySqlConnection MyConn;
        internal static void buildConnection() {
            throw new System.InvalidOperationException("Database access forbidden in this test.");
        }
    }
}
'@
    Add-Type -TypeDefinition $source -ReferencedAssemblies $connector,System.Data,System.Xml -IgnoreWarnings
    $type = 'MyWorkApplication.Classes.CheckList' -as [type]
}
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$builder = $type.GetMethod('BuildChecklistCommand', $flags)
$members = $type.GetMethod('BuildChecklistMemberCommand', $flags)
$script:checks = 0
function Check($ok, $message) {
    if (!$ok) { throw $message }
    $script:checks++
}
function CheckBindings($command) {
    $placeholders = @([regex]::Matches($command.CommandText, '@\w+') | ForEach-Object Value | Select-Object -Unique)
    Check ($placeholders.Count -eq $command.Parameters.Count) 'Every SQL placeholder must have exactly one parameter'
    foreach ($name in $placeholders) {
        Check ($command.Parameters.Contains($name)) "Missing parameter $name"
    }
}
$dates = @('HVisit_Date','PVisit_Date','ProTest_Date','ProTrain_BDate','ProTrain_EDate','MngTrain_Date','Team_Date','Commity_Date','RejectMsg_Date')
$ids = @('H_visitor_id1','H_visitor_id2','P_visitor_id1','P_visitor_id2','ProTest_User_ID','RejectMsgSender_id')
$options = @('isHVisited','isPVisited','NeedProTest','HasProTest','HasProTrain','HasMngTrain','HasRejectMsg')
$payload = "رأي اللجنة في حمص O'Brien \ '); UPDATE checklist SET Notes='changed'; --`r`nسطر ثانٍ"
foreach ($update in @($false,$true)) {
    foreach ($state in @('-1','0','1')) {
        $arguments = @($builder.GetParameters() | ForEach-Object {
            if ($_.Name -eq 'update') { $update }
            elseif ($_.Name -eq 'Person_ID') { 123 }
            elseif ($ids -contains $_.Name) { if ($state -eq '1') { 7 } else { -1 } }
            elseif ($dates -contains $_.Name) { if ($state -eq '1') { '2026/11/11' } else { '' } }
            elseif ($options -contains $_.Name) { $state }
            else { $payload + $_.Name }
        })
        $command = $builder.Invoke($null, [object[]]$arguments)
        try {
            CheckBindings $command
            Check (!$command.CommandText.Contains('O''Brien')) 'User text leaked into SQL'
            Check ($command.Parameters['@Person_ID'].Value -eq 123) 'Person ID changed'
            for ($i=1; $i -lt $arguments.Count; $i++) {
                $name = $builder.GetParameters()[$i].Name
                $expected = $arguments[$i]
                if (($dates -contains $name -and $expected -eq '') -or ($ids -contains $name -and $expected -eq -1)) {
                    $expected = [DBNull]::Value
                }
                Check ($command.Parameters['@'+$name].Value -ceq $expected) "Changed value for $name"
            }
            if ($update) {
                Check ($command.CommandText -match 'WHERE `Person_ID` = @Person_ID;') 'Update lost its person filter'
            } else {
                $match = [regex]::Match($command.CommandText, '(?s)INSERT INTO `checklist` \((.*?)\) VALUES \((.*?)\)')
                Check ($match.Success) 'Invalid INSERT shape'
                Check (($match.Groups[1].Value -split ',').Count -eq 39) 'Checklist column count changed'
                Check (($match.Groups[2].Value -split ',').Count -eq 39) 'Checklist value count changed'
            }
        } finally { $command.Dispose() }
    }
    $command = $members.Invoke($null, [object[]]@($update,123,7,1,$payload,$payload,$payload,$payload))
    try {
        CheckBindings $command
        Check (!$command.CommandText.Contains($payload)) 'Committee text leaked into SQL'
        foreach ($name in @('@Notes','@NameNotes','@RoleNotes')) {
            Check ($command.Parameters[$name].Value -ceq $payload) "Committee text changed: $name"
        }
        Check ($command.Parameters['@CreatedAt'].Value -is [datetime]) 'Timestamp must be a typed date'
        if ($update) {
            Check ($command.CommandText -match 'WHERE `ID` = @ID;') 'Committee update lost row filter'
            Check (!$command.Parameters.Contains('@Location')) 'Update must preserve existing location'
        } else {
            Check ($command.Parameters['@Location'].Value -ceq $payload) 'Location text changed'
        }
    } finally { $command.Dispose() }
}
Write-Output "Passed $checks Checklist save checks. No database connections or writes."
