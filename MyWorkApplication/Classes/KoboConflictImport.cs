using MySql.Data.MySqlClient;
using System;
using System.Data;

namespace MyWorkApplication.Classes
{
    internal static class KoboConflictImport
    {
        internal static int CompareSubmissionTimes(string incoming, string existing)
        {
            Newtonsoft.Json.Linq.JObject left = KoboMonitoringImporter.ParseSubmission(incoming);
            Newtonsoft.Json.Linq.JObject right = KoboMonitoringImporter.ParseSubmission(existing);
            DateTimeOffset a, b;
            if (!DateTimeOffset.TryParse((string)left["_submission_time"], System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out a) ||
                !DateTimeOffset.TryParse((string)right["_submission_time"], System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out b))
                throw new InvalidOperationException("تعذر تحديد أحدث استمارة لأن وقت الإرسال في كوبو غير موجود أو غير صالح. لم تتغير الزيارة.");
            int order = a.CompareTo(b);
            // Equal timestamps need a stable source-based tie break, independent of sync order.
            return order != 0 ? order : string.CompareOrdinal((string)left["_uuid"] ?? left.ToString(), (string)right["_uuid"] ?? right.ToString());
        }

        internal static bool UseLatest(MySqlConnection c, MySqlTransaction t, int source,
            int project, int person, string number, string kind, DateTime date, string category, string raw)
        {
            DataTable owners = KoboConflictReview.Read(c,t,@"SELECT s.*,r.Legacy_Visit_ID FROM kobo_monitoring_record r
JOIN kobo_submission s ON s.ID=r.Submission_ID
JOIN kobo_form_mapping f ON BINARY f.Kobo_Form_UID=BINARY s.Kobo_Form_ID
WHERE r.MicroProject_ID=@p AND r.Person_ID=@person AND r.Visit_Number=@n AND r.Visit_Kind=@k AND r.Visit_Date=@d
AND s.ID<>@s AND s.Kobo_Is_Deleted=0 AND s.Sync_Status IN ('local_inserted','local_updated')
AND (f.Visit_Category=@category OR (@category IN ('agriculture','livestock') AND f.Visit_Type='final' AND f.Visit_Category='general')) AND
((s.Local_Table_Name='mevisit' AND s.Local_Record_ID=r.Legacy_Visit_ID) OR
(s.Local_Table_Name='kobo_monitoring_record' AND s.Local_Record_ID=r.Submission_ID)) FOR UPDATE",
                "@p",project,"@person",person,"@n",number,"@k",kind,"@d",date,"@s",source,"@category",category);
            if (owners.Rows.Count == 0) return false;
            if (owners.Rows.Count != 1)
                throw new InvalidOperationException("توجد عدة زيارات محفوظة سابقاً لهذه الحالة. يلزم فحصها قبل اعتماد أحدث استمارة؛ لم تحذف أي زيارة.");
            DataRow owner = owners.Rows[0];
            int existing = Convert.ToInt32(owner["ID"]);
            DataTable pair = KoboConflictReview.Pair(c,t,source,existing);
            if (owner["Legacy_Visit_ID"] != DBNull.Value)
                VerifyPeople(c,t,pair,existing,Convert.ToInt32(owner["Legacy_Visit_ID"]));
            else
            {
                DataTable candidates = KoboPersonReview.Candidates(c,t,project);
                Newtonsoft.Json.Linq.JObject data = KoboMonitoringImporter.ParseSubmission(owner["Raw_JSON"].ToString());
                DataRow matched = KoboPersonReview.Resolve(c,t,existing,project,
                    KoboVisitorMapping.GetValue(data,"group_mo5jr41/bene_name"),owner["Raw_JSON"].ToString(),candidates);
                if (Convert.ToInt32(matched["Person_ID"]) != person)
                    throw new InvalidOperationException("تغير ربط مستفيد الاستمارة السابقة. لم تستبدل الزيارة.");
            }
            bool newer = CompareSubmissionTimes(raw,owner["Raw_JSON"].ToString()) > 0;
            if (owner["Legacy_Visit_ID"] != DBNull.Value)
            {
                KoboConflictReview.Write(c,t,@"INSERT INTO kobo_sync_conflict
(Incoming_ID,Existing_ID,Visit_ID,Incoming_Hash,Existing_Hash,State,Decision,Reason,Applied_At)
VALUES(@s,@e,@v,@ih,@eh,'resolved',@decision,'Automatic latest Kobo submission time',UTC_TIMESTAMP())
ON DUPLICATE KEY UPDATE Incoming_Hash=VALUES(Incoming_Hash),Existing_Hash=VALUES(Existing_Hash),
State='resolved',Decision=VALUES(Decision),Reason=VALUES(Reason),Applied_At=UTC_TIMESTAMP()",
                    "@s",source,"@e",existing,"@v",owner["Legacy_Visit_ID"],"@ih",KoboConflictPolicy.Hash(raw),
                    "@eh",KoboConflictPolicy.Hash(owner["Raw_JSON"].ToString()),"@decision",newer?"replace":"ignore");
                DataTable audit = KoboConflictReview.Read(c,t,"SELECT ID FROM kobo_sync_conflict WHERE Incoming_ID=@s AND Existing_ID=@e","@s",source,"@e",existing);
                KoboConflictReview.Audit(c,t,Convert.ToInt32(audit.Rows[0][0]),"applied",newer?"replace":"ignore",
                    "Automatic latest Kobo submission time",raw,owner["Raw_JSON"].ToString());
            }
            if (!newer)
            {
                DataTable current = KoboConflictReview.Read(c,t,"SELECT Local_Record_ID FROM kobo_submission WHERE ID=@s FOR UPDATE","@s",source);
                if (current.Rows[0][0] != DBNull.Value)
                    throw new InvalidOperationException("الاستمارة الأقدم مرتبطة بزيارة محفوظة أخرى. يلزم فحص الزيارتين؛ لم تحذف أي بيانات.");
                KoboConflictReview.Write(c,t,"UPDATE kobo_submission SET Sync_Status='review_replaced',Error_Message=NULL WHERE ID=@s","@s",source);
            }
            else
            {
                DataTable current = KoboConflictReview.Read(c,t,"SELECT Local_Record_ID FROM kobo_submission WHERE ID=@s FOR UPDATE","@s",source);
                if (current.Rows[0][0] != DBNull.Value)
                    throw new InvalidOperationException("توجد زيارة أخرى مرتبطة بالاستمارة الواردة. لم تدمج الزيارات المحفوظة تلقائياً.");
                if (owner["Legacy_Visit_ID"] != DBNull.Value)
                {
                    int visit = Convert.ToInt32(owner["Legacy_Visit_ID"]);
                    DataTable stored = KoboConflictReview.Read(c,t,"SELECT * FROM mevisit WHERE ID=@v FOR UPDATE","@v",visit);
                    DataTable identity = KoboConflictReview.Read(c,t,"SELECT * FROM kobo_monitoring_record WHERE Submission_ID=@s FOR UPDATE","@s",existing);
                    if (stored.Rows.Count != 1 || stored.Rows[0]["Created_By"].ToString() != "Kobo Sync" ||
                        (stored.Rows[0]["Edited_By"].ToString() != "" && stored.Rows[0]["Edited_By"].ToString() != "Kobo Sync"))
                        throw new InvalidOperationException("تحتوي الزيارة على تعديل يدوي أو ارتباط غير صالح. لم تستبدل بياناتها.");
                    KoboLegacyVisitContent.ValidateExisting(c,t,visit,stored.Rows[0],identity);
                    KoboConflictReview.Write(c,t,"UPDATE kobo_monitoring_record SET Legacy_Visit_ID=NULL WHERE Submission_ID=@s","@s",existing);
                    KoboConflictReview.Write(c,t,@"INSERT INTO kobo_monitoring_record
(Submission_ID,MicroProject_ID,Person_ID,Person_Role,Visit_Number,Visit_Kind,Visit_Date,Legacy_Visit_ID,Legacy_Content_Hash,Legacy_Profit_Known,Legacy_Answers_Complete)
SELECT @source,MicroProject_ID,Person_ID,Person_Role,Visit_Number,Visit_Kind,Visit_Date,@visit,Legacy_Content_Hash,Legacy_Profit_Known,Legacy_Answers_Complete
FROM kobo_monitoring_record WHERE Submission_ID=@existing", "@source",source,"@visit",visit,"@existing",existing);
                    KoboConflictReview.Write(c,t,"UPDATE kobo_submission SET Local_Table_Name='mevisit',Local_Record_ID=@v WHERE ID=@s","@v",visit,"@s",source);
                }
                KoboConflictReview.Write(c,t,@"UPDATE kobo_submission SET Local_Table_Name=NULL,Local_Record_ID=NULL,
Sync_Status='review_replaced',Error_Message=NULL WHERE ID=@s","@s",existing);
            }
            // Resolve old review queues too, but retain source snapshots and previous audit history.
            KoboConflictReview.Write(c,t,@"UPDATE kobo_sync_conflict SET State='resolved',Decision=@decision,
Reason='Automatic latest Kobo submission time',Applied_At=UTC_TIMESTAMP()
WHERE (Incoming_ID=@s AND Existing_ID=@e) OR (Incoming_ID=@e AND Existing_ID=@s)",
                "@decision",newer?"replace":"ignore","@s",source,"@e",existing);
            return !newer;
        }

        private static DataTable Decisions(MySqlConnection c, MySqlTransaction t, int source)
        {
            try { return KoboConflictReview.Read(c,t,@"SELECT * FROM kobo_sync_conflict
WHERE (Incoming_ID=@id OR Existing_ID=@id) AND Decision IS NOT NULL FOR UPDATE","@id",source); }
            catch(MySqlException ex) { if(ex.Number==1146) return new DataTable(); throw; }
        }

        internal static bool Before(MySqlConnection c, MySqlTransaction t, int source)
        {
            foreach(DataRow r in Decisions(c,t,source).Rows)
            {
                int incoming=Convert.ToInt32(r["Incoming_ID"]), existing=Convert.ToInt32(r["Existing_ID"]);
                DataTable pair=KoboConflictReview.Pair(c,t,incoming,existing);
                if(!KoboConflictReview.Current(r,pair))
                    throw new InvalidOperationException("Reviewed conflict data changed. Open Sync Conflicts and review again.");
                string decision=r["Decision"].ToString();
                if(existing==source && decision=="replace" && r["Applied_At"]!=DBNull.Value)
                {
                    KoboConflictReview.Write(c,t,"UPDATE kobo_submission SET Sync_Status='review_replaced', Error_Message=NULL WHERE ID=@id","@id",source);
                    return true;
                }
                if(incoming!=source || (decision!="ignore" && decision!="defer")) continue;
                KoboConflictReview.Write(c,t,"UPDATE kobo_submission SET Sync_Status=@status,Error_Message=NULL WHERE ID=@id",
                    "@status",decision=="ignore"?"review_ignored":"review_deferred","@id",source);
                if(decision=="ignore") Finish(c,t,source);
                return true;
            }
            return false;
        }

        internal static void PrepareReplacement(MySqlConnection c, MySqlTransaction t, int source,
            int project, int person, string number, string kind, DateTime date)
        {
            foreach(DataRow r in Decisions(c,t,source).Rows)
            {
                if(Convert.ToInt32(r["Incoming_ID"])!=source || r["Decision"].ToString()!="replace" || r["Applied_At"]!=DBNull.Value) continue;
                int existing=Convert.ToInt32(r["Existing_ID"]), visit=Convert.ToInt32(r["Visit_ID"]);
                DataTable pair=KoboConflictReview.Pair(c,t,source,existing);
                if(!KoboConflictReview.Current(r,pair)) throw new InvalidOperationException("Conflict comparison is stale.");
                VerifyPeople(c, t, pair, existing, visit);
                DataRow owner=KoboConflictReview.Source(pair,existing);
                if(owner["Local_Table_Name"].ToString()!="mevisit" || owner["Local_Record_ID"]==DBNull.Value ||
                    Convert.ToInt32(owner["Local_Record_ID"])!=visit || Convert.ToInt32(owner["Kobo_Is_Deleted"])!=0)
                    throw new InvalidOperationException("Existing source ownership changed; replacement stopped.");
                DataTable identity=KoboConflictReview.Read(c,t,@"SELECT * FROM kobo_monitoring_record
WHERE Submission_ID=@id AND Legacy_Visit_ID=@visit FOR UPDATE","@id",existing,"@visit",visit);
                if(identity.Rows.Count!=1 || Convert.ToInt32(identity.Rows[0]["MicroProject_ID"])!=project ||
                    Convert.ToInt32(identity.Rows[0]["Person_ID"])!=person || identity.Rows[0]["Visit_Number"].ToString()!=number ||
                    identity.Rows[0]["Visit_Kind"].ToString()!=kind || Convert.ToDateTime(identity.Rows[0]["Visit_Date"]).Date!=date.Date)
                    throw new InvalidOperationException("Replacement requires the same verified project, person, stage, category and date.");
                DataTable stored = KoboConflictReview.Read(c,t,"SELECT * FROM mevisit WHERE ID=@v FOR UPDATE","@v",visit);
                if (stored.Rows.Count != 1) throw new InvalidOperationException("Replacement visit is missing.");
                KoboLegacyVisitContent.ValidateExisting(c,t,visit,stored.Rows[0],identity);
                KoboConflictReview.Write(c,t,"UPDATE kobo_monitoring_record SET Legacy_Visit_ID=NULL WHERE Submission_ID=@id","@id",existing);
                KoboConflictReview.Write(c,t,@"INSERT INTO kobo_monitoring_record
(Submission_ID,MicroProject_ID,Person_ID,Person_Role,Visit_Number,Visit_Kind,Visit_Date,Legacy_Visit_ID,Legacy_Content_Hash,Legacy_Profit_Known,Legacy_Answers_Complete)
SELECT @source,MicroProject_ID,Person_ID,Person_Role,Visit_Number,Visit_Kind,Visit_Date,@visit,Legacy_Content_Hash,Legacy_Profit_Known,Legacy_Answers_Complete
FROM kobo_monitoring_record WHERE Submission_ID=@existing", "@source",source,"@visit",visit,"@existing",existing);
                KoboConflictReview.Write(c,t,@"UPDATE kobo_submission SET Local_Table_Name=NULL,Local_Record_ID=NULL,
Sync_Status='review_replaced',Error_Message=NULL WHERE ID=@id","@id",existing);
                KoboConflictReview.Write(c,t,"UPDATE kobo_submission SET Local_Table_Name='mevisit',Local_Record_ID=@visit WHERE ID=@id",
                    "@visit",visit,"@id",source);
            }
        }

        internal static bool AllowsDuplicate(MySqlConnection c, MySqlTransaction t, int source, int visit)
        {
            foreach(DataRow r in Decisions(c,t,source).Rows)
            {
                if(r["Decision"].ToString()!="keep_both") continue;
                int incoming=Convert.ToInt32(r["Incoming_ID"]), existing=Convert.ToInt32(r["Existing_ID"]);
                DataTable pair=KoboConflictReview.Pair(c,t,incoming,existing);
                if(!KoboConflictReview.Current(r,pair)) continue;
                if(source==incoming && visit==Convert.ToInt32(r["Visit_ID"]))
                {
                    VerifyPeople(c, t, pair, existing, Convert.ToInt32(r["Visit_ID"]));
                    return true;
                }
                DataRow added=KoboConflictReview.Source(pair,incoming);
                if(source==existing && added["Local_Table_Name"].ToString()=="mevisit" && added["Local_Record_ID"]!=DBNull.Value &&
                    visit==Convert.ToInt32(added["Local_Record_ID"]))
                {
                    VerifyPeople(c, t, pair, existing, Convert.ToInt32(r["Visit_ID"]));
                    return true;
                }
            }
            return false;
        }

        private static void VerifyPeople(MySqlConnection c, MySqlTransaction t, DataTable pair, int owner, int visit)
        {
            DataTable identity = KoboConflictReview.Read(c, t, @"SELECT MicroProject_ID, Person_ID
FROM kobo_monitoring_record WHERE Submission_ID=@s AND Legacy_Visit_ID=@v FOR UPDATE", "@s", owner, "@v", visit);
            if (identity.Rows.Count != 1)
                throw new InvalidOperationException("تعذر التحقق من هوية الزيارة الحالية. راجع ربط المستفيد قبل اعتماد التعارض.");
            int project = Convert.ToInt32(identity.Rows[0]["MicroProject_ID"]);
            int person = Convert.ToInt32(identity.Rows[0]["Person_ID"]);
            DataTable candidates = KoboPersonReview.Candidates(c, t, project);
            foreach (DataRow source in pair.Rows)
            {
                DataTable mapping = KoboConflictReview.Read(c, t,
                    "SELECT Project_Number_Field FROM kobo_monitoring_field_mapping WHERE BINARY Kobo_Form_UID=BINARY @uid",
                    "@uid", source["Kobo_Form_ID"]);
                Newtonsoft.Json.Linq.JObject data = KoboMonitoringImporter.ParseSubmission(source["Raw_JSON"].ToString());
                int sourceProject;
                if (mapping.Rows.Count != 1 || !int.TryParse(KoboVisitorMapping.GetValue(data, mapping.Rows[0][0].ToString()), out sourceProject) || sourceProject != project)
                    throw new InvalidOperationException("رقم المشروع في أحد المصدرين لا يطابق ربط الزيارة الحالية. تحقق من المصدر قبل اعتماد التعارض.");
                DataRow matched;
                try
                {
                    matched = KoboPersonReview.Resolve(c, t, Convert.ToInt32(source["ID"]), project,
                        KoboVisitorMapping.GetValue(data, "group_mo5jr41/bene_name"), source["Raw_JSON"].ToString(), candidates);
                }
                catch (KoboPersonReviewRequiredException ex)
                {
                    if (Convert.ToInt32(source["ID"]) != owner) throw;
                    throw new InvalidOperationException("اسم المستفيد في المصدر الحالي لا يثبت ربطه بالشخص المسجل. راجع الربط السابق مع مسؤول النظام؛ لم يتم تبديل البيانات.", ex);
                }
                if (Convert.ToInt32(matched["Person_ID"]) != person)
                    throw new InvalidOperationException("المصدران لا يخصان الشخص نفسه وفق المطابقة الحالية. لا يمكن اعتماد التعارض قبل تصحيح ربط المستفيد.");
            }
        }

        internal static void Finish(MySqlConnection c, MySqlTransaction t, int source)
        {
            foreach(DataRow r in Decisions(c,t,source).Rows)
            {
                if(Convert.ToInt32(r["Incoming_ID"])!=source || r["Applied_At"]!=DBNull.Value || r["Decision"].ToString()=="defer") continue;
                DataTable pair=KoboConflictReview.Pair(c,t,source,Convert.ToInt32(r["Existing_ID"]));
                if(!KoboConflictReview.Current(r,pair)) throw new InvalidOperationException("Conflict changed before application.");
                KoboConflictReview.Write(c,t,"UPDATE kobo_sync_conflict SET State='resolved',Applied_At=UTC_TIMESTAMP() WHERE ID=@id","@id",r["ID"]);
                KoboConflictReview.Audit(c,t,Convert.ToInt32(r["ID"]),"applied",r["Decision"].ToString(),r["Reason"].ToString(),
                    KoboConflictReview.Source(pair,source)["Raw_JSON"].ToString(), KoboConflictReview.Source(pair,Convert.ToInt32(r["Existing_ID"]))["Raw_JSON"].ToString());
            }
        }
    }
}
