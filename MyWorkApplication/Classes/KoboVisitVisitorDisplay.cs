using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace MyWorkApplication.Classes
{
    public static class KoboVisitVisitorDisplay
    {
        public static bool Bind(int visitId, params ComboBox[] controls)
        {
            return BindTable(visitId, "visit", controls);
        }

        public static bool BindMonitoring(int visitId, TextBox notes, params ComboBox[] controls)
        {
            using (MySqlConnection connection = new MySqlConnection(Program.ConnectionString))
            using (MySqlCommand command = new MySqlCommand(@"SELECT Raw_JSON FROM kobo_submission
WHERE Local_Table_Name = 'mevisit' AND Local_Record_ID = @id
ORDER BY Kobo_Submission_Time DESC, ID DESC LIMIT 1", connection))
            {
                connection.Open();
                command.Parameters.AddWithValue("@id", visitId);
                object raw;
                try { raw = command.ExecuteScalar(); }
                catch (MySqlException ex) { if (ex.Number == 1146) return false; throw; }
                if (raw == null || raw == DBNull.Value) return false;
                if (string.IsNullOrWhiteSpace(notes.Text)) notes.Text = KoboMonitoringImporter.ParseSubmission(raw.ToString()).ToString();
                notes.ReadOnly = true;
            }
            BindTable(visitId, "mevisit", controls);
            return true;
        }

        public static void PopulateMonitoring(int visitId, Control root, TextBox profit, Label total)
        {
            using (MySqlConnection connection = new MySqlConnection(Program.ConnectionString))
            {
                connection.Open();
                System.Data.DataTable state = KoboMonitoringImporter.Query(connection, null, @"SELECT r.Legacy_Profit_Known,r.Legacy_Answers_Complete,v.Profit,v.Result
FROM kobo_monitoring_record r JOIN mevisit v ON v.ID=r.Legacy_Visit_ID WHERE v.ID=@id", "@id", visitId);
                profit.Text = state.Rows.Count == 1 && Convert.ToBoolean(state.Rows[0]["Legacy_Profit_Known"]) ? state.Rows[0]["Profit"].ToString() : "";
                total.Text = state.Rows.Count == 1 && Convert.ToBoolean(state.Rows[0]["Legacy_Answers_Complete"])
                    ? "المجموع = " + state.Rows[0]["Result"] : "التقييم غير مكتمل وفق أسئلة النموذج القديم";
                System.Data.DataTable answers = KoboMonitoringImporter.Query(connection, null, @"SELECT v.Question_ID,a.Name,v.Notes FROM mevisit_answer v
JOIN meanswer a ON a.ID=v.Answer_ID AND a.Question_ID=v.Question_ID WHERE v.Visit_ID=@id", "@id", visitId);
                PopulateAnswers(root, answers);
            }
        }

        private static void PopulateAnswers(Control root, System.Data.DataTable answers)
        {
            int question = -1;
            foreach (Control control in root.Controls)
            {
                int id;
                if (control is Label && control.Name.Contains("id") && int.TryParse(control.Text, out id)) question = id;
            }
            foreach (Control control in root.Controls)
            {
                RadioButton radio = control as RadioButton;
                if (radio != null)
                {
                    radio.Checked = false;
                    foreach (System.Data.DataRow answer in answers.Rows)
                        if (Convert.ToInt32(answer["Question_ID"]) == question && radio.Text == answer["Name"].ToString()) radio.Checked = true;
                    radio.Enabled = false;
                }
                if (question > 0 && control is TextBox)
                {
                    control.Text = "";
                    foreach (System.Data.DataRow answer in answers.Rows)
                        if (Convert.ToInt32(answer["Question_ID"]) == question) control.Text = answer["Notes"].ToString();
                    ((TextBox)control).ReadOnly = true;
                }
                if (control.HasChildren) PopulateAnswers(control, answers);
            }
        }

        public static void RestoreMonitoringInputs(Control root)
        {
            bool question = false;
            foreach (Control label in root.Controls) if (label is Label && label.Name.Contains("id")) question = true;
            foreach (Control control in root.Controls)
            {
                if (control is RadioButton) control.Enabled = true;
                if (question && control is TextBox) ((TextBox)control).ReadOnly = false;
                if (control.HasChildren) RestoreMonitoringInputs(control);
            }
        }

        private static bool BindTable(int visitId, string table, ComboBox[] controls)
        {
            List<string> names = new List<string>();
            using (MySqlConnection connection = new MySqlConnection(Program.ConnectionString))
            {
                connection.Open();
                using (MySqlCommand command = new MySqlCommand(@"SELECT v.`Display_Name`
FROM `kobo_visit_visitor` v
WHERE v.`Submission_ID` = (
  SELECT s.`ID` FROM `kobo_submission` s
  WHERE s.`Local_Table_Name` = @Table AND s.`Local_Record_ID` = @Visit_ID
    AND (s.`Kobo_Is_Deleted` = 0 OR @Table = 'mevisit')
    AND EXISTS (SELECT 1 FROM `kobo_visit_visitor` names WHERE names.`Submission_ID` = s.`ID`)
  ORDER BY s.`Kobo_Submission_Time` DESC, s.`ID` DESC LIMIT 1
)
ORDER BY v.`Visitor_Order`", connection))
                {
                    command.Parameters.AddWithValue("@Visit_ID", visitId);
                    command.Parameters.AddWithValue("@Table", table);
                    try
                    {
                        using (MySqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                                names.Add(reader["Display_Name"].ToString());
                        }
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1146)
                            return false;
                        throw;
                    }
                }
            }
            if (names.Count == 0)
                return false;

            BindNames(names, controls);
            return true;
        }

        private static void BindNames(List<string> names, ComboBox[] controls)
        {
            string[] slots = GetDisplaySlots(names, controls.Length);
            for (int i = 0; i < controls.Length; i++)
            {
                controls[i].DataSource = null;
                controls[i].Items.Clear();
                controls[i].Text = "";
                if (!string.IsNullOrEmpty(slots[i]))
                {
                    controls[i].Items.Add(slots[i]);
                    controls[i].SelectedIndex = 0;
                }
                controls[i].Enabled = false;
            }
        }

        public static string[] GetDisplaySlots(List<string> names, int count)
        {
            string[] slots = new string[count];
            if (count == 0)
                return slots;
            for (int i = 0; i < names.Count; i++)
            {
                int slot = Math.Min(i, count - 1);
                slots[slot] = string.IsNullOrEmpty(slots[slot]) ? names[i] : slots[slot] + "، " + names[i];
            }
            return slots;
        }
    }
}
