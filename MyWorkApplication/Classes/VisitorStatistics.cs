using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using MySql.Data.MySqlClient;

namespace MyWorkApplication.Classes
{
    public static class VisitorStatistics
    {
        public static DataSet Read(string connectionString,string from,string to,string projectType)
        {
            DateTime start=DateTime.Parse(from,CultureInfo.InvariantCulture).Date;
            DateTime until=DateTime.Parse(to,CultureInfo.InvariantCulture).Date.AddDays(1);
            using(MySqlConnection connection=new MySqlConnection(connectionString))
            {
                connection.Open();
                return Read(connection,start,until,projectType);
            }
        }

        public static DataSet Read(MySqlConnection connection,DateTime start,DateTime until,string projectType)
        {
            bool registry;
            using(MySqlCommand schema=new MySqlCommand(@"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE()
AND table_name IN ('kobo_monitoring_record','kobo_submission','kobo_visit_visitor')",connection))
                registry=Convert.ToInt32(schema.ExecuteScalar())==3;
            string projectFilter=@"EXISTS (SELECT 1 FROM person_microproject p
JOIN microproject mp ON mp.MP_ID=p.MicroProject_ID JOIN microprojecttype mt ON mt.ID=mp.MP_Type_ID
WHERE p.Person_ID=m.Person_ID AND mt.Name LIKE CONCAT('%',@type,'%'))";
            if(registry)
                projectFilter=@"((NOT EXISTS(SELECT 1 FROM kobo_monitoring_record r WHERE r.Legacy_Visit_ID=m.ID) AND "+projectFilter+@")
OR EXISTS(SELECT 1 FROM kobo_monitoring_record r JOIN microproject mp ON mp.MP_ID=r.MicroProject_ID
JOIN microprojecttype mt ON mt.ID=mp.MP_Type_ID WHERE r.Legacy_Visit_ID=m.ID AND mt.Name LIKE CONCAT('%',@type,'%')))";
            string sql=@"SELECT CONCAT('v:',v.ID) Event_ID,
CASE WHEN v.Kind LIKE '%op' THEN 'Opening' WHEN v.Kind LIKE '%cl' THEN 'Closing' ELSE '' END Stage,
u.UserID,u.UserName FROM visit v
LEFT JOIN (SELECT DISTINCT Visit_ID,User_ID FROM visit_user) vu ON vu.Visit_ID=v.ID
LEFT JOIN `user` u ON u.UserID=vu.User_ID AND u.IsVisitor=1
WHERE v.Date>=@start AND v.Date<@until AND (@type='' OR EXISTS
(SELECT 1 FROM microproject mp JOIN microprojecttype mt ON mt.ID=mp.MP_Type_ID
WHERE mp.MP_ID=v.MicroProject_ID AND mt.Name LIKE CONCAT('%',@type,'%')))
UNION ALL
SELECT CONCAT('m:',m.ID),CONCAT('M',m.Number),u.UserID,u.UserName FROM mevisit m
LEFT JOIN (SELECT DISTINCT Visit_ID,User_ID FROM mevisit_user) mu ON mu.Visit_ID=m.ID
LEFT JOIN `user` u ON u.UserID=mu.User_ID AND u.IsVisitor=1
WHERE m.Date>=@start AND m.Date<@until AND (@type='' OR "+projectFilter+")";
            if(registry)
                sql+=@" UNION ALL
SELECT CONCAT('r:',r.Submission_ID),CONCAT('M',r.Visit_Number),u.UserID,u.UserName
FROM kobo_monitoring_record r JOIN kobo_submission s ON s.ID=r.Submission_ID
LEFT JOIN kobo_visit_visitor kv ON kv.Submission_ID=r.Submission_ID
LEFT JOIN `user` u ON u.UserID=kv.User_ID AND u.IsVisitor=1
WHERE r.Legacy_Visit_ID IS NULL AND s.Local_Table_Name='kobo_monitoring_record' AND s.Local_Record_ID=r.Submission_ID
AND s.Kobo_Is_Deleted=0 AND s.Sync_Status IN ('local_inserted','local_updated')
AND r.Visit_Date>=@start AND r.Visit_Date<@until AND (@type='' OR EXISTS
(SELECT 1 FROM microproject mp JOIN microprojecttype mt ON mt.ID=mp.MP_Type_ID
WHERE mp.MP_ID=r.MicroProject_ID AND mt.Name LIKE CONCAT('%',@type,'%')))";
            using(MySqlCommand command=new MySqlCommand(sql,connection))
            using(MySqlDataAdapter adapter=new MySqlDataAdapter(command))
            {
                command.Parameters.AddWithValue("@start",start);command.Parameters.AddWithValue("@until",until);
                command.Parameters.AddWithValue("@type",projectType??"");
                DataTable assignments=new DataTable();adapter.Fill(assignments);
                return Build(assignments);
            }
        }

        public static DataSet Build(DataTable assignments)
        {
            DataTable visitors=new DataTable();visitors.Columns.Add("الزائر");
            string[] stages={"Opening","M1","M2","M3","M4","M5","Closing"};
            foreach(string stage in stages) visitors.Columns.Add(stage,typeof(int));
            visitors.Columns.Add("مجموع الزيارات",typeof(int));
            Dictionary<string,string> events=new Dictionary<string,string>(StringComparer.Ordinal);
            Dictionary<int,HashSet<string>> users=new Dictionary<int,HashSet<string>>();
            Dictionary<int,string> names=new Dictionary<int,string>();
            foreach(DataRow row in assignments.Rows)
            {
                string id=row["Event_ID"].ToString();events[id]=row["Stage"].ToString();
                if(row["UserID"]==DBNull.Value) continue;
                int user=Convert.ToInt32(row["UserID"]);
                if(!users.ContainsKey(user)) { users[user]=new HashSet<string>(StringComparer.Ordinal);names[user]=row["UserName"].ToString(); }
                users[user].Add(id);
            }
            foreach(KeyValuePair<int,HashSet<string>> user in users)
            {
                DataRow row=visitors.NewRow();row[0]=names[user.Key];
                foreach(string stage in stages) row[stage]=0;
                foreach(string id in user.Value) if(visitors.Columns.Contains(events[id]) && events[id]!="") row[events[id]]=Convert.ToInt32(row[events[id]])+1;
                row["مجموع الزيارات"]=user.Value.Count;visitors.Rows.Add(row);
            }
            visitors.DefaultView.Sort="[مجموع الزيارات] DESC, [الزائر] ASC";
            DataSet result=new DataSet();result.Tables.Add(visitors.DefaultView.ToTable());
            DataTable opening=new DataTable();foreach(string name in new[]{"sum op","sum cl","total visit"}) opening.Columns.Add(name,typeof(int));
            DataTable monitoring=new DataTable();foreach(string name in new[]{"sum m1","sum m2","sum m3","sum m4","sum m5","total mevisit"}) monitoring.Columns.Add(name,typeof(int));
            int[] op=new int[3],me=new int[6];
            foreach(KeyValuePair<string,string> visit in events)
            {
                if(visit.Key.StartsWith("v:",StringComparison.Ordinal)) { op[2]++;if(visit.Value=="Opening") op[0]++;if(visit.Value=="Closing") op[1]++; }
                else { me[5]++;for(int i=1;i<=5;i++) if(visit.Value=="M"+i) me[i-1]++; }
            }
            opening.Rows.Add(op[0],op[1],op[2]);monitoring.Rows.Add(me[0],me[1],me[2],me[3],me[4],me[5]);
            result.Tables.Add(opening);result.Tables.Add(monitoring);return result;
        }
    }
}
