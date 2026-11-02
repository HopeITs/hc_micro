param([Parameter(Mandatory=$true)]$Connection,[Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
function Q($sql){$cmd=$Connection.CreateCommand();$cmd.CommandText=$sql;try{$t=New-Object Data.DataTable;$r=$cmd.ExecuteReader();try{$t.Load($r)}finally{$r.Dispose()};return ,$t}finally{$cmd.Dispose()}}
function E($sql){$cmd=$Connection.CreateCommand();$cmd.CommandText=$sql;try{[void]$cmd.ExecuteNonQuery()}finally{$cmd.Dispose()}}
$actual=[string](Q 'SELECT @@datadir').Rows[0][0]
$expected=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../tmp/kobo-release-db')).Replace('\','/').TrimEnd('/')
if($actual.Replace('\','/').TrimEnd('/') -ne $expected){throw 'Refusing parity tests outside the isolated test datadir'}
$Connection.ChangeDatabase('hcsyria_micro_l')
[void][Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $AssemblyPath) 'Newtonsoft.Json.dll'))
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$projection=$app.GetType('MyWorkApplication.Classes.KoboLegacyVisitContent',$true)
$completion=$app.GetType('MyWorkApplication.Classes.KoboVisitCompletion',$true)
E @'
ALTER TABLE mevisit ADD Person_ID int,ADD Number varchar(2),ADD Kind varchar(10),ADD Type varchar(10) DEFAULT '',ADD Date date,
ADD Profit double DEFAULT 0,ADD Ans1 text,ADD Ans2 text,ADD Indicators text,ADD Notes text,ADD Result int DEFAULT 0,ADD Created_By varchar(50),ADD Edited_By varchar(50);
ALTER TABLE person_microproject ADD Person_ID int,ADD MicroProject_ID int;
ALTER TABLE microproject ADD MP_ID int,ADD MP_Type_ID int;
CREATE TABLE microprojecttype(ID int PRIMARY KEY,Name varchar(100));
INSERT INTO microprojecttype VALUES(1,'Small'),(2,'Agriculture');
INSERT INTO microproject(ID,MP_ID,MP_Type_ID) VALUES(20,20,1);
ALTER TABLE visit ADD MicroProject_ID int,ADD Kind varchar(10),ADD Date date;
ALTER TABLE user_notification ADD MicroProject_ID int,ADD Pay_ID int,ADD User_ID int,ADD Seen tinyint DEFAULT 0,ADD Body varchar(100),ADD Date date;
ALTER TABLE task_microproject ADD MicroProject_ID int,ADD Task_ID int,ADD State tinyint,ADD Date date;
CREATE TABLE mequestion(ID int PRIMARY KEY,Name varchar(150),Type varchar(5));
CREATE TABLE meanswer(ID int PRIMARY KEY,Name varchar(50),Mark int,Question_ID int);
CREATE TABLE mevisit_answer(ID int AUTO_INCREMENT PRIMARY KEY,Visit_ID int,Question_ID int,Answer_ID int,Notes tinytext NOT NULL);
CREATE TABLE meprofitmarks(ID int PRIMARY KEY,Min double,Max double,Mark int,IsActive tinyint);
INSERT INTO mequestion VALUES(35,'هل توجد خطط مستقبلية للمشروع ؟','3o');
INSERT INTO meanswer VALUES(901,'نعم',3,35),(902,'لا',0,35);
INSERT INTO meprofitmarks VALUES(1,0,1000000,5,1);
INSERT INTO mevisit(ID,Person_ID,Number,Kind,Date,Profit,Ans1,Ans2,Indicators,Notes,Result,Created_By,Edited_By)
VALUES(1230,101,'4','o','2026-10-20',0,'','','','',0,'Kobo Sync','');
INSERT INTO person_microproject(ID,Person_ID,MicroProject_ID) VALUES(20,101,20);
INSERT INTO kobo_submission(ID,Kobo_Root_UUID,Kobo_Form_ID,Kobo_Form_Name,Raw_JSON,Sync_Status,Local_Table_Name,Local_Record_ID,Created_At)
VALUES(1701,'parity-test','a4bFkLTC2iRwht3vkTdbuo','Final','{}','local_inserted','mevisit',1230,'2026-10-20');
INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Person_Role,Visit_Number,Visit_Kind,Visit_Date,Legacy_Visit_ID)
VALUES(1701,20,101,'مستفيد','4','o','2026-10-20',1230);
INSERT INTO task_microproject(ID,MicroProject_ID,Task_ID,State) VALUES(20,20,29,0);
INSERT INTO user_notification(ID,MicroProject_ID,Pay_ID,User_ID,Seen,Body,Date)
VALUES(20,20,-21,NULL,0,'Visit MFinal-O','2026-10-01'),(21,20,-21,NULL,0,'Visit Closing-O','2026-10-01'),
(22,20,-21,NULL,0,'Visit MFinal-O','2027-01-01'),(23,99,-21,NULL,0,'Visit MFinal-O','2026-10-01'),
(24,20,-21,NULL,0,'Visit MFinal-O','2025-01-01');
'@
$catalog=Get-Content (Join-Path $PSScriptRoot '../MyWorkApplication/KoboQuestionCatalog.json') -Raw -Encoding UTF8|ConvertFrom-Json
$uid='a4bFkLTC2iRwht3vkTdbuo'
$plan=$catalog.$uid.fields|Where-Object label -like 'هل لديك خطط مستقبلية*'|Select-Object -First 1
$profit=$catalog.$uid.fields|Where-Object label -like 'ما هو صافي الدخل الشهري*'|Select-Object -First 1
$data=@{};$data[$plan.path]=($plan.choices|Where-Object label -eq 'نعم').code;$data[$profit.path]=123.5
$json=ConvertTo-Json $data -Compress
$jobject=[Newtonsoft.Json.Linq.JObject]::Parse($json)
$p=[System.Management.Automation.PSObject]::AsPSObject($jobject)
$t=$Connection.BeginTransaction()
try{
    # Json is rebuilt inside C# to avoid PowerShell's JObject adapter at reflection boundaries.
    $csharp=@'
using System;using System.Data;using System.Reflection;using MySql.Data.MySqlClient;using Newtonsoft.Json.Linq;
public static class KoboParityInvoke {public static void Save(Type type,MySqlConnection c,MySqlTransaction t,string uid,string raw){
DataTable v=new DataTable(),r=new DataTable();
using(var a=new MySqlDataAdapter(new MySqlCommand("SELECT * FROM mevisit WHERE ID=1230",c,t)))a.Fill(v);
using(var a=new MySqlDataAdapter(new MySqlCommand("SELECT * FROM kobo_monitoring_record WHERE Submission_ID=1701",c,t)))a.Fill(r);
type.GetMethod("ValidateExisting").Invoke(null,new object[]{c,t,1230,v.Rows[0],r});
type.GetMethod("Save").Invoke(null,new object[]{c,t,1701,1230,uid,JObject.Parse(raw),"o"});}
public static void SaveLatest(Type type,MySqlConnection c,MySqlTransaction t,string uid,string raw){
DataTable v=new DataTable(),r=new DataTable();
using(var a=new MySqlDataAdapter(new MySqlCommand("SELECT * FROM mevisit WHERE ID=1230",c,t)))a.Fill(v);
using(var a=new MySqlDataAdapter(new MySqlCommand("SELECT * FROM kobo_monitoring_record WHERE Submission_ID=1702",c,t)))a.Fill(r);
type.GetMethod("ValidateExisting").Invoke(null,new object[]{c,t,1230,v.Rows[0],r});
type.GetMethod("Save").Invoke(null,new object[]{c,t,1702,1230,uid,JObject.Parse(raw),"o"});}
public static void Complete(Type type,MySqlConnection c,MySqlTransaction t){type.GetMethod("Apply").Invoke(null,new object[]{c,t,20,"o","4","final",new DateTime(2026,10,20),"general"});}
public static void States(Type type,MySqlConnection c){DataTable d=new DataTable();d.Columns.Add("نوع الزيارة");d.Columns.Add("رقم المشروع",typeof(int));d.Columns.Add("التاريخ",typeof(DateTime));d.Columns.Add("حالة الزيارة");
d.Rows.Add("Visit MFinal-O",20,new DateTime(2026,10,1),"");d.Rows.Add("Visit Closing-O",20,new DateTime(2026,10,1),"");d.Rows.Add("Visit MFinal-O",99,new DateTime(2026,10,1),"");d.Rows.Add("Visit MFinal-O",20,new DateTime(2027,1,1),"");
type.GetMethod("PopulateStates").Invoke(null,new object[]{c,d});if((string)d.Rows[0][3]!="Done"||(string)d.Rows[1][3]!="Not Yet"||(string)d.Rows[2][3]!="Not Yet"||(string)d.Rows[3][3]!="Not Yet")throw new Exception("Schedule completion evidence is incorrect");}}
'@
    Add-Type -TypeDefinition $csharp -ReferencedAssemblies @((Join-Path (Split-Path $AssemblyPath) 'MySql.Data.dll'),(Join-Path (Split-Path $AssemblyPath) 'Newtonsoft.Json.dll'),'System.Data','System.Xml')
    [KoboParityInvoke]::Save($projection,$Connection,$t,$uid,$json)
    [KoboParityInvoke]::Complete($completion,$Connection,$t)
    $t.Commit()
}catch{$t.Rollback();throw}finally{$t.Dispose()}
if((Q 'SELECT Profit FROM mevisit WHERE ID=1230').Rows[0][0] -ne 123.5){throw 'Net profit was not written to the normal visit'}
if((Q 'SELECT COUNT(*) FROM mevisit_answer WHERE Visit_ID=1230 AND Answer_ID=901').Rows[0][0] -ne 1){throw 'Verified answers were not stored in the normal answer table'}
if((Q 'SELECT Seen FROM user_notification WHERE ID=20').Rows[0][0] -ne 1){throw 'Final reminder was not completed'}
if((Q 'SELECT SUM(Seen) FROM user_notification WHERE ID IN(21,22,23,24)').Rows[0][0] -ne 0){throw 'Closing, other-cycle, or other-project reminders were changed'}
if((Q 'SELECT State FROM task_microproject WHERE ID=20').Rows[0][0] -ne 1){throw 'The existing task was not completed'}
[KoboParityInvoke]::States($completion,$Connection)
$t=$Connection.BeginTransaction()
try{[KoboParityInvoke]::Save($projection,$Connection,$t,$uid,$json);[KoboParityInvoke]::Complete($completion,$Connection,$t);$t.Commit()}catch{$t.Rollback();throw}finally{$t.Dispose()}
if((Q 'SELECT Seen FROM user_notification WHERE ID=24').Rows[0][0] -ne 0){throw 'Re-sync must not consume an older reminder after completing the current one'}
if((Q 'SELECT COUNT(*) FROM mevisit_answer WHERE Visit_ID=1230').Rows[0][0] -ne 1){throw 'Repeat writes duplicated answers'}
$savedNotes=[string](Q 'SELECT Notes FROM mevisit WHERE ID=1230').Rows[0][0]
E "UPDATE mevisit SET Notes='Local correction' WHERE ID=1230"
$blocked=$false;$t=$Connection.BeginTransaction()
try{[KoboParityInvoke]::Save($projection,$Connection,$t,$uid,$json)}catch{$blocked=$_.Exception.ToString().Contains('edited locally')}finally{$t.Rollback();$t.Dispose()}
if(!$blocked -or (Q 'SELECT Notes FROM mevisit WHERE ID=1230').Rows[0][0] -ne 'Local correction'){throw 'Manual edits must stop repeat imports without being overwritten'}
'Kobo parity database checks passed: stored answers/profit, repeat writes, final/task completion, and unrelated reminder preservation.'

# Latest-source resolution uses only this disposable governorate and rolls each scenario back.
E @'
ALTER TABLE person ADD P_ID int,ADD P_FirstName varchar(100),ADD P_LastName varchar(100),ADD P_FatherName varchar(100);
ALTER TABLE person_microproject ADD PersonType varchar(20);
INSERT INTO person(ID,P_ID,P_FirstName,P_LastName) VALUES(101,101,'Test','Person');
UPDATE person_microproject SET PersonType='مستفيد' WHERE Person_ID=101;
UPDATE kobo_form_mapping SET Is_Active=1,Visit_Category='general' WHERE Kobo_Form_UID='a4bFkLTC2iRwht3vkTdbuo';
UPDATE kobo_monitoring_field_mapping SET Project_Number_Field='project' WHERE Kobo_Form_UID='a4bFkLTC2iRwht3vkTdbuo';
UPDATE kobo_submission SET Raw_JSON='{"project":20,"_submission_time":"2026-10-20T10:00:00Z","_uuid":"old"}',Kobo_Is_Deleted=0 WHERE ID=1701;
INSERT INTO kobo_submission(ID,Kobo_Root_UUID,Kobo_Form_ID,Kobo_Form_Name,Raw_JSON,Sync_Status,Kobo_Is_Deleted,Created_At)
VALUES(1702,'latest-test','a4bFkLTC2iRwht3vkTdbuo','Final','{"project":20,"_submission_time":"2026-10-20T11:00:00Z","_uuid":"new"}','raw_imported',0,'2026-10-20');
'@
$latest=$app.GetType('MyWorkApplication.Classes.KoboConflictImport',$true).GetMethod('UseLatest',[Reflection.BindingFlags]'Static,NonPublic')
function Latest($transaction){
    $raw=[string](Q 'SELECT Raw_JSON FROM kobo_submission WHERE ID=1702').Rows[0][0]
    return $latest.Invoke($null,@($Connection.PSObject.BaseObject,$transaction.PSObject.BaseObject,1702,20,101,'4','o',[datetime]'2026-10-20','general',$raw))
}
$blocked=$false;$t=$Connection.BeginTransaction()
try{[void](Latest $t)}catch{$latestError=$_.Exception.ToString();$blocked=$latestError.Contains('edited locally')}finally{$t.Rollback();$t.Dispose()}
if(!$blocked){throw "Latest-source replacement must protect local content edits: $latestError"}
E ("UPDATE mevisit SET Notes='"+$savedNotes.Replace("'","''")+"' WHERE ID=1230")
$t=$Connection.BeginTransaction()
try{
    if(Latest $t){throw 'Newer source was incorrectly skipped'}
    if((Q 'SELECT Local_Record_ID FROM kobo_submission WHERE ID=1702').Rows[0][0] -ne 1230){throw 'Newer source must inherit the same legacy visit'}
    if((Q 'SELECT Sync_Status FROM kobo_submission WHERE ID=1701').Rows[0][0] -ne 'review_replaced'){throw 'Older source must leave active statistics'}
    if((Q 'SELECT Legacy_Visit_ID FROM kobo_monitoring_record WHERE Submission_ID=1701').Rows[0][0] -isnot [DBNull]){throw 'Old registry must release ownership'}
    $newAnswers=@{};$newAnswers[$plan.path]=($plan.choices|Where-Object label -eq 'لا').code;$newAnswers[$profit.path]=456
    [KoboParityInvoke]::SaveLatest($projection,$Connection,$t,$uid,(ConvertTo-Json $newAnswers -Compress))
    if((Q 'SELECT Profit FROM mevisit WHERE ID=1230').Rows[0][0] -ne 456){throw 'New source answers must replace the old profit on the same visit'}
    if((Q 'SELECT COUNT(*) FROM mevisit_answer WHERE Visit_ID=1230 AND Answer_ID=902').Rows[0][0] -ne 1){throw 'Latest answer must replace the old answer, not create another visit'}
    if((Q 'SELECT COUNT(*) FROM kobo_sync_conflict_audit WHERE Incoming_JSON LIKE ''%11:00:00Z%''').Rows[0][0] -lt 1){throw 'Automatic replacement must retain an audit snapshot'}
}finally{$t.Rollback();$t.Dispose()}
E 'UPDATE kobo_submission SET Raw_JSON='' {"project":20,"_submission_time":"2026-10-20T09:00:00Z","_uuid":"earlier"}'' WHERE ID=1702'
$t=$Connection.BeginTransaction()
try{
    if(!(Latest $t)){throw 'Older source must be skipped when the latest was imported first'}
    if((Q 'SELECT Local_Record_ID FROM kobo_submission WHERE ID=1701').Rows[0][0] -ne 1230){throw 'Skipping old source changed current ownership'}
    if((Q 'SELECT Sync_Status FROM kobo_submission WHERE ID=1702').Rows[0][0] -ne 'review_replaced'){throw 'Skipped old source must not be counted'}
}finally{$t.Rollback();$t.Dispose()}
'Kobo latest-source database checks passed: both arrival orders, one visit, retained audit, and manual-edit protection.'
E @'
ALTER TABLE `user` ADD IsVisitor tinyint DEFAULT 0;
ALTER TABLE visit_user ADD Visit_ID int,ADD User_ID int;
ALTER TABLE mevisit_user ADD Visit_ID int,ADD User_ID int;
INSERT INTO microproject(ID,MP_ID,MP_Type_ID) VALUES(21,21,2);
INSERT INTO `user`(ID,UserID,UserName,IsVisitor) VALUES(10,10,'A',1),(20,20,'B',1),(30,30,'NotVisitor',0);
INSERT INTO visit(ID,MicroProject_ID,Kind,Date) VALUES(201,20,'O-op','2026-10-20'),(202,21,'O-op','2026-10-20'),(203,20,'O-cl','2026-10-20');
INSERT INTO visit_user(ID,Visit_ID,User_ID) VALUES(201,201,10),(202,201,20),(203,201,10),(204,202,30);
INSERT INTO mevisit_user(ID,Visit_ID,User_ID) VALUES(201,1230,10),(202,1230,20);
INSERT INTO person_microproject(ID,MicroProject_ID,Person_ID,PersonType) VALUES(21,21,101,'مستفيد'),(22,21,202,'شريك');
INSERT INTO mevisit(ID,Person_ID,Number,Kind,Date) VALUES(1231,202,'1','o','2026-10-20');
INSERT INTO kobo_submission(ID,Kobo_Root_UUID,Kobo_Form_ID,Kobo_Form_Name,Raw_JSON,Sync_Status,Kobo_Is_Deleted,Local_Table_Name,Local_Record_ID,Created_At)
VALUES(1703,'isolated-statistics','a4bFkLTC2iRwht3vkTdbuo','Statistics test','{}','local_inserted',0,'kobo_monitoring_record',1703,'2026-10-20');
INSERT INTO kobo_monitoring_record(Submission_ID,MicroProject_ID,Person_ID,Person_Role,Visit_Number,Visit_Kind,Visit_Date)
VALUES(1703,20,101,'مستفيد','','o','2026-10-20');
INSERT INTO kobo_visit_visitor(Submission_ID,Visitor_Order,Kobo_Name,Display_Name,User_ID) VALUES(1703,1,'A','A',10);
'@
$statistics=$app.GetType('MyWorkApplication.Classes.VisitorStatistics',$true)
$read=$statistics.GetMethods()|Where-Object {$_.Name -eq 'Read' -and $_.GetParameters().Count -eq 4 -and $_.GetParameters()[0].ParameterType.Name -eq 'MySqlConnection'}
function Stats($filter){return $read.Invoke($null,@($Connection.PSObject.BaseObject,[datetime]'2026-10-01',[datetime]'2026-11-01',$filter))}
$all=Stats ''
if($all.Tables[1].Rows[0]['total visit'] -ne 3 -or $all.Tables[2].Rows[0]['total mevisit'] -ne 3){throw 'Statistics must count each visit once, including unassigned and isolated visits'}
if($all.Tables[0].Rows.Count -ne 2 -or $all.Tables[0].Rows[0]['مجموع الزيارات'] -ne 3){throw 'Visitor statistics must retain IsVisitor filter and deduplicate participants'}
$small=Stats 'Small';$agriculture=Stats 'Agriculture'
if($small.Tables[2].Rows[0]['total mevisit'] -ne 2 -or $agriculture.Tables[2].Rows[0]['total mevisit'] -ne 1){throw 'Project filters must use explicit Kobo project, not multiply a person across projects'}
if($small.Tables[1].Rows[0]['total visit'] -ne 2 -or $agriculture.Tables[1].Rows[0]['total visit'] -ne 1){throw 'Opening/closing project filters must agree with monitoring project filters'}
'Visitor statistics database checks passed: unique visits/participants, project filters, IsVisitor policy, and Kobo isolated records.'
E @'
INSERT INTO user_notification(ID,MicroProject_ID,Pay_ID,User_ID,Seen,Body,Date) VALUES
(25,21,-21,NULL,0,'Visit M1-O','2026-10-25'),
(26,30,-21,NULL,0,'Visit M1-O (Solar)','2026-10-25'),
(27,30,-21,NULL,0,'Visit M1-O','2026-10-25'),
(28,40,-21,NULL,0,'Visit Opening-O','2026-10-25'),
(29,50,-21,NULL,0,'Visit M1-O','2026-10-25');
INSERT INTO task_microproject(ID,MicroProject_ID,Task_ID,State) VALUES(25,21,26,0),(28,40,25,0),(29,50,26,0);
'@
$countBefore=(Q 'SELECT COUNT(*) FROM user_notification').Rows[0][0]
$apply=$completion.GetMethod('Apply');$opening=$completion.GetMethod('ApplyOpening')
$t=$Connection.BeginTransaction()
try{
    $apply.Invoke($null,@($Connection.PSObject.BaseObject,$t.PSObject.BaseObject,21,'o','1','monitoring',[datetime]'2026-10-20','general'))|Out-Null
    $apply.Invoke($null,@($Connection.PSObject.BaseObject,$t.PSObject.BaseObject,30,'o','1','monitoring',[datetime]'2026-10-20','energy'))|Out-Null
    $apply.Invoke($null,@($Connection.PSObject.BaseObject,$t.PSObject.BaseObject,50,'o','1','monitoring',[datetime]'2026-10-20','agriculture'))|Out-Null
    $opening.Invoke($null,@($Connection.PSObject.BaseObject,$t.PSObject.BaseObject,40,'O-op',[datetime]'2026-10-20','general'))|Out-Null
    $t.Commit()
}catch{$t.Rollback();throw}finally{$t.Dispose()}
if((Q 'SELECT SUM(Seen) FROM user_notification WHERE ID IN(25,26,28)').Rows[0][0] -ne 3){throw 'Early, solar, and opening visits must complete their own reminder'}
if((Q 'SELECT SUM(Seen) FROM user_notification WHERE ID IN(27,29)').Rows[0][0] -ne 0){throw 'Solar completion must not close general reminders; agriculture must remain untouched'}
if((Q 'SELECT COUNT(*) FROM user_notification').Rows[0][0] -ne $countBefore){throw 'Sync must preserve the existing loan-based schedule, without generating duplicates'}
if((Q 'SELECT SUM(State) FROM task_microproject WHERE ID IN(25,28)').Rows[0][0] -ne 2){throw 'Existing opening/monitoring tasks must complete'}
'Notification database checks passed: early completion, stable repeat sync, solar separation, existing tasks and schedule preservation.'
