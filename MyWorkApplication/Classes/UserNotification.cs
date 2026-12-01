using MySql.Data.MySqlClient;
using System;
using System.Data;

namespace MyWorkApplication.Classes
{
    public class UserNotification
    {

        public void Insert_UserNotification(string Date, string Body, string P_Name, int MicroProject_ID, int User_ID, int Sender_ID, int Pay_ID)
        {

            Program.buildConnection();
            string query = "Insert Into `user_notification`(`Date`, `Body`, `Seen`, `P_Name`, `MicroProject_ID`, `User_ID`, `Sender_ID`,`Pay_ID`) values("
               + "@Date ,@Body, 0 , @P_Name ,@MicroProject_ID ,@User_ID ,@Sender_ID ,@Pay_ID )";

            //save null if no MicroProject_id
            object MP_ID = (MicroProject_ID == -1) ? (object)DBNull.Value : MicroProject_ID;
            //save null if no user_id
            object U_ID  = (User_ID == -1)         ? (object)DBNull.Value : User_ID;

            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@Date"           , Date);
                sc.Parameters.AddWithValue("@Body"           , Body);
                sc.Parameters.AddWithValue("@P_Name"         , P_Name);
                sc.Parameters.AddWithValue("@MicroProject_ID", MP_ID);
                sc.Parameters.AddWithValue("@User_ID"        , U_ID);
                sc.Parameters.AddWithValue("@Sender_ID"      , Sender_ID);
                sc.Parameters.AddWithValue("@Pay_ID"         , Pay_ID);
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }

        public void Update_MicroUsers_Notification(int MicroProject_ID, string Date, string Body, string P_Name, int Pay_ID, string Seen)
        {
            //save null if no MicroProject_id
            object MP_ID = (MicroProject_ID == -1) ? (object)DBNull.Value : MicroProject_ID;

            Program.buildConnection();
            string condition = " where 1 ";
            string query = "update `user_notification` set `Seen` = @Seen ";
            if (MicroProject_ID != -1)
                condition += " and `MicroProject_ID` = @MicroProject_ID ";
            if (Date != "")
                condition += " and `Date` = @Date ";
            if (Body != "")
                condition += " and `Body` like @Body ";
            if (P_Name != "")
                condition += " and `P_Name` like @P_Name ";
            if (Pay_ID != -1)
                condition += " and `Pay_ID` = @Pay_ID ";

            query += condition;
            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@MicroProject_ID", MP_ID);
                sc.Parameters.AddWithValue("@Date", Date);
                sc.Parameters.AddWithValue("@Body", Body);
                sc.Parameters.AddWithValue("@P_Name", P_Name);
                sc.Parameters.AddWithValue("@Pay_ID", Pay_ID);
                sc.Parameters.AddWithValue("@Seen", Seen);
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }

        public void Delete_Notification(int MicroProject_ID, string Date, string Body, string P_Name, int Pay_ID)
        {

            Program.buildConnection();
            string condition = " where 1 ";
            string query = " Delete from `user_notification` ";
            if (MicroProject_ID != -1)
                condition += " and `P_Name` = @P_Name ";
            if (MicroProject_ID != -1)
                condition += " and `MicroProject_ID` = @MicroProject_ID ";
            if (Date != "")
                condition += " and `Date` = @Date ";
            if (Body != "")
                condition += " and `Body` = @Body "; 
            if (Pay_ID != -1)
                condition += " and `Pay_ID` = @Pay_ID ";

            query += condition;
            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@MicroProject_ID", MicroProject_ID);
                sc.Parameters.AddWithValue("@P_Name", P_Name);
                if (Date != "")   sc.Parameters.AddWithValue("@Date", Date);
                if (Body != "")   sc.Parameters.AddWithValue("@Body", Body); 
                if (Pay_ID != -1) sc.Parameters.AddWithValue("@Pay_ID", Pay_ID);
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        } 

        public void Update_NotificationWithPaymentID(int Pay_ID, string Body, string Date, string Seen)
        {

            Program.buildConnection();
            string query = "update `user_notification` set `Seen` =@Seen ";
            if (Date != "") query += " ,`Date` = @Date ";
            if (Body != "") query += " ,`Body` = @Body ";

            query += " where `Pay_ID` = @Pay_ID ";
            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@Pay_ID", Pay_ID);
                sc.Parameters.AddWithValue("@Date", Date);
                sc.Parameters.AddWithValue("@Body", Body);
                sc.Parameters.AddWithValue("@Seen", Seen);

                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }

