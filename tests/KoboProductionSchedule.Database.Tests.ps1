param([Parameter(Mandatory=$true)][string]$AssemblyPath,[int]$Port=33328)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$data=[IO.Path]::GetFullPath((Join-Path $root 'tmp/kobo-production-db'))
if(!(Test-Path (Join-Path $data 'my.ini'))){throw 'Dedicated disposable database directory is required'}
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
[void][Reflection.Assembly]::LoadFrom((Join-Path (Split-Path (Resolve-Path $AssemblyPath)) 'MySql.Data.dll'))
$type=$app.GetType('MyWorkApplication.Classes.KoboProductionSchedule',$true)
$parse=$app.GetType('MyWorkApplication.Classes.KoboMonitoringImporter').GetMethod('ParseSubmission')
$server=$null;$c=$null;$checks=0;$verified=$false
function Check($ok,$message){if(!$ok){throw $message};$script:checks++}
function Sql($sql){$cmd=$c.CreateCommand();$cmd.CommandText=$sql;try{[void]$cmd.ExecuteNonQuery()}finally{$cmd.Dispose()}}
function Value($sql){$cmd=$c.CreateCommand();$cmd.CommandText=$sql;try{return $cmd.ExecuteScalar()}finally{$cmd.Dispose()}}
function Json($value){return ,$parse.Invoke($null,@('{"production_data/production_achieved":"'+$value+'"}'))}
function Apply($stage,$date,$answer){
    $t=$c.BeginTransaction()
    $payload=$parse.Invoke($null,@('{"production_data/production_achieved":"'+$answer+'"}'))
    try{$type.GetMethod('Apply').Invoke($null,@($c.PSObject.BaseObject,$t.PSObject.BaseObject,20,101,$stage,[datetime]$date,'agriculture',$payload))|Out-Null;$t.Commit()}
    catch{$t.Rollback();throw $_.Exception.ToString()}finally{$t.Dispose()}
}
try{
    $server=Start-Process 'C:/xampp/mysql/bin/mysqld.exe' -ArgumentList "--no-defaults --datadir=`"$data`" --port=$Port --bind-address=127.0.0.1 --basedir=C:/xampp/mysql" -PassThru -WindowStyle Hidden
    for($i=0;$i -lt 20;$i++){
        try{$c=New-Object MySql.Data.MySqlClient.MySqlConnection("Server=127.0.0.1;Port=$Port;User ID=root;Password=KoboReleaseTestOnly_20261030;CharSet=utf8mb4;Pooling=false;SslMode=None;Connection Timeout=1;");$c.Open();break}
        catch{if($c){$c.Dispose();$c=$null};Start-Sleep -Milliseconds 250}
    }
    if(!$c){throw 'Cannot connect to the dedicated disposable database server; no application database was used'}
    Check (([string](Value 'SELECT @@datadir')).Replace('\','/').TrimEnd('/') -eq $data.Replace('\','/')) 'Refuse any non-test server before schema changes'
    $verified=$true
    Sql 'DROP DATABASE IF EXISTS kobo_production_schedule_test; CREATE DATABASE kobo_production_schedule_test CHARACTER SET utf8mb4;'
    $c.ChangeDatabase('kobo_production_schedule_test')
    Sql "SET SESSION sql_mode='STRICT_TRANS_TABLES,NO_ENGINE_SUBSTITUTION';"
    Sql @'
CREATE TABLE user_notification(ID INT AUTO_INCREMENT PRIMARY KEY,Date DATE DEFAULT NULL,Body MEDIUMTEXT NOT NULL,Seen INT NOT NULL,P_Name TINYTEXT NOT NULL,MicroProject_ID INT DEFAULT NULL,User_ID INT DEFAULT NULL,Sender_ID INT DEFAULT NULL,Pay_ID INT DEFAULT NULL,Note TEXT NOT NULL) ENGINE=InnoDB;
CREATE TABLE kobo_visit_schedule(Notification_ID INT PRIMARY KEY,Retired TINYINT NOT NULL DEFAULT 0) ENGINE=InnoDB;
CREATE TABLE task_microproject(MicroProject_ID INT,Task_ID INT,State INT,Date DATE) ENGINE=InnoDB;
INSERT INTO task_microproject VALUES(20,26,0,NULL),(20,27,0,NULL),(20,29,0,NULL);
CREATE TABLE person_microproject(MicroProject_ID INT,Person_ID INT) ENGINE=InnoDB;
CREATE TABLE mevisit(ID INT,Number VARCHAR(10),Kind VARCHAR(10),Date DATE,Person_ID INT,Created_By VARCHAR(100)) ENGINE=InnoDB;
CREATE TABLE person(P_ID INT PRIMARY KEY,P_FirstName VARCHAR(100),P_LastName VARCHAR(100)) ENGINE=InnoDB;
CREATE TABLE kobo_submission(ID INT PRIMARY KEY,Raw_JSON LONGTEXT,Kobo_Is_Deleted INT,Sync_Status VARCHAR(40),Kobo_Form_ID VARCHAR(100),Kobo_Submission_Time DATETIME,Local_Table_Name VARCHAR(50) DEFAULT 'kobo_monitoring_record',Local_Record_ID INT NULL) ENGINE=InnoDB;
CREATE TABLE kobo_monitoring_record(Submission_ID INT PRIMARY KEY,MicroProject_ID INT,Person_ID INT,Visit_Date DATE,Visit_Number VARCHAR(10),Visit_Kind VARCHAR(10) DEFAULT 'o',Legacy_Visit_ID INT NULL) ENGINE=InnoDB;
CREATE TABLE kobo_form_mapping(Kobo_Form_UID VARCHAR(100),LocalDatabase VARCHAR(100),Visit_Category VARCHAR(30),Visit_Type VARCHAR(30)) ENGINE=InnoDB;
INSERT INTO person VALUES(101,'Test','Beneficiary');
INSERT INTO kobo_form_mapping VALUES('agriculture',DATABASE(),'agriculture','monitoring'),('livestock',DATABASE(),'livestock','monitoring'),('shared-final',DATABASE(),'general','final');
INSERT INTO user_notification(Date,Body,Seen,P_Name,MicroProject_ID,User_ID,Sender_ID,Pay_ID,Note) VALUES
('2026-01-31','Visit Opening-O',1,'Test',20,NULL,1,-21,'Existing note'),
('2026-04-30','Visit M1-O',0,'Test',20,NULL,1,-21,''),
('2026-07-31','Visit M1-O',0,'Test',20,NULL,1,-21,''),
('2026-07-31','Visit M1-O',0,'Test',20,NULL,1,-21,''),
('2026-11-30','Visit M2-O',0,'Test',20,NULL,1,-21,''),
('2027-04-30','Visit M3-O',0,'Test',20,NULL,1,-21,''),
('2027-04-30','Visit M3-O',0,'Other project',21,NULL,1,-21,'');
'@
    $t=$c.BeginTransaction();try{$type.GetMethod('Opening').Invoke($null,@($c.PSObject.BaseObject,$t.PSObject.BaseObject,20,[datetime]'2026-02-01'))|Out-Null;$t.Commit()}finally{$t.Dispose()}
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE MicroProject_ID=20 AND Seen=0") -eq 1) 'Opening leaves only M1 pending'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit M1-O' AND Date='2026-07-31' AND Seen=0") -eq 1) 'Repair old April/November schedule to six months after Opening'
    $activeFilter = $type.GetMethod('ActiveReminderCondition',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($c.PSObject.BaseObject,$null))
    Check ((Value ("SELECT COUNT(*) FROM user_notification WHERE MicroProject_ID=20 AND Body='Visit M1-O'" + $activeFilter)) -eq 1) 'Visit Dates predicate excludes retired rows even without filtering Seen'
    Sql "INSERT INTO person_microproject VALUES(22,101); INSERT INTO mevisit VALUES(100,'1','o','2026-06-01',101,'Manual'); INSERT INTO user_notification(Date,Body,Seen,P_Name,MicroProject_ID,Pay_ID,Note) VALUES('2026-07-01','Visit M1-O',0,'Test',22,-21,'');"
    $t=$c.BeginTransaction();try{$type.GetMethod('Opening').Invoke($null,@($c.PSObject.BaseObject,$t.PSObject.BaseObject,22,[datetime]'2026-02-01'))|Out-Null;$t.Commit()}finally{$t.Dispose()}
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE MicroProject_ID=22 AND Body='Visit M1-O' AND Seen=0") -eq 0) 'A completed manual M1 prevents Opening from scheduling a replacement'
    Sql 'DELETE FROM person_microproject WHERE MicroProject_ID=22; DELETE FROM mevisit WHERE ID=100;'
    Check ((Value 'SELECT Seen FROM user_notification WHERE MicroProject_ID=21') -eq 0) 'Never change another project'
    Check ((Value "SELECT Note FROM user_notification WHERE Body='Visit M1-O' AND Date='2026-07-31'") -eq '') 'New reminders explicitly supply the required empty Note in strict mode'
    Check ((Value "SELECT Note FROM user_notification WHERE Body='Visit Opening-O'") -eq 'Existing note') 'Existing reminder notes must be preserved'
    $resolve=$type.GetMethod('ResolveStage')
    Check ($resolve.Invoke($null,@($c.PSObject.BaseObject,$null,20,101,1,[datetime]'2026-08-31','agriculture','monitoring')) -eq 1) 'First production visit resolves to M1'
    Sql "INSERT INTO kobo_submission(ID,Raw_JSON,Kobo_Is_Deleted,Sync_Status,Kobo_Form_ID,Kobo_Submission_Time) VALUES(90,'{}',0,'local_error','agriculture','2026-10-01'); INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Visit_Date,Visit_Number) VALUES(90,20,101,'2026-09-30','2');"
    Apply 1 '2026-08-31' 'yes'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE MicroProject_ID=20 AND Body='Visit M1-O' AND Seen=0") -eq 0) 'Synced M1 retires any pending M1 reminders'
    Check ((Value 'SELECT State FROM task_microproject WHERE Task_ID=29') -eq 0) 'Scheduling Final must not mark it completed'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE MicroProject_ID=20 AND Body='Visit MFinal-O' AND Date='2027-02-28' AND Seen=0") -eq 1) 'M1 Yes schedules Final after six months, even with a newer failed import'
    Sql 'DELETE FROM kobo_monitoring_record WHERE Submission_ID=90; DELETE FROM kobo_submission WHERE ID=90;'
    $count=Value 'SELECT COUNT(*) FROM user_notification'
    Apply 1 '2026-08-31' 'yes'
    Check ((Value 'SELECT COUNT(*) FROM user_notification') -eq $count) 'Repeat sync cannot duplicate reminders'
    Apply 1 '2026-08-31' 'no'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit MFinal-O' AND Seen=0") -eq 0) 'A corrected No retires pending Final'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit M2-O' AND Date='2027-02-28' AND Seen=0") -eq 1) 'A corrected No schedules M2'
    Apply 1 '2026-08-31' 'yes'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit MFinal-O' AND Date='2027-02-28' AND Seen=0") -eq 1) 'Changing back to Yes restores a reminder previously retired automatically'
    Sql "UPDATE user_notification SET Seen=1 WHERE Body='Visit MFinal-O' AND Date='2027-02-28';"
    Apply 1 '2026-08-31' 'yes'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit MFinal-O' AND Date='2027-02-28' AND Seen=0") -eq 0) 'Repeat sync respects a manually hidden reminder'
    Apply 1 '2026-08-31' 'no'
    Sql "INSERT INTO kobo_submission(ID,Raw_JSON,Kobo_Is_Deleted,Sync_Status,Kobo_Form_ID,Kobo_Submission_Time) VALUES(1,'{`"production_data/production_achieved`":`"no`"}',0,'local_inserted','agriculture','2026-09-01'); INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Visit_Date,Visit_Number) VALUES(1,20,101,'2026-08-31','1');"
    Check ($resolve.Invoke($null,@($c.PSObject.BaseObject,$null,20,101,2,[datetime]'2027-02-28','agriculture','monitoring')) -eq 2) 'The next actual visit after M1 No is M2'
    Sql "UPDATE kobo_submission SET Sync_Status='local_error' WHERE ID=1;"
    $blocked=$false;try{$resolve.Invoke($null,@($c.PSObject.BaseObject,$null,20,101,2,[datetime]'2027-02-28','agriculture','monitoring'))|Out-Null}catch{$blocked=$true}
    Check $blocked 'An unresolved earlier visit must not cause later visits to be renumbered as M1'
    Sql "UPDATE kobo_submission SET Sync_Status='local_inserted' WHERE ID=1;"
    Sql "UPDATE kobo_submission SET Local_Record_ID=ID WHERE ID=1; INSERT INTO user_notification(Date,Body,Seen,P_Name,MicroProject_ID,Pay_ID,Note) VALUES('2026-08-01','Visit M1-O',0,'Test',20,-21,'');"
    $t=$c.BeginTransaction();try{$type.GetMethod('Opening').Invoke($null,@($c.PSObject.BaseObject,$t.PSObject.BaseObject,20,[datetime]'2026-02-01'))|Out-Null;$t.Commit()}finally{$t.Dispose()}
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE MicroProject_ID=20 AND Body='Visit M1-O' AND Seen=0") -eq 0) 'Replaying Opening retires a leftover M1 after confirmed Kobo completion'
    $completion=$app.GetType('MyWorkApplication.Classes.KoboVisitCompletion').GetMethod('Apply')
    $t=$c.BeginTransaction();try{$completion.Invoke($null,@($c.PSObject.BaseObject,$t.PSObject.BaseObject,20,'o','2','monitoring',[datetime]'2027-02-28','agriculture'))|Out-Null;$t.Commit()}finally{$t.Dispose()}
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit M2-O' AND Date='2027-02-28' AND Seen=0") -eq 0) 'A synced M2 marks its reminder seen'
    Check ((Value 'SELECT State FROM task_microproject WHERE Task_ID=27') -eq 1) 'Synced M2 completes the existing M2 task'
    Apply 2 '2027-02-28' 'no'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit MFinal-O' AND Date='2027-08-28' AND Seen=0") -eq 1) 'M2 No still schedules Final, never M3'
    Sql "INSERT INTO kobo_submission(ID,Raw_JSON,Kobo_Is_Deleted,Sync_Status,Kobo_Form_ID,Kobo_Submission_Time) VALUES(2,'{`"production_data/production_achieved`":`"no`"}',0,'local_inserted','agriculture','2027-03-01'); INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Visit_Date,Visit_Number) VALUES(2,20,101,'2027-02-28','2');"
    $blocked=$false;try{$resolve.Invoke($null,@($c.PSObject.BaseObject,$null,20,101,3,[datetime]'2027-08-28','agriculture','monitoring'))|Out-Null}catch{$blocked=$_.Exception.InnerException.Message.Contains('استمارة الزيارة النهائية')}
    Check $blocked 'A third monitoring submission must not be relabeled as Final'
    Check ($resolve.Invoke($null,@($c.PSObject.BaseObject,$null,20,101,3,[datetime]'2027-08-28','agriculture','final')) -eq 4) 'An explicit Final form is accepted as Final'
    $count=Value 'SELECT COUNT(*) FROM user_notification'
    Apply 1 '2026-08-31' 'no'
    Check ((Value 'SELECT COUNT(*) FROM user_notification') -eq $count) 'Replaying an older visit never recreates its next reminder'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE Body='Visit MFinal-O' AND Date='2027-08-28' AND Seen=0") -eq 1) 'An older sync cannot retire the latest follow-up'
    Apply 4 '2027-08-28' 'yes'
    Check ((Value "SELECT COUNT(*) FROM user_notification WHERE MicroProject_ID=20 AND Seen=0 AND Body IN ('Visit M2-O','Visit MFinal-O')") -eq 0) 'Final generates no future monitoring reminders'
    Sql "UPDATE task_microproject SET State=0 WHERE Task_ID=29; UPDATE user_notification n JOIN kobo_visit_schedule k ON k.Notification_ID=n.ID SET n.Seen=0,k.Retired=0 WHERE n.Body='Visit MFinal-O' AND n.Date='2027-08-28';"
    $t=$c.BeginTransaction()
    try{
        $blocked=$false;try{$completion.Invoke($null,@($c.PSObject.BaseObject,$t.PSObject.BaseObject,20,'o','4','monitoring',[datetime]'2027-08-28','agriculture'))|Out-Null}catch{$blocked=$true}
        Check $blocked 'Completion guard rejects a monitoring form pretending to be Final'
        $t.Rollback()
    }finally{$t.Dispose()}
    Check ((Value 'SELECT State FROM task_microproject WHERE Task_ID=29') -eq 0) 'Rejected monitoring leaves Final task incomplete'
    Check ((Value "SELECT Seen FROM user_notification WHERE Body='Visit MFinal-O' AND Date='2027-08-28'") -eq 0) 'Rejected monitoring leaves Final reminder pending'
    $t=$c.BeginTransaction();try{$completion.Invoke($null,@($c.PSObject.BaseObject,$t.PSObject.BaseObject,20,'o','4','final',[datetime]'2027-08-28','agriculture'))|Out-Null;$t.Commit()}finally{$t.Dispose()}
    Check ((Value 'SELECT State FROM task_microproject WHERE Task_ID=29') -eq 1) 'The Final form completes the Final task'
    Check ((Value "SELECT Seen FROM user_notification WHERE Body='Visit MFinal-O' AND Date='2027-08-28'") -eq 1) 'The Final form completes the Final reminder'
    Sql "INSERT INTO kobo_submission(ID,Raw_JSON,Kobo_Is_Deleted,Sync_Status,Kobo_Form_ID,Kobo_Submission_Time) VALUES(3,'{}',0,'local_inserted','shared-final','2027-08-29'); INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Visit_Date,Visit_Number) VALUES(3,20,101,'2027-08-28','4');"
    $blocked=$false;try{$resolve.Invoke($null,@($c.PSObject.BaseObject,$null,20,101,4,[datetime]'2028-02-28','agriculture','monitoring'))|Out-Null}catch{$blocked=$true}
    Check $blocked 'A shared generic Final form terminates the production visit sequence'
    Sql "INSERT INTO kobo_submission(ID,Raw_JSON,Kobo_Is_Deleted,Sync_Status,Kobo_Form_ID,Kobo_Submission_Time) VALUES(11,'{`"production_data/production_started`":`"yes`"}',0,'local_inserted','livestock','2026-09-01'); INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Visit_Date,Visit_Number) VALUES(11,30,101,'2026-08-31','1');"
    $blocked=$false;try{$resolve.Invoke($null,@($c.PSObject.BaseObject,$null,30,101,12,[datetime]'2027-02-28','livestock','monitoring'))|Out-Null}catch{$blocked=$_.Exception.InnerException.Message.Contains('استمارة الزيارة النهائية')}
    Check $blocked 'Livestock M1 Yes requires a Final form, not another monitoring form'
    Check ($resolve.Invoke($null,@($c.PSObject.BaseObject,$null,30,101,12,[datetime]'2027-02-28','livestock','final')) -eq 4) 'Livestock Final is accepted from the Final form'
    Sql @'
