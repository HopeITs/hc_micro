param(
    [string]$Repository = 'C:\Users\asus\Desktop\microproject\microproject',
    [string]$Dump = 'C:\Users\asus\Downloads\hcsyria_micro_d (2).sql'
)

$ErrorActionPreference = 'Stop'
$app = Join-Path $Repository 'MyWorkApplication'
$dumpText = Get-Content -LiteralPath $Dump -Raw
$schemaText = Get-Content -LiteralPath (Join-Path $app 'ProfessionMeetings_Schema.sql') -Raw
$tablePattern = '(?s)CREATE TABLE(?: IF NOT EXISTS)? `(?<name>profession_[^`]+)`\s*\((?<body>.*?)\) ENGINE'

function Get-ColumnInventory([string]$sql) {
    $tables = @{}
    foreach ($match in [regex]::Matches($sql, $tablePattern)) {
        $tables[$match.Groups['name'].Value] = @(
            [regex]::Matches($match.Groups['body'].Value, '(?m)^\s*`([^`]+)`\s+') |
                ForEach-Object { $_.Groups[1].Value }
        )
    }
    return $tables
}

# This bounded inventory recognizes this dump's CREATE format, not arbitrary SQL.
$dumpTables = Get-ColumnInventory $dumpText
$repoTables = Get-ColumnInventory $schemaText
if ($dumpTables.Count -ne 14 -or $repoTables.Count -ne 14) {
    throw 'Unexpected profession table inventory; inspect the SQL format before relying on this comparison.'
}
$differences = foreach ($name in ($dumpTables.Keys | Sort-Object)) {
    [pscustomobject]@{
        Table = $name
        RepositoryOnlyColumns = @($repoTables[$name] | Where-Object { $_ -notin $dumpTables[$name] })
        ExportOnlyColumns = @($dumpTables[$name] | Where-Object { $_ -notin $repoTables[$name] })
    }
}

# Compile the production method unchanged against recording stubs. No FTP or DB access.
$documentText = Get-Content -LiteralPath (Join-Path $app 'Classes\Document.cs') -Raw
$method = [regex]::Match($documentText, '(?s)public bool SaveDocument\(.*?(?=\s*public bool Online_Exist)')
if (-not $method.Success) { throw 'SaveDocument method boundary changed; review the harness.' }
$harness = @'
using System;
using System.Collections.Generic;
namespace PM01Verification {
    public static class Program {
        public static string OfflineRoot = "local-test";
        public static string OnlineRoot = "online-test";
        public static Tuple<string,string> OfflineserversCredentials = Tuple.Create("test", "test");
        public static Tuple<string,string> OnlineserversCredentials = Tuple.Create("test", "test");
    }
    public static class Settings {
        public static readonly Config Default = new Config();
        public class Config { public bool Online; }
    }
    public static class FtpConnector {
        public static readonly List<string> Calls = new List<string>();
        public static string FailPrefix;
        public static void WriteFile(string target, string source, Tuple<string,string> credentials) {
            Calls.Add(target);
            if (!String.IsNullOrEmpty(FailPrefix) && target.StartsWith(FailPrefix)) throw new InvalidOperationException("Simulated transfer failure");
        }
    }
    public class Document {
METHOD_BODY
    }
}
'@
Add-Type -TypeDefinition ($harness.Replace('METHOD_BODY', $method.Value))
$cases = @(
    @{ Name = 'Online mode uploads online only'; Online = $true; Fail = $null; Expected = $true; Calls = 'online-test/probe.pdf' },
    @{ Name = 'Local mode uploads local then online'; Online = $false; Fail = $null; Expected = $true; Calls = 'local-test/probe.pdf;online-test/probe.pdf' },
    @{ Name = 'Online failure returns false'; Online = $true; Fail = 'online-test'; Expected = $false; Calls = 'online-test/probe.pdf' },
    @{ Name = 'Local failure stops before online'; Online = $false; Fail = 'local-test'; Expected = $false; Calls = 'local-test/probe.pdf' },
    @{ Name = 'Partial local success and online failure returns false'; Online = $false; Fail = 'online-test'; Expected = $false; Calls = 'local-test/probe.pdf;online-test/probe.pdf' }
)
$results = foreach ($case in $cases) {
    [PM01Verification.Settings]::Default.Online = $case.Online
    [PM01Verification.FtpConnector]::Calls.Clear()
    [PM01Verification.FtpConnector]::FailPrefix = $case.Fail
    $actual = ([PM01Verification.Document]::new()).SaveDocument('synthetic-source.pdf', 'probe.pdf')
    $calls = [PM01Verification.FtpConnector]::Calls -join ';'
    if ($actual -ne $case.Expected -or $calls -ne $case.Calls) { throw "Failed: $($case.Name)" }
    [pscustomobject]@{ Test = $case.Name; Passed = $true }
}

$emptyData = foreach ($table in @('profession_meeting', 'profession_meeting_participant', 'profession_meeting_minute')) {
    [pscustomobject]@{ Table = $table; InsertStatements = [regex]::Matches($dumpText, ('INSERT INTO `' + $table + '`')).Count }
}
[pscustomobject]@{
    VerificationKind = 'Offline schema inventory and isolated production-method routing tests'
    DumpName = [IO.Path]::GetFileName($Dump)
    DumpSHA256 = (Get-FileHash -LiteralPath $Dump -Algorithm SHA256).Hash
    ProfessionTablesCompared = $dumpTables.Count
    ColumnDifferences = @($differences | Where-Object { $_.RepositoryOnlyColumns.Count -or $_.ExportOnlyColumns.Count })
    HistoricalDataAvailability = @($emptyData)
    AttachmentRoutingTests = @($results)
    Limits = @('No live schema claim', 'No historical meeting fixtures in this export', 'No real FTP upload or download performed', 'No migrations or application changes performed')
} | ConvertTo-Json -Depth 6
