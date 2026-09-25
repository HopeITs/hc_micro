using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.ExtendedProperties;
using DocumentFormat.OpenXml.Spreadsheet;
using MySql.Data.MySqlClient;
using System;
using System.Data;
using static Google.Protobuf.WireFormat;
using System.Windows.Controls.Primitives;
using DataTable = System.Data.DataTable;

namespace MyWorkApplication.Classes
{
    public class CheckList
    {
        string query, condition, Ordered_By, log_query;
        MySqlCommand sc;

        public void Insert_NewChecklist(int Person_ID
                    , string HVisit_Date, string HVisit_Time, string HVisit_Notes, string isHVisited
                    , string PVisit_Date, string PVisit_Time, string PVisit_Notes, string isPVisited
                    , string VisitsReport, string Team_Date, string Commity_Date, string Notes
            , int H_visitor_id1, int H_visitor_id2, int P_visitor_id1, int P_visitor_id2
            , string NeedProTest, string NeedProTestNote
                     , string HasProTest  , string ProTest_Date, string ProTest_Note, string ProTest_Result
                     , string HasProTrain , string ProTrain_Trainer, string ProTrain_Place
                     , string ProTrain_BDate, string ProTrain_EDate, string ProTrain_Note, string ProTrain_Result
                     , string HasMngTrain , string MngTrain_Trainer, string MngTrain_Place, string MngTrain_Date, string MngTrain_Result
            , int ProTest_User_ID
            , string HasRejectMsg, string RejectMsg_Date
            , int RejectMsgSender_id
            )
        {
            using (var command = BuildChecklistCommand(false, Person_ID, HVisit_Date, HVisit_Time, HVisit_Notes,
                isHVisited, PVisit_Date, PVisit_Time, PVisit_Notes, isPVisited,
                VisitsReport, Team_Date, Commity_Date, Notes, H_visitor_id1,
                H_visitor_id2, P_visitor_id1, P_visitor_id2, NeedProTest, NeedProTestNote,
                HasProTest, ProTest_Date, ProTest_Note, ProTest_Result, HasProTrain,
                ProTrain_Trainer, ProTrain_Place, ProTrain_BDate, ProTrain_EDate, ProTrain_Note,
                ProTrain_Result, HasMngTrain, MngTrain_Trainer, MngTrain_Place, MngTrain_Date,
                MngTrain_Result, ProTest_User_ID, HasRejectMsg, RejectMsg_Date, RejectMsgSender_id))
                ExecuteChecklistCommand(command);
        }
        public void Update_NewChecklist(int Person_ID
                    , string HVisit_Date, string HVisit_Time, string HVisit_Notes, string isHVisited
                    , string PVisit_Date, string PVisit_Time, string PVisit_Notes, string isPVisited
                    , string VisitsReport, string Team_Date, string Commity_Date, string Notes
            , int H_visitor_id1, int H_visitor_id2, int P_visitor_id1, int P_visitor_id2
            , string NeedProTest, string NeedProTestNote
                     , string HasProTest  , string ProTest_Date, string ProTest_Note, string ProTest_Result
                     , string HasProTrain , string ProTrain_Trainer, string ProTrain_Place
                     , string ProTrain_BDate, string ProTrain_EDate, string ProTrain_Note, string ProTrain_Result
                     , string HasMngTrain , string MngTrain_Trainer, string MngTrain_Place, string MngTrain_Date, string MngTrain_Result
            , int ProTest_User_ID
            , string HasRejectMsg, string RejectMsg_Date
            , int RejectMsgSender_id
            )
        {
            using (var command = BuildChecklistCommand(true, Person_ID, HVisit_Date, HVisit_Time, HVisit_Notes,
                isHVisited, PVisit_Date, PVisit_Time, PVisit_Notes, isPVisited,
                VisitsReport, Team_Date, Commity_Date, Notes, H_visitor_id1,
                H_visitor_id2, P_visitor_id1, P_visitor_id2, NeedProTest, NeedProTestNote,
                HasProTest, ProTest_Date, ProTest_Note, ProTest_Result, HasProTrain,
                ProTrain_Trainer, ProTrain_Place, ProTrain_BDate, ProTrain_EDate, ProTrain_Note,
                ProTrain_Result, HasMngTrain, MngTrain_Trainer, MngTrain_Place, MngTrain_Date,
                MngTrain_Result, ProTest_User_ID, HasRejectMsg, RejectMsg_Date, RejectMsgSender_id))
                ExecuteChecklistCommand(command);
        }

