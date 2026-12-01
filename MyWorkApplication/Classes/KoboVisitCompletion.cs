using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using Newtonsoft.Json.Linq;
using System.Text.RegularExpressions;

namespace MyWorkApplication.Classes
{
    internal static class KoboVisitCompletion
    {
        public static DateTime? Occurrence(IEnumerable<DateTime> dates,DateTime actual)
        {
            DateTime? previous=null,next=null;
            foreach(DateTime value in dates)
            {
                DateTime date=value.Date;
                if(date<=actual.Date && (!previous.HasValue || date>previous.Value)) previous=date;
                if(date>actual.Date && (!next.HasValue || date<next.Value)) next=date;
            }
            return previous??next;
        }

        public static void PopulateStates(MySqlConnection c, DataTable notifications)
        {
            bool kobo = Convert.ToInt32(KoboMonitoringImporter.Query(c, null, @"SELECT COUNT(*) FROM information_schema.TABLES
WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN ('kobo_submission','kobo_monitoring_record','kobo_form_mapping')").Rows[0][0]) == 3;
            string legacy = @"SELECT p.MicroProject_ID Project,v.Number,v.Kind,v.Date,1 IsFinal,
CASE WHEN EXISTS(SELECT 1 FROM microproject mp JOIN microprojecttype mt ON mt.ID=mp.MP_Type_ID
WHERE mp.MP_ID=p.MicroProject_ID AND mt.Name LIKE '%طاقة شمسية%') THEN 'energy' ELSE 'general' END Category FROM mevisit v
JOIN person_microproject p ON p.Person_ID=v.Person_ID
WHERE v.Date IS NOT NULL AND (SELECT COUNT(DISTINCT MicroProject_ID) FROM person_microproject WHERE Person_ID=v.Person_ID)=1
AND COALESCE(v.Created_By,'')<>'Kobo Sync'";
            string openings = @"SELECT MicroProject_ID Project,'' Number,Kind,Date,0 IsFinal,
CASE WHEN EXISTS(SELECT 1 FROM microproject mp JOIN microprojecttype mt ON mt.ID=mp.MP_Type_ID
WHERE mp.MP_ID=visit.MicroProject_ID AND mt.Name LIKE '%طاقة شمسية%') THEN 'energy' ELSE 'general' END Category
FROM visit WHERE Date IS NOT NULL";
            if (kobo)
            {
                legacy += @" UNION ALL SELECT r.MicroProject_ID,r.Visit_Number,r.Visit_Kind,r.Visit_Date,
(r.Visit_Number='4' AND (f.Visit_Category NOT IN ('agriculture','livestock') OR f.Visit_Type='final')),f.Visit_Category
FROM kobo_monitoring_record r JOIN kobo_submission s ON s.ID=r.Submission_ID
JOIN kobo_form_mapping f ON BINARY f.Kobo_Form_UID=BINARY s.Kobo_Form_ID
WHERE s.Kobo_Is_Deleted=0 AND s.Sync_Status IN ('local_inserted','local_updated')
AND ((s.Local_Table_Name='mevisit' AND s.Local_Record_ID=r.Legacy_Visit_ID
AND EXISTS(SELECT 1 FROM mevisit mv WHERE mv.ID=r.Legacy_Visit_ID AND mv.Person_ID=r.Person_ID AND mv.Number=r.Visit_Number AND mv.Kind=r.Visit_Kind AND mv.Date=r.Visit_Date))
OR (s.Local_Table_Name='kobo_monitoring_record' AND s.Local_Record_ID=r.Submission_ID))";
                openings += @" AND (NOT EXISTS(SELECT 1 FROM kobo_submission s WHERE s.Local_Table_Name='visit' AND s.Local_Record_ID=visit.ID)
OR EXISTS(SELECT 1 FROM kobo_submission s WHERE s.Local_Table_Name='visit' AND s.Local_Record_ID=visit.ID
AND s.Kobo_Is_Deleted=0 AND s.Sync_Status IN ('local_inserted','local_updated')))";
            }
            DataTable visits = KoboMonitoringImporter.Query(c, null, legacy + " UNION ALL " + openings);
            DataTable schedule = KoboMonitoringImporter.Query(c,null,@"SELECT MicroProject_ID,Body,Date FROM user_notification
WHERE Pay_ID=-21 AND User_ID IS NULL AND Date IS NOT NULL" + KoboProductionSchedule.ActiveReminderCondition(c, null));
            PopulateStatesFromData(visits,schedule,notifications);
            if (kobo && notifications.Columns.Contains("منطقة المشروع") && notifications.Rows.Count > 0)
                PopulateProjectAreas(c, notifications);
        }

        private static void PopulateProjectAreas(MySqlConnection c, DataTable notifications)
        {
            HashSet<int> projects = new HashSet<int>();
            foreach (DataRow row in notifications.Rows)
                if (!row.IsNull("رقم المشروع")) projects.Add(Convert.ToInt32(row["رقم المشروع"]));
            if (projects.Count == 0) return;
            string ids = string.Join(",", projects);
            DataTable sources = KoboMonitoringImporter.Query(c, null, @"SELECT Project,Kobo_Form_ID,Raw_JSON FROM (
SELECT o.MicroProject_ID Project,o.Date VisitDate,s.ID,s.Kobo_Form_ID,s.Raw_JSON
FROM visit o JOIN kobo_submission s ON s.Local_Table_Name='visit' AND s.Local_Record_ID=o.ID
WHERE o.MicroProject_ID IN (" + ids + @") AND s.Kobo_Is_Deleted=0 AND s.Sync_Status IN ('local_inserted','local_updated')
UNION ALL
SELECT r.MicroProject_ID,r.Visit_Date,s.ID,s.Kobo_Form_ID,s.Raw_JSON
FROM kobo_monitoring_record r JOIN kobo_submission s ON s.ID=r.Submission_ID
WHERE r.MicroProject_ID IN (" + ids + @") AND s.Kobo_Is_Deleted=0 AND s.Sync_Status IN ('local_inserted','local_updated')
AND ((s.Local_Table_Name='kobo_monitoring_record' AND s.Local_Record_ID=r.Submission_ID)
OR (s.Local_Table_Name='mevisit' AND s.Local_Record_ID=r.Legacy_Visit_ID
AND EXISTS(SELECT 1 FROM mevisit v WHERE v.ID=r.Legacy_Visit_ID AND v.Person_ID=r.Person_ID
AND v.Date=r.Visit_Date AND v.Number=r.Visit_Number AND v.Kind=r.Visit_Kind)))
) sources ORDER BY VisitDate DESC, ID DESC");
            Dictionary<int,string> areas = new Dictionary<int,string>();
            foreach (DataRow source in sources.Rows)
            {
                int project = Convert.ToInt32(source["Project"]);
                if (areas.ContainsKey(project)) continue;
                string area = ProjectArea(source["Kobo_Form_ID"].ToString(), source["Raw_JSON"].ToString());
                if (area.Length > 0) areas.Add(project, area);
            }
            foreach (DataRow row in notifications.Rows)
            {
                string area;
                if (!row.IsNull("رقم المشروع") && areas.TryGetValue(Convert.ToInt32(row["رقم المشروع"]), out area))
                    row["منطقة المشروع"] = area;
            }
        }

        public static string ProjectArea(string uid, string raw)
        {
            JObject definition = KoboVisitResults.Definition(uid);
            if (definition == null) return "";
            JObject data = null;
            foreach (JObject field in definition["fields"])
            {
                string label = ((string)field["label"] ?? "").Trim();
                string path = (string)field["path"];
                if (path == null || !(label == "عنوان" || label == "العنوان" ||
                    label.StartsWith("العنوان -", StringComparison.Ordinal) || label.StartsWith("عنوان-", StringComparison.Ordinal))) continue;
                if (data == null)
                {
                    try { data = KoboMonitoringImporter.ParseSubmission(raw); }
                    catch (Newtonsoft.Json.JsonException) { return ""; }
                }
                string value = KoboVisitorMapping.GetValue(data, path).Trim();
                if (value.Length == 0) continue;
                foreach (JObject choice in field["choices"])
                    if ((string)choice["code"] == value) return ((string)choice["label"] ?? "").Trim();
                if (!((string)field["type"] ?? "").StartsWith("select_", StringComparison.Ordinal)) return value;
            }
            return "";
        }

        public static void PopulateStatesFromData(DataTable visits,DataTable schedule,DataTable notifications)
        {
            Dictionary<string,List<DateTime>> occurrences=new Dictionary<string,List<DateTime>>(StringComparer.OrdinalIgnoreCase);
            foreach(DataRow row in schedule.Rows)
            {
                string key=row["MicroProject_ID"]+"|"+row["Body"];
                if(!occurrences.ContainsKey(key)) occurrences[key]=new List<DateTime>();
                occurrences[key].Add(Convert.ToDateTime(row["Date"]).Date);
            }
            Dictionary<int, List<DataRow>> byProject = new Dictionary<int, List<DataRow>>();
            foreach (DataRow visit in visits.Rows)
            {
                if (visit["Project"] == DBNull.Value) continue;
                int project = Convert.ToInt32(visit["Project"]);
                if (!byProject.ContainsKey(project)) byProject[project] = new List<DataRow>();
                byProject[project].Add(visit);
            }
            foreach (DataRow notification in notifications.Rows)
            {
                Match match = Regex.Match(notification["نوع الزيارة"].ToString(), @"^Visit (Opening|Closing|M[1-5]|MFinal)-([OVR])(?: \(Solar\))?$", RegexOptions.IgnoreCase);
                if (!match.Success) { notification["حالة الزيارة"] = "N/A"; continue; }
                string stage = match.Groups[1].Value.ToLowerInvariant(), kind = match.Groups[2].Value.ToLowerInvariant();
                bool done = false;
                List<DataRow> candidates;
                if (!byProject.TryGetValue(Convert.ToInt32(notification["رقم المشروع"]), out candidates)) candidates = new List<DataRow>();
                foreach (DataRow visit in candidates)
                {
                    if (Convert.ToInt32(visit["Project"]) != Convert.ToInt32(notification["رقم المشروع"]) ||
                        visit["Date"] == DBNull.Value || notification["التاريخ"] == DBNull.Value) continue;
                    string category=visit["Category"].ToString();
                    bool solar=notification["نوع الزيارة"].ToString().EndsWith(" (Solar)",StringComparison.OrdinalIgnoreCase);
                    if(category!="" && solar!=(category=="energy")) continue;
                    string target = stage == "opening" ? kind + "-op" : stage == "closing" ? kind + "-cl" : kind;
                    if (!string.Equals(target, visit["Kind"].ToString(), StringComparison.OrdinalIgnoreCase)) continue;
                    if (stage.StartsWith("m", StringComparison.Ordinal) && visit["Number"].ToString() != (stage == "mfinal" ? "4" : stage.Substring(1))) continue;
                    if (stage == "mfinal" && !Convert.ToBoolean(visit["IsFinal"])) continue;
                    List<DateTime> dates;
                    string key=notification["رقم المشروع"]+"|"+notification["نوع الزيارة"];
                    if(!occurrences.TryGetValue(key,out dates)) continue;
                    DateTime? selected=Occurrence(dates,Convert.ToDateTime(visit["Date"]));
                    if(selected.HasValue && selected.Value==Convert.ToDateTime(notification["التاريخ"]).Date) { done = true; break; }
                }
                notification["حالة الزيارة"] = done ? "Done" : "Not Yet";
            }
        }

        public static void Apply(MySqlConnection c, MySqlTransaction t, int project, string kind, string number, string formType, DateTime date, string category)
        {
            int stage;
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out stage) || stage < 1 || stage > 5) return;
            if (KoboProductionSchedule.IsProduction(category) && stage == 4 && formType != "final")
                throw new InvalidOperationException("لا يمكن إكمال الزيارة النهائية للزراعة أو الثروة الحيوانية من استمارة المتابعة. استخدم استمارة الزيارة النهائية في كوبو.");
            List<string> names = new List<string>();
            names.Add("Visit M" + stage + "-" + (kind == "v" ? "V" : "O"));
            if (stage == 4) names.Add("Visit MFinal-" + (kind == "v" ? "V" : "O"));
            if (category == "energy")
                for(int i=0;i<names.Count;i++) names[i]+=" (Solar)";
            CompleteReminders(c,t,project,names,date);
            KoboMonitoringImporter.Write(c, t, @"UPDATE task_microproject SET State=1,Date=@d
WHERE MicroProject_ID=@p AND Task_ID=@task AND State=0", "@p", project, "@task", stage + 25, "@d", date.Date);
        }

        public static void ApplyOpening(MySqlConnection c,MySqlTransaction t,int project,string kind,DateTime date,string category)
        {
            string body="Visit Opening-"+(kind=="V-op"?"V":"O")+(category=="energy"?" (Solar)":"");
            CompleteReminders(c,t,project,new List<string>{body},date);
            KoboMonitoringImporter.Write(c,t,"UPDATE task_microproject SET State=1,Date=@d WHERE MicroProject_ID=@p AND Task_ID=25 AND State=0",
                "@d",date.Date,"@p",project);
            if (KoboProductionSchedule.IsProduction(category)) KoboProductionSchedule.Opening(c,t,project,date);
        }

        private static void CompleteReminders(MySqlConnection c,MySqlTransaction t,int project,List<string> names,DateTime date)
        {
            List<int> complete = new List<int>();
            string active = KoboProductionSchedule.ActiveReminderCondition(c, t);
            foreach (string body in names)
            {
                DataTable candidates = KoboMonitoringImporter.Query(c, t, @"SELECT ID,Date FROM user_notification
WHERE MicroProject_ID=@p AND Pay_ID=-21 AND User_ID IS NULL
AND Body=@b AND Date IS NOT NULL" + active + " ORDER BY Date DESC,ID DESC FOR UPDATE",
                    "@p", project, "@b", body);
                if (candidates.Rows.Count == 0) continue;
                List<DateTime> dates=new List<DateTime>();
                foreach(DataRow row in candidates.Rows) dates.Add(Convert.ToDateTime(row["Date"]));
                DateTime latest=Occurrence(dates,date).Value;
                foreach (DataRow row in candidates.Rows)
                    if (Convert.ToDateTime(row["Date"]).Date == latest) complete.Add(Convert.ToInt32(row["ID"]));
            }
            foreach (int id in complete) KoboMonitoringImporter.Write(c, t, "UPDATE user_notification SET Seen=1 WHERE ID=@id", "@id", id);
        }
    }
}
