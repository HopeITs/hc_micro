using System;
using System.Data;
using System.Text;
using MySql.Data.MySqlClient;

namespace MyWorkApplication.Classes
{
    public static class TaskBoardData
    {
        private static readonly int[] FundedIds={3,4,7,11,13,15,16,17,19,21,20,25,47,26,27,28,29,31,48,36,37,38};
        private static readonly string[] FundedNames={"القصة انكليزي","تدقيق القصة","صورة شخصية","توقيع العقود","طلب المشتريات","تصوير المشتريات","مشتريات","تسليم كامل المبلغ و تحديد الأقساط","تصوير بعد افتتاح المشروع","Map Location","Web","Opening Visit","تصوير أثناء العمل","M1","M2","M3","MFinal","Clearance","تصوير الزيارة الختامية","Video Captured","Video Edited","Video Uploaded"};
        private static readonly int[] ApplicationIds={39,40,41,42,43,44,45,46};
        private static readonly string[] ApplicationNames={"الطائفة","المفتاحيين","أشخاص مهمين","تحديد موعد الزيارة","زيارة المنزل","زيارة المحل","اجتماع الفريق","اجتماع اللجنة"};

        public static string Query(string mode)
        {
            if(mode!="a" && mode!="f") throw new ArgumentException("Unknown task board mode.");
            int[] ids=mode=="f"?FundedIds:ApplicationIds;
            string[] names=mode=="f"?FundedNames:ApplicationNames;
            StringBuilder pivot=new StringBuilder("SELECT t.MicroProject_ID");
            for(int i=0;i<ids.Length;i++) pivot.Append(",MAX(CASE WHEN t.Task_ID=").Append(ids[i]).Append(" THEN t.State END) T").Append(ids[i]);
            // Keep the first stored row for duplicate project/task keys, rather than promoting any done row.
            pivot.Append(@" FROM task_microproject t JOIN
(SELECT MicroProject_ID,Task_ID,MIN(TMP_ID) First_ID FROM task_microproject GROUP BY MicroProject_ID,Task_ID) first_task
ON first_task.First_ID=t.TMP_ID GROUP BY t.MicroProject_ID");
            StringBuilder sql=new StringBuilder(@"SELECT PMP.MicroProject_ID AS `رقم المشروع`,
GROUP_CONCAT(DISTINCT CONCAT(P.P_FirstName,' ',P.P_LastName,' ابن/ة ',P.P_FatherName)) AS `المستفيد`,
MIN(P.P_Mobile) AS `الموبايل`,MAX(MP.MP_Name) AS `اسم المشروع`,MAX(st.Name_ar) AS `حالة المشروع`,
MAX(d.Name_abb) AS `الجهة الممولة`,MAX(mt.Name) AS `نوع المشروع`");
            for(int i=0;i<ids.Length;i++)
            {
                if(mode=="f" && i==8) sql.Append(",MIN(L.Loan_DateTaken) AS `تاريخ بداية المشروع`");
                sql.Append(",MAX(TMP.T").Append(ids[i]).Append(") AS `").Append(names[i]).Append('`');
            }
            if(mode=="a") sql.Append(",MAX(MP.MP_DateOfRequest) AS `تاريخ التقديم`");
            sql.Append(",MIN(PMP.Person_ID) AS `رقم المستفيد` FROM (").Append(pivot).Append(@") TMP
LEFT JOIN person_microproject PMP ON PMP.MicroProject_ID=TMP.MicroProject_ID
LEFT JOIN microproject MP ON MP.MP_ID=PMP.MicroProject_ID
JOIN microproject_state mps ON mps.MicroProject_ID=MP.MP_ID AND mps.Current_State=1
LEFT JOIN state st ON st.ID=mps.State_ID
LEFT JOIN person P ON P.P_ID=PMP.Person_ID
LEFT JOIN loan L ON L.MicroProject_ID=MP.MP_ID
LEFT JOIN donor d ON d.ID=MP.MP_Donor
LEFT JOIN microprojecttype mt ON mt.ID=MP.MP_Type_ID ");
            if(mode=="f") sql.Append("WHERE mps.State_ID IN (1,4,5,7,8) ");
            sql.Append("GROUP BY PMP.MicroProject_ID ORDER BY ").Append(mode=="f"?"MIN(mps.State_ID) ASC":"PMP.MicroProject_ID DESC");
            return sql.ToString();
        }

        public static DataSet Load(string connectionString,string mode)
        {
            using(MySqlConnection connection=new MySqlConnection(connectionString))
            using(MySqlCommand command=new MySqlCommand(Query(mode)+@";
SELECT tu.Task_ID,tu.User_ID,u.UserName Username,t.T_Name Task,t.T_Type Type FROM task_user tu
LEFT JOIN `user` u ON u.UserID=tu.User_ID LEFT JOIN task t ON t.T_ID=tu.Task_ID ORDER BY tu.Task_ID;
SELECT ID,Name_abb FROM donor ORDER BY Name;
SELECT ID,Name FROM microprojecttype ORDER BY ID;",connection))
            using(MySqlDataAdapter adapter=new MySqlDataAdapter(command))
            {
                connection.Open();DataSet data=new DataSet();adapter.Fill(data);return data;
            }
        }
    }
}