        // Keep user-entered text separate from SQL, including quotes and backslashes.
        private static MySqlCommand BuildChecklistCommand(bool update, int Person_ID
                    , string HVisit_Date, string HVisit_Time, string HVisit_Notes, string isHVisited
                    , string PVisit_Date, string PVisit_Time, string PVisit_Notes, string isPVisited
                    , string VisitsReport, string Team_Date, string Commity_Date, string Notes
            , int H_visitor_id1, int H_visitor_id2, int P_visitor_id1, int P_visitor_id2
            , string NeedProTest, string NeedProTestNote
                     , string HasProTest  , string ProTest_Date, string ProTest_Note, string ProTest_Result
                     , string HasProTrain , string ProTrain_Trainer, string ProTrain_Place
                     , string ProTrain_BDate, string ProTrain_EDate, string ProTrain_Note, string ProTrain_Result
                     , string HasMngTrain , string MngTrain_Trainer, string MngTrain_Place, string MngTrain_Date, string MngTrain_Result
            , int ProTest_User_ID
            , string HasRejectMsg, string RejectMsg_Date
            , int RejectMsgSender_id
            )
        {
            var command = new MySqlCommand(update
                ? @"UPDATE `checklist` SET `HasHomeVisit` = @isHVisited,
                    `HVisit_Date` = @HVisit_Date,
                    `HVisit_Time` = @HVisit_Time,
                    `HVisit_Visitor1_ID` = @H_visitor_id1,
                    `HVisit_Visitor2_ID` = @H_visitor_id2,
                    `HVisit_Note` = @HVisit_Notes,
                    `HasProjectVisit` = @isPVisited,
                    `PVisit_Date` = @PVisit_Date,
                    `PVisit_Time` = @PVisit_Time,
                    `PVisit_Visitor1_ID` = @P_visitor_id1,
                    `PVisit_Visitor2_ID` = @P_visitor_id2,
                    `PVisit_Note` = @PVisit_Notes,
                    `VisitsReport` = @VisitsReport,
                    `NeedProTest` = @NeedProTest,
                    `NeedProTest_Note` = @NeedProTestNote,
                    `HasProTest` = @HasProTest,
                    `ProTest_Date` = @ProTest_Date,
                    `ProTest_Note` = @ProTest_Note,
                    `ProTest_User_ID` = @ProTest_User_ID,
                    `ProTest_Result` = @ProTest_Result,
                    `HasProTrain` = @HasProTrain,
                    `ProTrain_Trainer` = @ProTrain_Trainer,
                    `ProTrain_Place` = @ProTrain_Place,
                    `ProTrain_BDate` = @ProTrain_BDate,
                    `ProTrain_EDate` = @ProTrain_EDate,
                    `ProTrain_Note` = @ProTrain_Note,
                    `ProTrain_Result` = @ProTrain_Result,
                    `HasMngTrain` = @HasMngTrain,
                    `MngTrain_Trainer` = @MngTrain_Trainer,
                    `MngTrain_Place` = @MngTrain_Place,
                    `MngTrain_Date` = @MngTrain_Date,
                    `MngTrain_Result` = @MngTrain_Result,
                    `Notes` = @Notes,
                    `TeamDate` = @Team_Date,
                    `CommityDate` = @Commity_Date,
                    `RejectMsg` = @HasRejectMsg,
                    `RejectMsgDate` = @RejectMsg_Date,
                    `RejectMsgSender_ID` = @RejectMsgSender_id WHERE `Person_ID` = @Person_ID;"
                : @"INSERT INTO `checklist` (`Person_ID`, `HasHomeVisit`, `HVisit_Date`, `HVisit_Time`, `HVisit_Visitor1_ID`, `HVisit_Visitor2_ID`, `HVisit_Note`, `HasProjectVisit`, `PVisit_Date`, `PVisit_Time`, `PVisit_Visitor1_ID`, `PVisit_Visitor2_ID`, `PVisit_Note`, `VisitsReport`, `NeedProTest`, `NeedProTest_Note`, `HasProTest`, `ProTest_Date`, `ProTest_Note`, `ProTest_User_ID`, `ProTest_Result`, `HasProTrain`, `ProTrain_Trainer`, `ProTrain_Place`, `ProTrain_BDate`, `ProTrain_EDate`, `ProTrain_Note`, `ProTrain_Result`, `HasMngTrain`, `MngTrain_Trainer`, `MngTrain_Place`, `MngTrain_Date`, `MngTrain_Result`, `Notes`, `TeamDate`, `CommityDate`, `RejectMsg`, `RejectMsgDate`, `RejectMsgSender_ID`) VALUES (@Person_ID, @isHVisited, @HVisit_Date, @HVisit_Time, @H_visitor_id1, @H_visitor_id2, @HVisit_Notes, @isPVisited, @PVisit_Date, @PVisit_Time, @P_visitor_id1, @P_visitor_id2, @PVisit_Notes, @VisitsReport, @NeedProTest, @NeedProTestNote, @HasProTest, @ProTest_Date, @ProTest_Note, @ProTest_User_ID, @ProTest_Result, @HasProTrain, @ProTrain_Trainer, @ProTrain_Place, @ProTrain_BDate, @ProTrain_EDate, @ProTrain_Note, @ProTrain_Result, @HasMngTrain, @MngTrain_Trainer, @MngTrain_Place, @MngTrain_Date, @MngTrain_Result, @Notes, @Team_Date, @Commity_Date, @HasRejectMsg, @RejectMsg_Date, @RejectMsgSender_id);");
            command.Parameters.AddWithValue("@Person_ID", Person_ID);
            command.Parameters.AddWithValue("@isHVisited", (isHVisited ?? string.Empty));
            command.Parameters.AddWithValue("@HVisit_Date", (string.IsNullOrEmpty(HVisit_Date) ? (object)DBNull.Value : HVisit_Date));
            command.Parameters.AddWithValue("@HVisit_Time", (HVisit_Time ?? string.Empty));
            command.Parameters.AddWithValue("@H_visitor_id1", (H_visitor_id1 == -1 ? (object)DBNull.Value : H_visitor_id1));
            command.Parameters.AddWithValue("@H_visitor_id2", (H_visitor_id2 == -1 ? (object)DBNull.Value : H_visitor_id2));
            command.Parameters.AddWithValue("@HVisit_Notes", (HVisit_Notes ?? string.Empty));
            command.Parameters.AddWithValue("@isPVisited", (isPVisited ?? string.Empty));
            command.Parameters.AddWithValue("@PVisit_Date", (string.IsNullOrEmpty(PVisit_Date) ? (object)DBNull.Value : PVisit_Date));
            command.Parameters.AddWithValue("@PVisit_Time", (PVisit_Time ?? string.Empty));
            command.Parameters.AddWithValue("@P_visitor_id1", (P_visitor_id1 == -1 ? (object)DBNull.Value : P_visitor_id1));
            command.Parameters.AddWithValue("@P_visitor_id2", (P_visitor_id2 == -1 ? (object)DBNull.Value : P_visitor_id2));
            command.Parameters.AddWithValue("@PVisit_Notes", (PVisit_Notes ?? string.Empty));
            command.Parameters.AddWithValue("@VisitsReport", (VisitsReport ?? string.Empty));
            command.Parameters.AddWithValue("@NeedProTest", (NeedProTest ?? string.Empty));
            command.Parameters.AddWithValue("@NeedProTestNote", (NeedProTestNote ?? string.Empty));
            command.Parameters.AddWithValue("@HasProTest", (HasProTest ?? string.Empty));
            command.Parameters.AddWithValue("@ProTest_Date", (string.IsNullOrEmpty(ProTest_Date) ? (object)DBNull.Value : ProTest_Date));
            command.Parameters.AddWithValue("@ProTest_Note", (ProTest_Note ?? string.Empty));
            command.Parameters.AddWithValue("@ProTest_User_ID", (ProTest_User_ID == -1 ? (object)DBNull.Value : ProTest_User_ID));
            command.Parameters.AddWithValue("@ProTest_Result", (ProTest_Result ?? string.Empty));
            command.Parameters.AddWithValue("@HasProTrain", (HasProTrain ?? string.Empty));
            command.Parameters.AddWithValue("@ProTrain_Trainer", (ProTrain_Trainer ?? string.Empty));
            command.Parameters.AddWithValue("@ProTrain_Place", (ProTrain_Place ?? string.Empty));
            command.Parameters.AddWithValue("@ProTrain_BDate", (string.IsNullOrEmpty(ProTrain_BDate) ? (object)DBNull.Value : ProTrain_BDate));
            command.Parameters.AddWithValue("@ProTrain_EDate", (string.IsNullOrEmpty(ProTrain_EDate) ? (object)DBNull.Value : ProTrain_EDate));
            command.Parameters.AddWithValue("@ProTrain_Note", (ProTrain_Note ?? string.Empty));
            command.Parameters.AddWithValue("@ProTrain_Result", (ProTrain_Result ?? string.Empty));
            command.Parameters.AddWithValue("@HasMngTrain", (HasMngTrain ?? string.Empty));
            command.Parameters.AddWithValue("@MngTrain_Trainer", (MngTrain_Trainer ?? string.Empty));
            command.Parameters.AddWithValue("@MngTrain_Place", (MngTrain_Place ?? string.Empty));
            command.Parameters.AddWithValue("@MngTrain_Date", (string.IsNullOrEmpty(MngTrain_Date) ? (object)DBNull.Value : MngTrain_Date));
            command.Parameters.AddWithValue("@MngTrain_Result", (MngTrain_Result ?? string.Empty));
            command.Parameters.AddWithValue("@Notes", (Notes ?? string.Empty));
            command.Parameters.AddWithValue("@Team_Date", (string.IsNullOrEmpty(Team_Date) ? (object)DBNull.Value : Team_Date));
            command.Parameters.AddWithValue("@Commity_Date", (string.IsNullOrEmpty(Commity_Date) ? (object)DBNull.Value : Commity_Date));
            command.Parameters.AddWithValue("@HasRejectMsg", (HasRejectMsg ?? string.Empty));
            command.Parameters.AddWithValue("@RejectMsg_Date", (string.IsNullOrEmpty(RejectMsg_Date) ? (object)DBNull.Value : RejectMsg_Date));
            command.Parameters.AddWithValue("@RejectMsgSender_id", (RejectMsgSender_id == -1 ? (object)DBNull.Value : RejectMsgSender_id));
            return command;
        }

