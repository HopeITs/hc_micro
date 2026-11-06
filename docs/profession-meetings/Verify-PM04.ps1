param(
    [string]$MysqlBin = 'C:\laragon\bin\mysql\mysql-8.4.3-winx64\bin',
    [string]$Dump = 'C:\Users\asus\Downloads\hcsyria_micro_d (2).sql',
    [int]$Port = 33364,
    [string]$SandboxDirectory = (Join-Path $env:TEMP 'profession-meetings-pm04-sandbox')
)
$ErrorActionPreference='Stop'
$base=[IO.Path]::GetFullPath($SandboxDirectory)
$data=Join-Path $base 'data'
if (Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue) { throw 'Test port already in use; refusing to reuse another server.' }
if (-not (Test-Path (Join-Path $data 'mysql'))) {
    if ((Test-Path $data) -and @(Get-ChildItem -Force -LiteralPath $data).Count) { throw 'Refusing to initialize a nonempty data directory.' }
    New-Item -ItemType Directory -Force -Path $data | Out-Null
    $init=& (Join-Path $MysqlBin 'mysqld.exe') --no-defaults --initialize-insecure "--datadir=$data" --console 2>&1
    if($LASTEXITCODE -ne 0){throw ($init -join "`n")}
}
$server=Start-Process -FilePath (Join-Path $MysqlBin 'mysqld.exe') -ArgumentList @('--no-defaults',"--datadir=`"$data`"",'--bind-address=127.0.0.1',"--port=$Port",'--mysqlx=OFF',"--log-error=`"$(Join-Path $base 'server.log')`"") -WindowStyle Hidden -PassThru
$script:results=[Collections.Generic.List[object]]::new()
function Invoke-Sql([string]$sql,[switch]$ExpectFailure) {
    $output=$sql | & (Join-Path $MysqlBin 'mysql.exe') --no-defaults --protocol=TCP --host=127.0.0.1 "--port=$Port" --connect-timeout=2 --user=root --default-character-set=utf8mb4 --batch --skip-column-names 2>&1
    if ($ExpectFailure) { if ($LASTEXITCODE -eq 0) { throw 'Expected SQL rejection but statement succeeded' }; return }
    if ($LASTEXITCODE -ne 0) { throw ($output -join "`n") }
    return ($output -join "`n")
}
function Assert-Sql([string]$name,[string]$sql,[string]$expected) {
    $actual=Invoke-Sql $sql
    if ($actual -ne $expected) { throw "$name expected [$expected], got [$actual]" }
    $script:results.Add([pscustomobject]@{Test=$name;Passed=$true})
}
try {
    $ready=$false
    for($i=0;$i -lt 40;$i++) {
        if($server.HasExited){throw 'Sandbox MySQL exited during startup'}
        try { $null=Invoke-Sql 'SELECT 1;'; $ready=$true; break } catch { Start-Sleep -Milliseconds 250 }
    }
    if(-not $ready){throw 'Sandbox MySQL did not start'}
    $db='pm04_rehearsal_'+[guid]::NewGuid().ToString('N').Substring(0,12)
    $null=Invoke-Sql "CREATE DATABASE $db CHARACTER SET utf8mb3 COLLATE utf8mb3_unicode_ci;"
    $source=Get-Content -LiteralPath $Dump -Raw
    $blocks=[regex]::Matches($source,'(?ms)^CREATE TABLE `profession_[^`]+` \(.*?^\) ENGINE=.*?;|^ALTER TABLE `profession_[^`]+`.*?;')
    if($blocks.Count -lt 28){throw 'Export format changed; incomplete schema extraction'}
    $lookups=foreach($table in @('section','question','option')) {
        [regex]::Matches($source,('(?ms)^INSERT INTO `profession_'+$table+'`.*?;'))
    }
    $bootstrap=@"
USE $db;
CREATE TABLE user (UserID INT NOT NULL PRIMARY KEY) ENGINE=InnoDB;
CREATE TABLE subcategory (ID INT NOT NULL PRIMARY KEY) ENGINE=InnoDB;
CREATE TABLE career (ID INT NOT NULL PRIMARY KEY, SubCategory_ID INT NULL) ENGINE=InnoDB;
CREATE TABLE person (P_ID INT NOT NULL PRIMARY KEY) ENGINE=InnoDB;
CREATE TABLE microproject (MP_ID INT NOT NULL PRIMARY KEY) ENGINE=InnoDB;
"@ + "`n" + (($blocks | ForEach-Object {$_.Value}) -join "`n") + "`n" + (($lookups | ForEach-Object {$_.Value}) -join "`n")
    $null=Invoke-Sql $bootstrap
    $null=Invoke-Sql @"
USE $db;
INSERT INTO user VALUES(1);
INSERT INTO subcategory VALUES(1),(2);
INSERT INTO career VALUES(1,1),(2,2);
INSERT INTO person VALUES(1);
INSERT INTO microproject VALUES(1);
INSERT INTO profession_meeting(ID,Career_ID,SubCategory_ID,MeetingDate,Place,InvitedCount,AttendanceCount,AbsenceCount,ProgramRegistrar_UserID,Created_At)
VALUES(1,1,1,'2026-01-01','Synthetic fixture',10,8,2,1,'2026-01-01');
INSERT INTO profession_meeting_answer(Meeting_ID,Question_ID,Value_Text,Value_Number) VALUES(1,1,'preserve answer',12);
INSERT INTO profession_meeting_option_answer(Meeting_ID,Option_ID,Rank_Value) VALUES(1,1,12);
INSERT INTO profession_meeting_participant(Meeting_ID,Question_ID,Person_ID,MicroProject_ID,Person_Name,Speciality,Sort_Order)
SELECT 1,ID,1,1,'Synthetic person','Synthetic speciality',1 FROM profession_question WHERE Number='21';
INSERT INTO profession_meeting_minute(Meeting_ID,Section_ID,Notes) VALUES(1,1,'preserve minutes');
INSERT INTO profession_meeting_season(Meeting_ID,Season_Count,From_Period,Sort_Order) VALUES(1,8,'fixture',1);
"@
    $backup=& (Join-Path $MysqlBin 'mysqldump.exe') --no-defaults --protocol=TCP --host=127.0.0.1 "--port=$Port" --user=root --default-character-set=utf8mb4 --single-transaction --no-tablespaces --set-gtid-purged=OFF --skip-comments $db
    if($LASTEXITCODE -ne 0){throw 'Synthetic baseline backup failed'}
    $backup=$backup -join "`n"
    $migration=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'PM04-Upgrade.sql') -Raw
    Invoke-Sql ("USE $db;`n"+$migration) -ExpectFailure
    $script:results.Add([pscustomobject]@{Test='Unconfirmed target rejected';Passed=$true})
    $prefix="USE $db; SET @profession_meeting_upgrade_database='$db';`n"
    $null=Invoke-Sql "USE $db; INSERT INTO profession_option(Question_ID,Text_Ar,Is_Other,Has_Details,Sort_Order) VALUES(1,'conflicting fixture',0,0,4);"
    Invoke-Sql ($prefix+$migration) -ExpectFailure
    Assert-Sql 'Option identity conflict rejected before table upgrade' "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='$db' AND TABLE_NAME='profession_meeting' AND COLUMN_NAME='Record_State';" '0'
    $null=Invoke-Sql "USE $db; DELETE FROM profession_option WHERE Question_ID=1 AND Text_Ar='conflicting fixture';"
    $null=Invoke-Sql ($prefix+$migration)
    Assert-Sql 'Historical state and career backfill' "USE $db; SELECT CONCAT(Record_State,':',(SELECT COUNT(*) FROM profession_meeting_career WHERE Meeting_ID=1)) FROM profession_meeting WHERE ID=1;" 'Finalized:1'
    Assert-Sql 'Historical values preserved' "USE $db; SELECT CONCAT((SELECT Value_Text FROM profession_meeting_answer WHERE Meeting_ID=1),':',(SELECT Rank_Value FROM profession_meeting_option_answer WHERE Meeting_ID=1),':',(SELECT Notes FROM profession_meeting_minute WHERE Meeting_ID=1),':',(SELECT Season_Count FROM profession_meeting_season WHERE Meeting_ID=1),':',(SELECT Person_ID FROM profession_meeting_participant WHERE Meeting_ID=1));" 'preserve answer:12:preserve minutes:8:1'
    Assert-Sql 'Existing option IDs preserved and options seeded' "USE $db; SELECT CONCAT((SELECT GROUP_CONCAT(ID ORDER BY Sort_Order) FROM profession_option WHERE Question_ID=1 AND Sort_Order<=3),':',(SELECT COUNT(*) FROM profession_option WHERE Question_ID=1));" '1,2,3:5'
    $null=Invoke-Sql "USE $db; INSERT INTO profession_meeting(ID,Record_State,ProgramRegistrar_UserID,Created_At) VALUES(2,'Draft',1,NOW());"
    Assert-Sql 'Untouched draft stores unknown header without answers' "USE $db; SELECT CONCAT(Career_ID IS NULL,':',MeetingDate IS NULL,':',AttendanceCount IS NULL,':',(SELECT COUNT(*) FROM profession_meeting_answer WHERE Meeting_ID=2)) FROM profession_meeting WHERE ID=2;" '1:1:1:0'
    $null=Invoke-Sql "USE $db; INSERT INTO profession_meeting_career VALUES(1,2);"
    Invoke-Sql "USE $db; INSERT INTO profession_meeting_career VALUES(1,2);" -ExpectFailure
    $script:results.Add([pscustomobject]@{Test='Cross-category careers allowed; duplicates rejected';Passed=$true})
    Invoke-Sql "USE $db; UPDATE profession_meeting SET Record_State='Draft' WHERE ID=1;" -ExpectFailure
    $null=Invoke-Sql "USE $db; UPDATE profession_meeting SET Record_State='Finalized' WHERE ID=2;"
    Invoke-Sql "USE $db; UPDATE profession_meeting SET Record_State='Draft' WHERE ID=2;" -ExpectFailure
    $script:results.Add([pscustomobject]@{Test='Historical and newly finalized records reject downgrade';Passed=$true})
    Invoke-Sql "USE $db; SET SESSION sql_mode=''; INSERT INTO profession_meeting(Record_State,ProgramRegistrar_UserID,Created_At) VALUES('invalid',1,NOW());" -ExpectFailure
    $script:results.Add([pscustomobject]@{Test='Invalid state rejected even without strict SQL mode';Passed=$true})
    $null=Invoke-Sql "USE $db; INSERT INTO profession_meeting_attachment(Meeting_ID,Original_Name,Stored_Name,File_Extension,Uploaded_By_UserID,Uploaded_At) VALUES(1,'fixture.pdf','pm_fixture_1.pdf','pdf',1,NOW()); UPDATE profession_meeting SET Minutes_Notes='preserve general notes' WHERE ID=1;"
    Invoke-Sql "USE $db; INSERT INTO profession_meeting_attachment(Meeting_ID,Original_Name,Stored_Name,File_Extension,Uploaded_By_UserID,Uploaded_At) VALUES(999,'fixture.pdf','orphan.pdf','pdf',1,NOW());" -ExpectFailure
    Invoke-Sql "USE $db; INSERT INTO profession_meeting_attachment(Meeting_ID,Original_Name,Stored_Name,File_Extension,Uploaded_By_UserID,Uploaded_At) VALUES(1,'fixture.pdf','pm_fixture_1.pdf','pdf',1,NOW());" -ExpectFailure
    $script:results.Add([pscustomobject]@{Test='Attachment ownership and server-name uniqueness enforced';Passed=$true})
    $null=Invoke-Sql ($prefix+$migration)
    Assert-Sql 'Migration rerun preserves multiple careers and attachments' "USE $db; SELECT CONCAT((SELECT COUNT(*) FROM profession_meeting_career WHERE Meeting_ID=1),':',(SELECT COUNT(*) FROM profession_option WHERE Question_ID=1),':',(SELECT COUNT(*) FROM profession_meeting_attachment),':',(SELECT Minutes_Notes FROM profession_meeting WHERE ID=1),':',(SELECT COUNT(*) FROM profession_meeting_migration));" '2:5:1:preserve general notes:1'
    $null=Invoke-Sql "USE $db; DELETE FROM profession_meeting_career WHERE Meeting_ID=1 AND Career_ID=1;"
    $null=Invoke-Sql ($prefix+$migration)
    Assert-Sql 'Rerun does not resurrect a deliberately removed legacy career' "USE $db; SELECT COUNT(*) FROM profession_meeting_career WHERE Meeting_ID=1 AND Career_ID=1;" '0'
    $null=Invoke-Sql "USE $db; DELETE FROM profession_meeting WHERE ID=2; INSERT INTO profession_meeting_career VALUES(1,999);" -ExpectFailure
    $script:results.Add([pscustomobject]@{Test='Unknown career foreign key rejected';Passed=$true})
    $null=Invoke-Sql "USE $db; INSERT INTO profession_meeting(ID,Record_State,ProgramRegistrar_UserID,Created_At) VALUES(3,'Draft',1,NOW()); INSERT INTO profession_meeting_career VALUES(3,1); INSERT INTO profession_meeting_attachment(Meeting_ID,Original_Name,Stored_Name,File_Extension,Uploaded_By_UserID,Uploaded_At) VALUES(3,'delete fixture.pdf','delete_fixture.pdf','pdf',1,NOW()); DELETE FROM profession_meeting WHERE ID=3;"
    Assert-Sql 'Meeting deletion cascades to new metadata only' "USE $db; SELECT CONCAT((SELECT COUNT(*) FROM profession_meeting_career WHERE Meeting_ID=3),':',(SELECT COUNT(*) FROM profession_meeting_attachment WHERE Meeting_ID=3),':',(SELECT COUNT(*) FROM profession_meeting_attachment WHERE Meeting_ID=1));" '0:0:1'
    $restore=$db+'_restore'
    $null=Invoke-Sql ("CREATE DATABASE $restore CHARACTER SET utf8mb3 COLLATE utf8mb3_unicode_ci; USE $restore;`n"+$backup)
    Assert-Sql 'Baseline backup restores original data and schema' "USE $restore; SELECT CONCAT((SELECT COUNT(*) FROM profession_meeting),':',(SELECT Value_Text FROM profession_meeting_answer WHERE Meeting_ID=1),':',(SELECT Notes FROM profession_meeting_minute WHERE Meeting_ID=1),':',(SELECT Season_Count FROM profession_meeting_season WHERE Meeting_ID=1),':',(SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='$restore' AND TABLE_NAME='profession_meeting' AND COLUMN_NAME='Record_State'));" '1:preserve answer:preserve minutes:8:0'
    [pscustomobject]@{Environment='Dedicated loopback MySQL 8.4.3';Database=$db;ProductionWrites=$false;Tests=$script:results;Scope='Database migration only; no WinForms or real FTP tests'} | ConvertTo-Json -Depth 5
} finally {
    if(-not $server.HasExited) {
        $null=& (Join-Path $MysqlBin 'mysqladmin.exe') --no-defaults --protocol=TCP --host=127.0.0.1 "--port=$Port" --connect-timeout=2 --user=root shutdown 2>&1
        if(-not $server.WaitForExit(10000)) { Stop-Process -Id $server.Id; Write-Warning 'Sandbox required forced stop' }
    }
}
