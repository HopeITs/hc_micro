param(
    [string]$BuildDirectory=(Join-Path $PSScriptRoot 'PM05-Build'),
    [string]$AdditionalTestSource,
    [string]$ArtifactPrefix='PM-05'
)
$ErrorActionPreference='Stop'
$bin='C:\laragon\bin\mysql\mysql-8.4.3-winx64\bin'
# PM04 prepares a fresh synthetic fixture and shuts its server down before UI checks.
$result=(& (Join-Path $PSScriptRoot 'Verify-PM04.ps1')) -join "`n" | ConvertFrom-Json
$db=$result.Database
$sandbox=Join-Path $env:TEMP 'profession-meetings-pm04-sandbox'
if(Get-NetTCPConnection -LocalPort 33364 -State Listen -ErrorAction SilentlyContinue){throw 'Test port occupied'}
$server=Start-Process -FilePath (Join-Path $bin 'mysqld.exe') -ArgumentList @('--no-defaults',"--datadir=`"$sandbox\data`"",'--bind-address=127.0.0.1','--port=33364','--mysqlx=OFF',"--log-error=`"$sandbox\server.log`"") -WindowStyle Hidden -PassThru
try {
    $ready=$false
    for($i=0;$i -lt 40;$i++){
        $null=& "$bin\mysql.exe" --no-defaults --protocol=TCP --host=127.0.0.1 --port=33364 --connect-timeout=2 --user=root -e 'SELECT 1' 2>$null
        if($LASTEXITCODE -eq 0){$ready=$true;break}; Start-Sleep -Milliseconds 250
    }
    if(-not $ready){throw 'Sandbox not ready'}
    $sql=@"
USE $db;
ALTER TABLE user ADD UserName VARCHAR(150) DEFAULT 'Fixture User';
ALTER TABLE subcategory ADD Name VARCHAR(150), ADD Category_ID INT;
CREATE TABLE category(ID INT PRIMARY KEY,Name VARCHAR(150));
INSERT INTO category VALUES(1,'Category One'),(2,'Category Two');
UPDATE subcategory SET Name=CONCAT('Subcategory ',ID),Category_ID=ID;
ALTER TABLE career ADD Name VARCHAR(150), ADD Name_en VARCHAR(150);
UPDATE career SET Name=IF(ID=1,'Career One','Career Two'),Name_en=IF(ID=1,'Career One','Career Two');
ALTER TABLE microproject ADD MP_Name VARCHAR(150),ADD MP_Speciality VARCHAR(150),ADD Career_ID INT;
UPDATE microproject SET MP_Name='Project One',MP_Speciality='Fixture',Career_ID=1 WHERE MP_ID=1;
INSERT INTO microproject VALUES(2,'Project Two','Fixture',2);
INSERT INTO microproject VALUES(3,'Historical funding only','  Fixture  ',1),(4,'No current state','fixture',2);
CREATE TABLE state(ID INT PRIMARY KEY, Name_ar VARCHAR(100));
INSERT INTO state VALUES(1,'ممول'),(2,'منتهي'),(3,'تسجيل أولي');
CREATE TABLE microproject_state(MicroProject_ID INT,State_ID INT,Current_State TINYINT);
INSERT INTO microproject_state VALUES(1,1,1),(2,2,1),(2,2,1),(3,1,0),(3,3,1),(4,2,0);
ALTER TABLE person ADD P_FirstName VARCHAR(100) DEFAULT 'Synthetic',ADD P_LastName VARCHAR(100) DEFAULT 'Person',ADD P_FatherName VARCHAR(100) DEFAULT 'Fixture';
CREATE TABLE person_microproject(Person_ID INT,MicroProject_ID INT);
INSERT INTO person_microproject VALUES(1,1),(1,1),(1,2),(1,3),(1,4);
INSERT INTO profession_meeting_equipment(Meeting_ID,Specialization,Equipment,Sort_Order) VALUES(1,'تخصص المعدات','Fixture equipment',1);
INSERT INTO profession_meeting_attendee(Meeting_ID,Speciality,Sort_Order) VALUES(1,'تخصص الحضور',1);
"@
    $sql | & "$bin\mysql.exe" --no-defaults --protocol=TCP --host=127.0.0.1 --port=33364 --user=root --default-character-set=utf8mb4
    if($LASTEXITCODE -ne 0){throw 'UI fixture preparation failed'}
    $exe=Join-Path $BuildDirectory "$ArtifactPrefix-FormTests.exe"
    $additionalSources=@()
    if($AdditionalTestSource){$additionalSources=@($AdditionalTestSource)}
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:exe /platform:x86 "/out:$exe" /reference:System.Data.dll /reference:System.Data.DataSetExtensions.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Design.dll /reference:System.Windows.Forms.dll "/reference:$BuildDirectory\Micro Projects.exe" "/reference:$BuildDirectory\MySql.Data.dll" "/reference:$BuildDirectory\CheckBoxComboBox.dll" "/reference:$BuildDirectory\ClosedXML.dll" (Join-Path $PSScriptRoot 'PM05-FormTests.cs') @additionalSources
    if($LASTEXITCODE -ne 0){throw 'UI test compilation failed'}
    $log=Join-Path $PSScriptRoot "$ArtifactPrefix-TestResults.txt"
    $errors=Join-Path $PSScriptRoot "$ArtifactPrefix-TestErrors.txt"
    $arguments=@($db,"`"$(Join-Path $PSScriptRoot "$ArtifactPrefix-Form.png")`"","`"$(Join-Path $PSScriptRoot "$ArtifactPrefix-Careers.png")`"")
    $test=Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $BuildDirectory -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $errors
    $null=$test.Handle
    if(-not $test.WaitForExit(120000)){Stop-Process -Id $test.Id;throw 'UI tests timed out; inspect the result and error logs'}
    $test.Refresh()
    if($test.ExitCode -ne 0){throw "UI test exit $($test.ExitCode): $(Get-Content $errors -Raw)"}
    Get-Content $log
} finally {
    $null=& "$bin\mysqladmin.exe" --no-defaults --protocol=TCP --host=127.0.0.1 --port=33364 --user=root shutdown 2>$null
    if(-not $server.WaitForExit(10000)){Stop-Process -Id $server.Id}
}