        public void Update_NotificationW_ExpiredDateOfExeFile(int ExeFileID, string Date, int Sender_ID)
        {

            Program.buildConnection();
            string query = "update `user_notification` set " +
                         " Date = @Date " +
                         ",Sender_ID = @Sender_ID " +
                         " where `Body` like N'الملف التنفيذي' and `Pay_ID` = @ExeFileID ";
            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@ExeFileID", ExeFileID);
                sc.Parameters.AddWithValue("@Date", Date);
                sc.Parameters.AddWithValue("@Sender_ID", Sender_ID);

                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
          
        public void Update_UserNotification(int MicroProject_ID, int User_ID)
        {

            Program.buildConnection();
            string query = " update `user_notification` set `Seen` = 1 where `MicroProject_ID` = @MicroProject_ID ";
            if (User_ID != -1)
                query += " and `User_ID` = @User_ID ";

            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@User_ID", User_ID);
                sc.Parameters.AddWithValue("@MicroProject_ID", MicroProject_ID);

                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }

        public void Update_Notification_Note(string ID, string Note)
        {

            Program.buildConnection();
            string query = "update `user_notification` set `Note` = @Note where `ID` = @ID ;";

            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@ID", ID);
                sc.Parameters.AddWithValue("@Note", Note);

                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }

        public bool Has_Notifications(int MicroProject_ID, string Date, string Body, string P_Name, int Pay_ID, string Seen)
        {
            Program.buildConnection();
            string condition = " where 1 ";
            string query = "select count(*) from `user_notification` ";
            if (Seen != "")
                condition += " and `Seen` = @Seen ";
            if (MicroProject_ID != -1)
                condition += " and `MicroProject_ID` = @MicroProject_ID ";
            if (Date != "")
                condition += " and `Date` = @Date ";
            if (Body != "")
                condition += " and `Body` like @Body ";
            if (P_Name != "")
                condition += " and `P_Name` like @P_Name ";
            if (Pay_ID != -1)
                condition += " and `Pay_ID` = @Pay_ID ";

            query += condition;
            query += " GROUP BY user_notification.MicroProject_ID;";

            int count = 0;
            using (var sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.Parameters.AddWithValue("@MicroProject_ID", MicroProject_ID);
                sc.Parameters.AddWithValue("@Date", Date);
                sc.Parameters.AddWithValue("@Body", Body);
                sc.Parameters.AddWithValue("@P_Name", P_Name);
                sc.Parameters.AddWithValue("@Pay_ID", Pay_ID);
                sc.Parameters.AddWithValue("@Seen", Seen);
                var val = sc.ExecuteScalar();
                Program.MyConn.Close();
                if (val == null || val == DBNull.Value) return false;
                int.TryParse(val.ToString(), out count);
                if (count == 0) return false;
                else return true;
            }
        }

        public DataTable Select_VisitNotifications(string month, string year, string V_Kind, string V_number, string projectArea, string Type_ID, string seen)
        { 
            var q = @"select user_notification.`ID` as 'ID' 
 , user_notification.`MicroProject_ID` as 'رقم المشروع' 
 , MP.MP_Name as 'المشروع' 
 , user_notification.`P_Name` as 'المستفيد'
 , state.Name_ar as 'حالة المشروع'
 , donor.Name_abb as 'الممول'
 , microprojecttype.Name as 'نوع المشروع'

 , user_notification.`Body` as 'نوع الزيارة'
 , user_notification.`Date` as 'التاريخ'
 
 , h_street.Name as 'منطقة السكن' 
 , w_street.Name 'منطقة المشروع'
 , (select group_concat(P_Mobile) from person where person.P_ID = PMP.Person_ID limit 1) 'الموبايل'
 
 , (select Pay_DueDate from payment left join loan on payment.Loan_ID = loan.Loan_ID where Pay_IsPaid like 'Not Paid' and loan.MicroProject_ID = MP.MP_ID order by Pay_DueDate Desc limit 1) 'تاريخ الدفعة المستحقة'
 
 , '' as 'حالة الزيارة'

 , user_notification.Note as 'ملاحظات'
 , user_notification.Pay_ID 
 
 from `user_notification` 
 left join `microproject` MP on MP.MP_ID = user_notification.MicroProject_ID
 left join `person_microproject` PMP on MP.MP_ID = PMP.MicroProject_ID
 left join `person` on person.P_ID = PMP.Person_ID
 LEFT JOIN `street` h_street on person.Street_ID = h_street.ID 
 LEFT join `street` w_street on w_street.ID = MP.MP_Street_ID 
 LEFT join `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID 
 LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
 Left Join `donor` on donor.ID = MP.MP_Donor
 LEFT JOIN `state` on state.ID = mps.State_ID ";

            var condition = " where Current_State = 1 " +
                " and `Pay_ID` = -21 " +
                " and `User_ID` is NULL ";
                // " and `User_ID` =  (select UserID from user where IsME = 1 limit 1) "; //28
            if (month != "")     condition += " and Month(user_notification.`Date`) in (" + month + ")";
            if (year != "")      condition += " and Year(user_notification.`Date`) like " + year;
            if (V_Kind != "")    condition += " and (Body like '%-" + V_Kind + "' OR Body like '%-" + V_Kind + " (Solar)')";
            if (V_number == "M4") condition += " and (Body like 'Visit M4-%' OR Body like 'Visit MFinal-%')";
            else if (V_number != "") condition += " and Body like 'Visit " + V_number + "-%'";
            if (Type_ID != "")   condition += " and MP_Type_ID = " + Type_ID + " ";
            if (seen != "")      condition += " and Seen = " + seen;
            
            using(MySqlConnection connection=new MySqlConnection(Program.ConnectionString))
            {
                connection.Open();
                q += condition + KoboProductionSchedule.ActiveReminderCondition(connection, null) +
                    " GROUP BY user_notification.ID ORDER BY user_notification.`Date` asc ";
                DataTable dt = new DataTable();
                using (var command = new MySqlCommand(q, connection))
                using (var adapter = new MySqlDataAdapter(command))
                    adapter.Fill(dt);
                if(dt.Columns.Contains("حالة الزيارة")) KoboVisitCompletion.PopulateStates(connection,dt);
                if (!string.IsNullOrEmpty(projectArea))
                    for (int i = dt.Rows.Count - 1; i >= 0; i--)
                        if (!string.Equals(dt.Rows[i]["منطقة المشروع"].ToString(), projectArea, StringComparison.Ordinal))
                            dt.Rows.RemoveAt(i);
                return dt;
            }
        }
         
    }
}