UPDATE kobo_submission SET Local_Record_ID=ID;
CREATE TABLE microproject(MP_ID INT,MP_Type_ID INT) ENGINE=InnoDB;
CREATE TABLE microprojecttype(ID INT,Name VARCHAR(100)) ENGINE=InnoDB;
CREATE TABLE visit(ID INT,MicroProject_ID INT,Kind VARCHAR(10),Date DATE) ENGINE=InnoDB;
INSERT INTO microprojecttype VALUES(3,'مشاريع زراعية'),(5,'مشاريع حيوانية');
INSERT INTO microproject VALUES(20,3),(30,5);
INSERT INTO person_microproject VALUES(20,101);
INSERT INTO kobo_submission(ID,Raw_JSON,Kobo_Is_Deleted,Sync_Status,Kobo_Form_ID,Kobo_Submission_Time,Local_Record_ID)
VALUES(12,'{}',0,'local_inserted','livestock','2027-03-01',12);
INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Visit_Date,Visit_Number) VALUES(12,30,101,'2027-02-28','4');
INSERT INTO user_notification(Date,Body,Seen,P_Name,MicroProject_ID,User_ID,Sender_ID,Pay_ID,Note)
VALUES('2027-02-28','Visit MFinal-O',0,'Test',30,NULL,1,-21,'');
'@
    $notifications=New-Object Data.DataTable
    [void]$notifications.Columns.Add('رقم المشروع',[int]);[void]$notifications.Columns.Add('نوع الزيارة')
    [void]$notifications.Columns.Add('التاريخ',[datetime]);[void]$notifications.Columns.Add('حالة الزيارة')
    [void]$notifications.Rows.Add(20,'Visit MFinal-O',[datetime]'2027-08-28','')
    [void]$notifications.Rows.Add(30,'Visit MFinal-O',[datetime]'2027-02-28','')
    $populate=$app.GetType('MyWorkApplication.Classes.KoboVisitCompletion').GetMethod('PopulateStates')
    $populate.Invoke($null,@($c.PSObject.BaseObject,$notifications.PSObject.BaseObject))|Out-Null
    Check ($notifications.Rows[0]['حالة الزيارة'] -eq 'Done') 'Visit Dates Schedule shows a shared Final form as completed'
    Check ($notifications.Rows[1]['حالة الزيارة'] -eq 'Not Yet') 'Visit Dates Schedule rejects old monitoring rows incorrectly numbered Final'
    Sql "INSERT INTO kobo_form_mapping VALUES('livestock-final',DATABASE(),'livestock','final'); UPDATE kobo_submission SET Kobo_Form_ID='livestock-final' WHERE ID=12;"
    $populate.Invoke($null,@($c.PSObject.BaseObject,$notifications.PSObject.BaseObject))|Out-Null
    Check ($notifications.Rows[1]['حالة الزيارة'] -eq 'Done') 'Visit Dates Schedule accepts explicitly mapped livestock Final forms'
    Sql "UPDATE kobo_submission SET Kobo_Is_Deleted=1 WHERE ID=12;"
    $populate.Invoke($null,@($c.PSObject.BaseObject,$notifications.PSObject.BaseObject))|Out-Null
    Check ($notifications.Rows[1]['حالة الزيارة'] -eq 'Not Yet') 'A deleted Final source cannot count as a completed visit'
    Write-Output "Passed $checks isolated production-scheduling database checks."
}finally{
    if($c){if($verified){try{Sql 'DROP DATABASE IF EXISTS kobo_production_schedule_test;';Sql 'SHUTDOWN;'}catch{}};$c.Dispose()}
    if($server -and !$server.HasExited){if(!$server.WaitForExit(5000)){$server.Kill()}}
}
