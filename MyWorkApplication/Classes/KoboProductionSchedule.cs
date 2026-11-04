using MySql.Data.MySqlClient;
using Newtonsoft.Json.Linq;
using System;
using System.Data;

namespace MyWorkApplication.Classes
{
    internal static class KoboProductionSchedule
    {
        public static bool IsProduction(string category)
        { return category == "agriculture" || category == "livestock"; }

        public static bool IsProductionProject(string name)
        {
            return name.Contains("زراع") || name.Contains("حيوان") || name.Contains("مواشي") ||
                name.IndexOf("agricultur", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("livestock", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string FinalCategory(string category, string formType, string projectType)
        {
            if (formType != "final" || category != "general") return category;
            if (projectType.Contains("زراع") || projectType.IndexOf("agricultur",StringComparison.OrdinalIgnoreCase)>=0) return "agriculture";
            if (IsProductionProject(projectType)) return "livestock";
            return category;
        }

        public static bool? ProductionStarted(JObject data, string category)
        {
            string field = category == "agriculture" ? "production_data/production_achieved" : "production_data/production_started";
            string answer = KoboVisitorMapping.GetValue(data, field).Trim();
            if (answer.Equals("yes", StringComparison.OrdinalIgnoreCase) || answer == "نعم") return true;
            if (answer.Equals("no", StringComparison.OrdinalIgnoreCase) || answer == "لا") return false;
            return null;
        }

        public static int NextStage(int stage, bool? started)
        {
            if (stage == 4) return 0;
            if (stage == 2) return 4;
            if (stage != 1) throw new InvalidOperationException("Invalid production monitoring stage.");
            if (!started.HasValue) return 0;
            return started.Value ? 4 : 2;
        }

        public static DateTime NextDate(DateTime actual)
        { return actual.Date.AddMonths(6); }

        private static void RequireSchema(MySqlConnection c, MySqlTransaction t)
        {
            try { KoboMonitoringImporter.Query(c,t,"SELECT Notification_ID,Retired FROM kobo_visit_schedule LIMIT 0"); }
            catch (MySqlException ex)
            {
                if (ex.Number != 1146 && ex.Number != 1054) throw;
                throw new InvalidOperationException("يلزم تطبيق Kobo_Release_Upgrade.sql المحدث قبل مزامنة مواعيد زيارات الزراعة والثروة الحيوانية. لم يتم تعديل المواعيد.",ex);
            }
        }

        private static void Retire(MySqlConnection c, MySqlTransaction t, int project, string condition, params object[] parameters)
        {
            object[] values = new object[parameters.Length+2];
            values[0]="@p"; values[1]=project; Array.Copy(parameters,0,values,2,parameters.Length);
            // Track only reminders hidden by this rule, not ones hidden manually or completed earlier.
            KoboMonitoringImporter.Write(c,t,@"INSERT INTO kobo_visit_schedule(Notification_ID,Retired)
SELECT ID,1 FROM user_notification WHERE MicroProject_ID=@p AND Pay_ID=-21 AND User_ID IS NULL AND Seen=0 AND ("+condition+@")
ON DUPLICATE KEY UPDATE Retired=1",values);
            KoboMonitoringImporter.Write(c,t,@"UPDATE user_notification n JOIN kobo_visit_schedule k ON k.Notification_ID=n.ID
SET n.Seen=1 WHERE n.MicroProject_ID=@p AND n.Pay_ID=-21 AND n.User_ID IS NULL AND n.Seen=0 AND k.Retired=1 AND ("+condition+")",values);
        }

        public static void Opening(MySqlConnection c, MySqlTransaction t, int project, DateTime actual)
        {
            RequireSchema(c,t);
            DataTable completed = KoboMonitoringImporter.Query(c,t,@"SELECT r.Submission_ID FROM kobo_monitoring_record r
JOIN kobo_submission s ON s.ID=r.Submission_ID WHERE r.MicroProject_ID=@p AND s.Kobo_Is_Deleted=0
AND s.Sync_Status IN ('local_inserted','local_updated') LIMIT 1","@p",project);
            if (completed.Rows.Count > 0) return;
            DataTable openings = KoboMonitoringImporter.Query(c,t,@"SELECT Date,P_Name FROM user_notification
WHERE MicroProject_ID=@p AND Pay_ID=-21 AND User_ID IS NULL AND Body='Visit Opening-O' AND Date IS NOT NULL ORDER BY Date",
                "@p",project);
            System.Collections.Generic.List<DateTime> dates = new System.Collections.Generic.List<DateTime>();
            foreach (DataRow row in openings.Rows) dates.Add(Convert.ToDateTime(row["Date"]));
            DateTime due = NextDate(KoboVisitCompletion.Occurrence(dates,actual) ?? actual);
            Retire(c,t,project,@"Body IN ('Visit M2-O','Visit M3-O','Visit M4-O','Visit M5-O','Visit MFinal-O')
OR (Body='Visit M1-O' AND Date<>@d)","@d",due);
            string name = openings.Rows.Count > 0 ? openings.Rows[0]["P_Name"].ToString() : "";
            EnsureReminder(c,t,project,"Visit M1-O",due,name);
        }

        public static int ResolveStage(MySqlConnection c, MySqlTransaction t, int project, int person,
            int source, DateTime date, string category, string formType)
        {
            RequireSchema(c,t);
            if (formType == "final") return 4;
            DataTable earlier = KoboMonitoringImporter.Query(c,t,@"SELECT r.Visit_Number,s.Raw_JSON,s.Sync_Status
FROM kobo_monitoring_record r JOIN kobo_submission s ON s.ID=r.Submission_ID
JOIN kobo_form_mapping f ON BINARY f.Kobo_Form_UID=BINARY s.Kobo_Form_ID AND f.LocalDatabase=DATABASE()
WHERE r.MicroProject_ID=@p AND r.Person_ID=@person AND r.Submission_ID<>@s AND r.Visit_Date<@d
AND (f.Visit_Category=@category OR (f.Visit_Type='final' AND f.Visit_Category='general'))
AND s.Kobo_Is_Deleted=0 AND s.Sync_Status<>'review_replaced'
ORDER BY r.Visit_Date DESC,s.Kobo_Submission_Time DESC,s.ID DESC LIMIT 1",
                "@p",project,"@person",person,"@s",source,"@d",date.Date,"@category",category);
            if (earlier.Rows.Count == 0) return 1;
            string status = earlier.Rows[0]["Sync_Status"].ToString();
            if (status != "local_inserted" && status != "local_updated")
                throw new InvalidOperationException("تحتاج الزيارة السابقة إلى تصحيح أو مطابقة المستفيد أولاً. لم يتم تخمين رقم الزيارة التالية.");
            int previous;
            if (!int.TryParse(earlier.Rows[0]["Visit_Number"].ToString(),out previous))
                throw new InvalidOperationException("يلزم مزامنة الزيارات السابقة أولاً لتحديد رقم زيارة الزراعة أو الثروة الحيوانية.");
            int next = NextStage(previous,ProductionStarted(KoboMonitoringImporter.ParseSubmission(earlier.Rows[0]["Raw_JSON"].ToString()),category));
            if (next == 0)
                throw new InvalidOperationException("تعذر تحديد الزيارة التالية: الزيارة السابقة نهائية أو لا تحتوي إجابة واضحة عن بدء الإنتاج.");
            if (next == 4)
                throw new InvalidOperationException("الزيارة التالية لهذا المشروع هي الزيارة النهائية. يرجى تسجيلها في استمارة الزيارة النهائية في كوبو، وليس استمارة المتابعة. لم يتم إكمال إشعار الزيارة النهائية.");
            return next;
        }

        public static void Apply(MySqlConnection c, MySqlTransaction t, int project, int person,
            int stage, DateTime date, string category, JObject data)
        {
            RequireSchema(c,t);
            // Only the latest confirmed visit controls the next reminder, including on a repeat sync.
            DataTable later = KoboMonitoringImporter.Query(c,t,@"SELECT r.Submission_ID FROM kobo_monitoring_record r
JOIN kobo_submission s ON s.ID=r.Submission_ID
WHERE r.MicroProject_ID=@p AND r.Person_ID=@person AND r.Visit_Date>@d AND s.Kobo_Is_Deleted=0
AND s.Sync_Status<>'review_replaced' LIMIT 1",
                "@p",project,"@person",person,"@d",date.Date);
            if (later.Rows.Count > 0) return;
            int next = NextStage(stage,ProductionStarted(data,category));
            string body = next == 0 ? "" : next == 4 ? "Visit MFinal-O" : "Visit M2-O";
            DateTime due = NextDate(date);
            // Retire obsolete, still-pending advance reminders; never delete reminder history.
            Retire(c,t,project,@"Body IN ('Visit M2-O','Visit M3-O','Visit M4-O','Visit M5-O','Visit MFinal-O')
AND NOT (Body=@b AND Date=@d)","@b",body,"@d",due);
            if (next == 0) return;
            DataTable name = KoboMonitoringImporter.Query(c,t,"SELECT P_FirstName,P_LastName FROM person WHERE P_ID=@p","@p",person);
            string caption = name.Rows.Count == 0 ? "" : name.Rows[0][0]+" "+name.Rows[0][1];
            EnsureReminder(c,t,project,body,due,caption);
        }

        private static void EnsureReminder(MySqlConnection c, MySqlTransaction t, int project, string body, DateTime due, string caption)
        {
            KoboMonitoringImporter.Write(c,t,@"UPDATE user_notification n JOIN kobo_visit_schedule k ON k.Notification_ID=n.ID
SET n.Seen=0,k.Retired=0 WHERE n.MicroProject_ID=@p AND n.Pay_ID=-21 AND n.User_ID IS NULL
AND n.Body=@b AND n.Date=@d AND k.Retired=1","@p",project,"@b",body,"@d",due);
            KoboMonitoringImporter.Write(c,t,@"INSERT INTO user_notification(Date,Body,Seen,P_Name,MicroProject_ID,User_ID,Sender_ID,Pay_ID,Note)
SELECT @d,@b,0,@name,@p,NULL,@sender,-21,'' FROM DUAL WHERE NOT EXISTS
(SELECT 1 FROM user_notification WHERE MicroProject_ID=@p AND Pay_ID=-21 AND User_ID IS NULL AND Body=@b AND Date=@d)",
                "@d",due,"@b",body,"@name",caption,"@p",project,"@sender",Program.userID);
        }
    }
}