        private static long ExecuteChecklistCommand(MySqlCommand command)
        {
            Program.buildConnection();
            try
            {
                command.Connection = Program.MyConn;
                using (var transaction = Program.MyConn.BeginTransaction())
                {
                    command.Transaction = transaction;
                    command.ExecuteNonQuery();
                    long insertedId = command.LastInsertedId;
                    transaction.Commit();
                    return insertedId;
                }
            }
            finally
            {
                Program.MyConn.Close();
            }
        }
        public void Delete_NewChecklist(int Person_ID)
        {
            query = "DELETE FROM `checklist` where `Person_ID` = " + Person_ID + ";";
            Program.buildConnection();
            using (MySqlCommand sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }


        #region checklist members
        public int Insert_Checklist_Members(int Person_ID
            , int Member_ID, int Opinion, string Notes, string NameNotes, string RoleNotes, string Location)
        {
            using (var command = BuildChecklistMemberCommand(false, Person_ID, Member_ID, Opinion,
                Notes, NameNotes, RoleNotes, Location))
                return checked((int)ExecuteChecklistCommand(command));
        }

        public void Update_Checklist_Members(int Row_ID
            , int Member_ID, int Opinion, string Notes, string NameNotes, string RoleNotes)
        {
            using (var command = BuildChecklistMemberCommand(true, Row_ID, Member_ID, Opinion,
                Notes, NameNotes, RoleNotes, null))
                ExecuteChecklistCommand(command);
        }

        private static MySqlCommand BuildChecklistMemberCommand(bool update, int id,
            int memberId, int opinion, string notes, string nameNotes, string roleNotes, string location)
        {
            var command = new MySqlCommand(update
                ? @"UPDATE `person_checklistmembers` SET `Member_ID` = @Member_ID, `Opinion` = @Opinion,
                    `Notes` = @Notes, `NameNotes` = @NameNotes, `RoleNotes` = @RoleNotes,
                    `created_at` = @CreatedAt WHERE `ID` = @ID;"
                : @"INSERT INTO `person_checklistmembers`
                    (`Member_ID`, `Opinion`, `Notes`, `NameNotes`, `RoleNotes`, `Location`, `created_at`, `Person_ID`)
                    VALUES (@Member_ID, @Opinion, @Notes, @NameNotes, @RoleNotes, @Location, @CreatedAt, @ID);");
            command.Parameters.AddWithValue("@ID", id);
            command.Parameters.AddWithValue("@Member_ID", memberId);
            command.Parameters.AddWithValue("@Opinion", opinion);
            command.Parameters.AddWithValue("@Notes", notes ?? string.Empty);
            command.Parameters.AddWithValue("@NameNotes", nameNotes ?? string.Empty);
            command.Parameters.AddWithValue("@RoleNotes", roleNotes ?? string.Empty);
            command.Parameters.AddWithValue("@CreatedAt", DateTime.Now);
            if (!update)
                command.Parameters.AddWithValue("@Location", location ?? string.Empty);
            return command;
        }
        public void Delete_Checklist_Members(int Row_ID)
        {
            query = " START TRANSACTION;";
            query += "DELETE from person_checklistmembers where `ID` = " + Row_ID + ";";
            query += " COMMIT;";

            Program.buildConnection();
            using (MySqlCommand sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        public void Delete_All_Checklist_Members(int Person_ID)
        {
            query = " START TRANSACTION;";
            query += "DELETE from person_checklistmembers where `Person_ID` = " + Person_ID + ";";
            query += " COMMIT;";

            Program.buildConnection();
            using (MySqlCommand sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        #endregion

        #region members
        public DataTable Select_Members(string Member_ID, string Type)
        {
            query = @"select checklist_member.ID as 'ID'
, checklist_member.Name as 'Name'
, checklist_member.Position_ID as 'Position_ID'  
, checklist_position.Name as 'Position'
, checklist_position.Type as 'Type'
, checklist_member.IsActive as 'IsActive'

 from checklist_member 
 left JOIN checklist_position on checklist_member.Position_ID = checklist_position.ID ";
            condition = " where 1";

            //if (isActive) //false to bring all members
            //    condition += " and IsActive = 1 ";
            if (Member_ID != "")
                condition += " and checklist_member.ID = " + Member_ID + " ";
            if (Type != "")
                condition += " and checklist_position.Type like '" + Type + "' ";

            Ordered_By = " ORDER BY IsActive DESC,checklist_member.Name ASC;";

            query += condition;
            query += Ordered_By;

            Program.buildConnection();
            sc = new MySqlCommand(query, Program.MyConn);
            MySqlDataAdapter da = new MySqlDataAdapter();
            DataSet ds = new DataSet();
            DataTable dt = new DataTable();
            da.SelectCommand = sc;
            da.Fill(ds);
            dt = ds.Tables[0];
            return dt;
        }
        public void Insert_Member(string Name, int Position_ID)
        {
            query = " START TRANSACTION;";
            query = " INSERT INTO `checklist_member`( `Name`, `Position_ID`) VALUES( N'" + Name + "'," + Position_ID + " );";
            query += " COMMIT;";
            Program.buildConnection();
            sc = new MySqlCommand(query, Program.MyConn);
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        public void Update_Member(int Member_ID, string Name, int Position_ID, string IsActive)
        {
            query = " START TRANSACTION;";
            query = " Update `checklist_member` set " +
                " Name = N'"        + Name + "'," +
                " Position_ID = "   + Position_ID + "," +
                " IsActive = "      + IsActive +  
                " Where ID = " + Member_ID + ";";
            query += " COMMIT;";
            Program.buildConnection();
            sc = new MySqlCommand(query, Program.MyConn);
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        public void Delete_Member(int Member_ID)
        {
            query = " START TRANSACTION;";
            query += "DELETE from checklist_member where `ID` = " + Member_ID + ";";
            query += " COMMIT;";

            Program.buildConnection();
            using (MySqlCommand sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        #endregion

        #region positions
        public DataTable Select_Positions(string Name, string Type)
        {
            query = @"select checklist_position.`ID`  
, checklist_position.`Name` as 'Name'
, checklist_position.`Type` 
 from checklist_position ";
            condition = " where 1";

            if (Type != "")
                condition += " and checklist_position.Type like '" + Type + "' ";
            if (Name != "")
                condition += " and checklist_position.Name like '" + Name + "' ";

            Ordered_By = " ORDER BY checklist_position.`Name` ASC ";

            query += condition;
            query += Ordered_By;

            Program.buildConnection();
            sc = new MySqlCommand(query, Program.MyConn);
            MySqlDataAdapter da = new MySqlDataAdapter();
            DataSet ds = new DataSet();
            DataTable dt = new DataTable();
            da.SelectCommand = sc;
            da.Fill(ds);
            dt = ds.Tables[0];
            return dt;
        }
        public void Insert_Position(string Name, string Type)
        {
            query = " START TRANSACTION;";
            query += "INSERT INTO `checklist_position`(`Name`, `Type`) VALUES (" +
                "N'" + Name + "','" + Type + "');";
            query += " COMMIT;";
            Program.buildConnection();
            sc = new MySqlCommand(query, Program.MyConn);
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        public void Update_Position(int ID, string Name)
        {
            query = " START TRANSACTION;";
            query += "Update `checklist_position` set " +
                " `Name` = '" + Name + "' " +
                " where ID = " + ID + ";";
            query += " COMMIT;";

            Program.buildConnection();
            using (MySqlCommand sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        public void Delete_Position(int Row_ID)
        {
            query = " START TRANSACTION;";
            query += "DELETE from checklist_position where `ID` = " + Row_ID + ";";
            query += " COMMIT;";

            Program.buildConnection();
            using (MySqlCommand sc = new MySqlCommand(query, Program.MyConn))
            {
                sc.ExecuteNonQuery();
                Program.MyConn.Close();
            }
        }
        #endregion

        public DataTable Print_Checklist_Procedure(string Person_ID)
        {
            Program.buildConnection();
            MySqlCommand sc = new MySqlCommand("print_checklist", Program.MyConn);
            sc.CommandType = CommandType.StoredProcedure;
            sc.Parameters.AddWithValue("@inPersonID", Person_ID);

            using (MySqlDataAdapter sda = new MySqlDataAdapter(sc))
            {
                DataTable dt = new DataTable();
                sda.Fill(dt);
                Program.MyConn.Close();
                return dt;
            }
        }

        internal string BuildChecklistReportQuery(string Person_ID, string cond, bool stateReason_IDs)
        {
            string query1 = @" SELECT PMP.MicroProject_ID as 'رقم المشروع'
 , GROUP_CONCAT(CONCAT(P_FirstName, ' ', P_LastName)) as 'المستفيد'
 , P.P_FatherName as 'اسم الأب'
 , P_FullName_en as 'Beneficiary Name'
 , career.Name as 'المهنة'
 , career.Name_en as 'Career'
 , C.Name as 'Category'
 , sub.Name as 'Sub Category'
 , microprojectsubtype.Name as 'SubType'
 , state.Name_ar as 'حالة المشروع'
 
 , PMP.P_WorkYears as 'عدد سنين الخبرة'

 , (CASE `HasHomeVisit` WHEN 1 THEN 'تمت' WHEN 0 THEN 'لم تتم' ELSE '' END) AS 'هل تمت زيارة منزل'
 , `HVisit_Date` AS 'تاريخ زيارة المنزل'
 , `HVisit_Time` AS 'ساعة زيارة المنزل'

 , IFNULL((SELECT cm.Name
           FROM checklist_member cm 
           WHERE cm.ID = checklist.HVisit_Visitor1_ID
           LIMIT 1),'') as 'الزائر1 / المنزل'

 , IFNULL((SELECT cm.Name
           FROM checklist_member cm 
           WHERE cm.ID = checklist.HVisit_Visitor2_ID
           LIMIT 1),'') as 'الزائر2 / المنزل'

 , `HVisit_Note` AS 'ملاحظات زيارة المنزل'

 , (CASE `HasProjectVisit` WHEN 1 THEN 'تمت' WHEN 0 THEN 'لم تتم' ELSE '' END) AS 'هل تمت زيارة المحل'
 , `PVisit_Date` AS 'تاريخ زيارة المحل'
 , `PVisit_Time` AS 'ساعة زيارة المحل'

 , IFNULL((SELECT cm.Name
           FROM checklist_member cm 
           WHERE cm.ID = checklist.PVisit_Visitor1_ID
           LIMIT 1),'') as 'الزائر1 / المحل'

 , IFNULL((SELECT cm.Name
           FROM checklist_member cm 
           WHERE cm.ID = checklist.HVisit_Visitor2_ID
           LIMIT 1),'') as 'الزائر2 / المحل'

 , `PVisit_Note` AS 'ملاحظات زيارة المحل'
 , `VisitsReport` AS 'تقرير الزيارات'

 , (CASE `NeedProTest` WHEN 1 THEN 'بحاجة' WHEN 0 THEN 'ليس بحاجة' ELSE '' END) AS 'هل يحتاج لفحص مهني'
 , `NeedProTest_Note` AS 'سبب الفحص'

 , (CASE `HasProTest` WHEN 1 THEN 'نعم' WHEN 0 THEN 'لا' ELSE '' END) AS 'هل تم الفحص المهني'
 , `ProTest_Date` AS 'تاريخ الفحص المهني'
 , `ProTest_Note` AS 'ملاحظات الفحص المهني'

 , IFNULL((SELECT user.UserName
           FROM `user`
           WHERE user.UserID = checklist.ProTest_User_ID
           LIMIT 1),'') as 'مراقب الفحص المهني'

 , `ProTest_Result` AS 'نتيجة الفحص المهني'

 , (CASE `HasProTrain` WHEN 1 THEN 'نعم' WHEN 0 THEN 'لا' ELSE '' END) AS 'هل لديه تدريب مهني'
 , `ProTrain_Trainer` AS 'المدرّب /مهني'
 , `ProTrain_Place`   AS 'مكان التدريب /مهني'
 , `ProTrain_BDate`   AS 'تاريخ بدء التدريب /مهني'
 , `ProTrain_EDate`   AS 'تاريخ انتهاء التدريب /مهني'
 , `ProTrain_Note`    AS 'ملاحظات التدريب /مهني'
 , `ProTrain_Result`  AS 'نتيجة التدريب /مهني'

 , (CASE `HasMngTrain` WHEN 1 THEN 'نعم' WHEN 0 THEN 'لا' ELSE '' END) AS 'هل لديه تدريب إداري'
 , `MngTrain_Trainer` AS 'المدرّب /إداري'
 , `MngTrain_Place`   AS 'مكان التدريب /إداري'
 , `MngTrain_Date`    AS 'تاريخ التدريب /إداري'
 , `MngTrain_Result`  AS 'نتيجة التدريب /إداري'

 , `Notes` AS 'ملاحظات عامة'

 , (CASE `RejectMsg` WHEN 1 THEN 'تم الارسال' WHEN 0 THEN 'لم يتم الارسال' ELSE '' END) AS 'رسالة الرفض'
 , `RejectMsgDate` AS 'تاريخ رسالة الرفض'

 , IFNULL((SELECT user.UserName
           FROM `user`
           WHERE user.UserID = checklist.RejectMsgSender_ID
           LIMIT 1),'') as 'مرسل رسالة الرفض' 
  
, (SELECT COUNT(ID)
    FROM `person_checklistmembers`
    WHERE person_checklistmembers.Person_ID = PMP.Person_ID
      AND Location LIKE 'k') as 'المفتاحيين (عدد)'
, IFNULL((SELECT GROUP_CONCAT(
        CONCAT(
            person_checklistmembers.NameNotes, ' - ',
            checklist_member.Name, ' - ',
            person_checklistmembers.RoleNotes, ' - ',
            REPLACE(person_checklistmembers.Notes, ' ', ' - '),
            person_checklistmembers.created_at
        ) SEPARATOR '\n' )
        FROM `person_checklistmembers`
        LEFT JOIN checklist_member ON person_checklistmembers.Member_ID = checklist_member.ID
        WHERE person_checklistmembers.Person_ID = PMP.Person_ID
          AND Location LIKE 'k'),'') as 'رأي المفتاحيين'

, `TeamDate` AS 'تاريخ اجتماع الفريق'

, (SELECT COUNT(ID)
    FROM `person_checklistmembers`
    WHERE person_checklistmembers.Person_ID = PMP.Person_ID
      AND Location LIKE 't') as 'الفريق (عدد)' 
, IFNULL((SELECT GROUP_CONCAT(CONCAT(checklist_member.Name, ' - '
         , (CASE person_checklistmembers.Opinion WHEN 0 THEN 'ضد' WHEN 1 THEN 'مع' ELSE '' END)
         , IF(person_checklistmembers.Notes = '','',' - ')
         , REPLACE(REPLACE(person_checklistmembers.Notes, ' ', ' '), ' ', ' '))
         SEPARATOR '\n')
         FROM `person_checklistmembers`
         LEFT JOIN checklist_member ON person_checklistmembers.Member_ID = checklist_member.ID
         WHERE person_checklistmembers.Person_ID = PMP.Person_ID
           AND Location LIKE 't'),'') as 'رأي الفريق'

, `CommityDate` AS 'تاريخ اجتماع اللجنة' 

, (SELECT COUNT(ID)
   FROM `person_checklistmembers`
   WHERE person_checklistmembers.Person_ID = PMP.Person_ID
     AND Location LIKE 'c') as 'اللجنة (عدد)'

, IFNULL((SELECT GROUP_CONCAT(CONCAT(checklist_member.Name, ' - '
        , (CASE person_checklistmembers.Opinion WHEN 0 THEN 'ضد' WHEN 1 THEN 'مع' ELSE '' END)
        , IF(person_checklistmembers.Notes = '','',' - ')
        , REPLACE(REPLACE(person_checklistmembers.Notes, ' ', ' '), ' ', ' '))
        SEPARATOR '\n')
        FROM `person_checklistmembers`
        LEFT JOIN checklist_member ON person_checklistmembers.Member_ID = checklist_member.ID
        WHERE person_checklistmembers.Person_ID = PMP.Person_ID
          AND Location LIKE 'c'),'') as 'رأي اللجنة' 

, (IFNULL(loss_Mark,0) + IFNULL(worktype_Mark,0) + IFNULL(maritalstatus_Mark,0) +  
   IFNULL(NumAtHome_Mark,0) + IFNULL(workerspersentage_Mark,0) + IFNULL(NumChildElder_Mark,0) +  
   IFNULL(illness_Mark,0) + IFNULL(homeassettype_Mark,0) + IFNULL(projectassettype_Mark,0) +  
   IFNULL(assets_Mark,0) + IFNULL(homepowersource_Mark,0)) AS 'TotalMarks' ";
 
            string StateReason_IDs_Q = @"  
, checklist.HVisit_Visitor1_ID , checklist.HVisit_Visitor2_ID
, checklist.PVisit_Visitor1_ID , checklist.PVisit_Visitor2_ID
, checklist.ProTest_User_ID    , checklist.RejectMsgSender_ID

, CONCAT('حالة المشروع: '
     , IF(state.Name_ar = '-','',state.Name_ar) 
     , IF(mps.Note = '' ,'' ,' - ') 
     , mps.Note
     , IF(MP.MP_Note = '' ,'' ,' - ') 
     , MP.MP_Note
 )  as 'State_Reason'  
"; 
            if (stateReason_IDs)
                query1 += StateReason_IDs_Q; 
             
            string from = @"FROM checklist 
 LEFT JOIN need_evaluation on need_evaluation.P_ID = checklist.Person_ID  
 LEFT JOIN person_microproject PMP on checklist.Person_ID = PMP.Person_ID
 LEFT JOIN microproject MP on MP.MP_ID = PMP.MicroProject_ID  
 LEFT JOIN person P on PMP.Person_ID = P.P_ID 
 LEFT JOIN category C on MP.Category_ID = C.ID 
 LEFT JOIN subcategory sub on MP.SubCategory_ID = sub.ID  
 LEFT JOIN career on MP.Career_ID = career.ID  
 LEFT JOIN microproject_state mps on mps.MicroProject_ID = MP.MP_ID
 LEFT JOIN state on state.ID = mps.State_ID 
 left join statereason on statereason.ID = mps.StateReason_ID  
 LEFT JOIN microprojectsubtype on microprojectsubtype.ID = MP.MP_SubType_ID ";
 
            string condition = " where Current_State = 1 and checklist.Person_ID = " + Person_ID;
            if (cond != "")
                condition = cond;

            string group_by = " Group By PMP.Person_ID order by PMP.MicroProject_ID Desc ";
             
            query1 += from + condition + group_by + ";";

            return query1;
        }

        public DataSet Get_NewChecklist(string Person_ID, string cond, bool stateReason_IDs)
        {
            string query1 = BuildChecklistReportQuery(Person_ID, cond, stateReason_IDs);

            // 
            string query2 = @"select person_checklistmembers.* 
,checklist_member.Name as 'Name'
,checklist_position.Type as 'Type'
,checklist_member.Position_ID as 'Position_ID' 
,checklist_position.Name as 'Position'  

from person_checklistmembers 
LEFT JOIN checklist_member on person_checklistmembers.Member_ID = checklist_member.ID
LEFT JOIN checklist_position on checklist_member.Position_ID = checklist_position.ID ";

            if (Person_ID != "")
                query2 += " where person_checklistmembers.Person_ID = " + Person_ID + ";";
            else query2 += ";";

                //
                string query3_from = " FROM need_evaluation ";
            if (Person_ID != "")
                query3_from += " WHERE P_ID = " + Person_ID ;
            
            string query3 = " SELECT 'الخسارات التي تعرّض لها المستفيد' AS 'المعيار', loss AS 'المؤشر', loss_Mark AS 'العلامة' ,P_ID " + query3_from
                + " UNION ALL SELECT 'طبيعة عمل المستفيد', worktype, worktype_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'الحالة الاجتماعية', maritalstatus, maritalstatus_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'عدد الافراد القاطنين في المنزل', NumAtHome, NumAtHome_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'عدد العاملين في المنزل أو مصدر الدخل', workerspersentage, workerspersentage_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'عدد الأطفال تحت 3 سنوات والمسنين فوق 70 سنة', NumChildElder, NumChildElder_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'حالات مرضية', illness, illness_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'ملكية المنزل', homeassettype, homeassettype_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'ملكية عقار المشروع', projectassettype, projectassettype_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'أملاك أو مصادر دخل أخرى', assets, assets_Mark ,P_ID " + query3_from
                + " UNION ALL SELECT 'هل يوجد مصدر للطاقة', homepowersource, homepowersource_Mark ,P_ID " + query3_from
                + " ORDER BY P_ID, المعيار ; ";
             

            query = query1 + query2 + query3;
            Program.buildConnection();
            MySqlDataAdapter Ad = new MySqlDataAdapter(query, Program.MyConn);
            DataSet ds = new DataSet();
            Ad.Fill(ds);
            Program.MyConn.Close();
            return ds;
        }
          
        //public DataSet Get_NeedEvaluation(string in_type, string in_ids)
        //{
        //    Program.buildConnection();
        //    MySqlCommand sc = new MySqlCommand("GetNeedEvaluation", Program.MyConn);
        //    sc.CommandType = CommandType.StoredProcedure;
        //    sc.Parameters.AddWithValue("@in_type", in_type);
        //    sc.Parameters.AddWithValue("@in_ids" , in_ids);

        //    using (MySqlDataAdapter sda = new MySqlDataAdapter(sc))
        //    {
        //        DataSet ds = new DataSet();
        //        sda.Fill(ds);
        //        Program.MyConn.Close();
        //        return ds;
        //    }
        //}
    }
}
