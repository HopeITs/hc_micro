using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MyWorkApplication.Classes
{
    internal static class KoboVisitCompletion
    {
        public static void PopulateStates(MySqlConnection c, DataTable notifications)
        {
            bool kobo = Convert.ToInt32(KoboMonitoringImporter.Query(c, null, @"SELECT COUNT(*) FROM information_schema.TABLES
WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN ('kobo_submission','kobo_monitoring_record','kobo_form_mapping')").Rows[0][0]) == 3;
            string legacy = @"SELECT p.MicroProject_ID Project,v.Number,v.Kind,v.Date,1 IsFinal FROM mevisit v
JOIN person_microproject p ON p.Person_ID=v.Person_ID
WHERE v.Date IS NOT NULL AND (SELECT COUNT(DISTINCT MicroProject_ID) FROM person_microproject WHERE Person_ID=v.Person_ID)=1
AND v.Created_By<>'Kobo Sync'";
            string openings = @"SELECT MicroProject_ID Project,'' Number,Kind,Date,0 IsFinal FROM visit WHERE Date IS NOT NULL";
            if (kobo)
            {
                legacy += @" UNION ALL SELECT r.MicroProject_ID,r.Visit_Number,r.Visit_Kind,r.Visit_Date,(f.Visit_Type='final')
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
                        visit["Date"] == DBNull.Value || notification["التاريخ"] == DBNull.Value ||
                        Convert.ToDateTime(visit["Date"]).Date < Convert.ToDateTime(notification["التاريخ"]).Date) continue;
                    string target = stage == "opening" ? kind + "-op" : stage == "closing" ? kind + "-cl" : kind;
                    if (!string.Equals(target, visit["Kind"].ToString(), StringComparison.OrdinalIgnoreCase)) continue;
                    if (stage.StartsWith("m", StringComparison.Ordinal) && visit["Number"].ToString() != (stage == "mfinal" ? "4" : stage.Substring(1))) continue;
                    if (stage == "mfinal" && !Convert.ToBoolean(visit["IsFinal"])) continue;
                    done = true; break;
                }
                notification["حالة الزيارة"] = done ? "Done" : "Not Yet";
            }
        }

        public static void Apply(MySqlConnection c, MySqlTransaction t, int project, string kind, string number, string formType, DateTime date, string category)
        {
            int stage;
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out stage) || stage < 1 || stage > 5) return;
            List<string> names = new List<string>();
            names.Add("Visit M" + stage + "-" + (kind == "v" ? "V" : "O"));
            if (stage == 4 && formType == "final") names.Add("Visit MFinal-" + (kind == "v" ? "V" : "O"));
            if (category == "energy")
                foreach (string name in names.ToArray()) names.Add(name + " (Solar)");
            List<int> complete = new List<int>();
            foreach (string body in names)
            {
                DataTable candidates = KoboMonitoringImporter.Query(c, t, @"SELECT ID,Date FROM user_notification
WHERE MicroProject_ID=@p AND Pay_ID=-21 AND User_ID IS NULL AND Seen=0
AND Body=@b AND Date<=@d ORDER BY Date DESC,ID DESC FOR UPDATE",
                    "@p", project, "@b", body, "@d", date.Date);
                if (candidates.Rows.Count == 0) continue;
                DateTime latest = Convert.ToDateTime(candidates.Rows[0]["Date"]).Date;
                foreach (DataRow row in candidates.Rows)
                    if (Convert.ToDateTime(row["Date"]).Date == latest) complete.Add(Convert.ToInt32(row["ID"]));
            }
            foreach (int id in complete) KoboMonitoringImporter.Write(c, t, "UPDATE user_notification SET Seen=1 WHERE ID=@id", "@id", id);
            KoboMonitoringImporter.Write(c, t, @"UPDATE task_microproject SET State=1,Date=@d
WHERE MicroProject_ID=@p AND Task_ID=@task AND State=0", "@p", project, "@task", stage + 25, "@d", date.Date);
        }
    }
}
