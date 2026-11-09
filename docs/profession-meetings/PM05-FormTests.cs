using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MySql.Data.MySqlClient;
using MyWorkApplication;
using PresentationControls;

internal static class PM05FormTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly List<string> Passed = new List<string>();
    private static Type program = typeof(ProfessionMeetings_Form).Assembly.GetType("MyWorkApplication.Program");
    private static object Field(object owner, string name) { return owner.GetType().GetField(name, Private).GetValue(owner); }
    private static void Set(object owner, string name, object value) { owner.GetType().GetField(name, Private).SetValue(owner, value); }
    private static object Call(object owner, string name, params object[] args)
    {
        try { return owner.GetType().GetMethod(name, Private).Invoke(owner, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
    }
    private static void Assert(string name, bool condition)
    {
        if (!condition) throw new InvalidOperationException(name);
        Passed.Add(name);
    }
    private static HashSet<int> Selected(ProfessionMeetings_Form form) { return (HashSet<int>)Field(form, "selectedCareerIds"); }
    private static CheckBoxComboBox Choices(ProfessionMeetings_Form form) { return (CheckBoxComboBox)Field(form, "professionCareer_comboBox"); }
    private static void Check(ProfessionMeetings_Form form, int id, bool value)
    {
        foreach (var item in Choices(form).CheckBoxItems)
        {
            var property = item.ComboBoxItem.GetType().GetProperty("Id");
            if (property != null && (int)property.GetValue(item.ComboBoxItem, null) == id)
            { item.Checked = value; return; }
        }
        throw new InvalidOperationException("Career not available: " + id);
    }
    private static string Scalar(string connection, string sql)
    {
        using (var conn = new MySqlConnection(connection))
        { conn.Open(); using (var command = new MySqlCommand(sql, conn)) return Convert.ToString(command.ExecuteScalar()); }
    }
    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs error) { Console.Error.WriteLine(error.ExceptionObject); };
        int result = 1;
        using (var host = new Form { ShowInTaskbar = false, Opacity = 0 })
        {
            host.Shown += delegate { result = RunTests(args); host.Close(); };
            Application.Run(host);
        }
        return result;
    }

    private static int RunTests(string[] args)
    {
        try
        {
            if (args.Length != 3 || !System.Text.RegularExpressions.Regex.IsMatch(args[0], "^pm04_rehearsal_[a-f0-9]{12}$"))
                throw new InvalidOperationException("Dedicated rehearsal database required");
            string connection = "Server=127.0.0.1;Port=33364;UserID=root;Database=" + args[0] + ";SslMode=none;Pooling=false;Charset=utf8mb4;";
            program.GetField("ConnectionString").SetValue(null, connection);
            program.GetField("userID").SetValue(null, 1);
            using (var form = new ProfessionMeetings_Form())
            {
                Call(form, "PopulateProfessionComboBox");
                Call(form, "ConfigureParticipantProjectGrids");
                Set(form, "userMode", true);
                Check(form, 1, true);
                ((ComboBox)Field(form, "professionSubCategory_comboBox")).SelectedValue = 2;
                Check(form, 2, true);
                Assert("Cross-category checks survive selector filtering", Selected(form).SetEquals(new[] { 1, 2 }));
                Assert("Mixed categories project to NULL", Call(form, "GetMeetingSubCategoryId") == null);
                Assert("Project lookup combines both careers", ((DataTable)Field(form, "professionProjectsTable")).Rows.Count == 2);
                Assert("Checkbox selection marks form dirty", (bool)Field(form, "professionMeeting_IsDirty"));

                var old = (DataSet)Call(form, "SelectProfessionMeeting", 1);
                var grid = (DataGridView)Field(form, "participant3_dataGridView");
                Call(form, "LoadParticipantRows", old.Tables[8], "21", grid);
                var projects = (DataTable)Field(form, "professionProjectsTable");
                Assert("Only current funded and finished projects appear, without duplicate states", new HashSet<int>(projects.AsEnumerable().Select(row => Convert.ToInt32(row["ProjectId"]))).SetEquals(new[] { 1, 2 }) && projects.Rows.Count == 2);
                Assert("Historical funding cannot bypass the beneficiary filter", ((DataTable)Call(form, "LoadProjectBeneficiaries", 3)).Rows.Count == 0);
                Assert("Eligible beneficiary links are deduplicated", ((DataTable)Call(form, "GetProjectBeneficiaries", 1)).Rows.Count == 1);

                Scalar(connection, "UPDATE microproject_state SET Current_State=0 WHERE MicroProject_ID=1; INSERT INTO microproject_state VALUES(1,3,1);");
                Call(form, "RefreshProfessionProjects");
                Call(form, "LoadParticipantRows", old.Tables[8], "21", grid);
                Assert("Previously saved ineligible beneficiary remains readable", Convert.ToInt32(grid.Rows[0].Cells[0].Value) == 1 && Convert.ToString(grid.Rows[0].Cells[1].Value) == "Synthetic person" && grid.Rows[0].Cells[1].ReadOnly);
                using (var conn = new MySqlConnection(connection))
                {
                    conn.Open(); program.GetField("MyConn").SetValue(null, conn);
                    using (var tx = conn.BeginTransaction())
                    {
                        Call(form, "LoadProfessionSaveLookups", tx);
                        Call(form, "ValidateMeetingProjectEligibility", tx, 1);
                        Assert("Unchanged historical association passes save validation", true);
                        bool rejected = false;
                        try { Call(form, "ValidateMeetingProjectEligibility", tx, -1); }
                        catch (InvalidOperationException) { rejected = true; }
                        Assert("A new ineligible association is rejected at save", rejected);
                        tx.Rollback();
                    }
                }
                Scalar(connection, "DELETE FROM microproject_state WHERE MicroProject_ID=1 AND State_ID=3; UPDATE microproject_state SET Current_State=1 WHERE MicroProject_ID=1 AND State_ID=1;");
                Call(form, "RefreshProfessionProjects");
                Call(form, "LoadParticipantRows", old.Tables[8], "21", grid);
                int rows = grid.Rows.Count;
                Check(form, 1, false);
                Assert("Changing careers preserves participant rows and saved project", grid.Rows.Count == rows && Convert.ToInt32(grid.Rows[0].Cells[0].Value) == 1);
                Assert("Single category projection follows chosen career not selector", Convert.ToInt32(Call(form, "GetMeetingSubCategoryId")) == 2);
                Check(form, 1, true);
                ((NumericUpDown)Field(form, "invitedCount_numericUpDown")).Value = 10;
                ((NumericUpDown)Field(form, "attendanceCount_numericUpDown")).Value = 8;
                int meetingId;
                using (var conn = new MySqlConnection(connection))
                {
                    conn.Open(); program.GetField("MyConn").SetValue(null, conn);
                    using (var tx = conn.BeginTransaction())
                    {
                        meetingId = (int)Call(form, "InsertProfessionMeeting", tx, false);
                        Call(form, "SaveMeetingCareers", tx, meetingId);
                        tx.Commit();
                    }
                }
                Assert("Header and both canonical links persist atomically", Scalar(connection,
                    "SELECT CONCAT(Career_ID,':',SubCategory_ID IS NULL,':',(SELECT COUNT(*) FROM profession_meeting_career WHERE Meeting_ID=" + meetingId + ")) FROM profession_meeting WHERE ID=" + meetingId) == "1:1:2");

                Check(form, 2, false);
                using (var conn = new MySqlConnection(connection))
                {
                    conn.Open(); program.GetField("MyConn").SetValue(null, conn);
                    using (var tx = conn.BeginTransaction())
                    {
                        Call(form, "UpdateProfessionMeeting", tx, meetingId, false);
                        Call(form, "SaveMeetingCareers", tx, meetingId);
                        tx.Rollback();
                    }
                }
                Assert("Rolled-back edit retains old header and links", Scalar(connection,
                    "SELECT CONCAT(SubCategory_ID IS NULL,':',(SELECT COUNT(*) FROM profession_meeting_career WHERE Meeting_ID=" + meetingId + ")) FROM profession_meeting WHERE ID=" + meetingId) == "1:2");

                var reloaded = (DataSet)Call(form, "SelectProfessionMeeting", meetingId);
                Selected(form).Clear();
                foreach (DataRow row in reloaded.Tables[11].Rows) Selected(form).Add(Convert.ToInt32(row["Career_ID"]));
                Call(form, "LoadMeetingHeader", reloaded.Tables[0].Rows[0]);
                Assert("Reload restores all careers with NULL category", Selected(form).SetEquals(new[] { 1, 2 }) && Choices(form).CheckBoxItems.Count(item => item.Checked && item.ComboBoxItem.GetType().GetProperty("Id") != null) == 2);

                // Render with synthetic data, without running the login/database-bound Load handler.
                var load = (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), form, form.GetType().GetMethod("ProfessionMeetings_Form_Load", Private));
                form.Load -= load;
                form.ShowInTaskbar = false;
                form.Size = new Size(1450, 900);
                Call(form, "ApplyTheme");
                form.Show(); Application.DoEvents();
                Call(form, "ResetInitialScrollPosition"); Application.DoEvents();
                var additionalTests = typeof(PM05FormTests).Assembly.GetType("PM06SurveyTests");
                if (additionalTests != null)
                    additionalTests.GetMethod("Run").Invoke(null, new object[] { form, connection, System.IO.Path.GetDirectoryName(args[1]) });
                Call(form, "ResetInitialScrollPosition"); Application.DoEvents();
                using (var bitmap = new Bitmap(form.Width, form.Height))
                { form.DrawToBitmap(bitmap, form.ClientRectangle); bitmap.Save(args[1]); }
                Choices(form).ShowDropDown(); Application.DoEvents();
                using (var bitmap = new Bitmap(Choices(form).DropDownControl.Width, Choices(form).DropDownControl.Height))
                { Choices(form).DropDownControl.DrawToBitmap(bitmap, Choices(form).DropDownControl.ClientRectangle); bitmap.Save(args[2]); }
                Choices(form).HideDropDown();
                Assert("RTL popup has inspectable stable width", Choices(form).DropDownControl.Width >= 360 && Choices(form).RightToLeft == RightToLeft.Yes);
                var settingsType = typeof(ProfessionMeetings_Form).Assembly.GetType("MyWorkApplication.Properties.Settings");
                var settings = settingsType.GetProperty("Default").GetValue(null, null);
                var theme = settingsType.GetProperty("theme");
                var previousTheme = theme.GetValue(settings, null);
                theme.SetValue(settings, "Dark", null);
                Call(form, "ApplyTheme");
                Choices(form).ShowDropDown(); Application.DoEvents();
                Assert("Popup follows dark theme colors", Choices(form).DropDownControl.BackColor.ToArgb() == Choices(form).BackColor.ToArgb() &&
                    Choices(form).CheckBoxItems.Where(item => item.ComboBoxItem.GetType().GetProperty("Id") != null)
                        .All(item => item.ForeColor.ToArgb() == Choices(form).ForeColor.ToArgb()));
                using (var bitmap = new Bitmap(Choices(form).DropDownControl.Width, Choices(form).DropDownControl.Height))
                { Choices(form).DropDownControl.DrawToBitmap(bitmap, Choices(form).DropDownControl.ClientRectangle); bitmap.Save(args[1].Replace("-Form.png", "-Careers-Dark.png")); }
                Choices(form).HideDropDown();
                theme.SetValue(settings, previousTheme, null);
                Set(form, "professionMeeting_IsDirty", false);
                form.Hide();
            }
            using (var search = new Search_Form(null))
            {
                Call(search, "bind_ProfessionMeetings");
                var source = (BindingSource)Field(search, "bs");
                var table = (DataTable)source.DataSource;
                Assert("Meeting list shows each meeting once", table.Rows.Count == 2);
                Assert("Meeting list displays both selected careers", table.AsEnumerable().Any(row => Convert.ToString(row["المهنة"]).Contains("Career One") && Convert.ToString(row["المهنة"]).Contains("Career Two")));
                search.Load -= (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), search, search.GetType().GetMethod("Search_Form_Load", Private));
                search.ShowInTaskbar = false;
                var career = (CheckBoxComboBox)Field(search, "Career_comboBox");
                career.Items.Add("Career One");
                career.Items.Add("Career Two");
                for (Control control = career; control != null; control = control.Parent) control.Visible = true;
                search.Show(); Application.DoEvents();
                career.CheckBoxItems.First(item => item.Text == "Career One").Checked = true;
                Call(search, "bind_ProfessionMeetings");
                Assert("Filtering by first career finds shared meeting once", source.Count == 1);
                career.ClearSelection();
                career.CheckBoxItems.First(item => item.Text == "Career Two").Checked = true;
                Call(search, "bind_ProfessionMeetings");
                Assert("Filtering by second career includes legacy and shared meetings", source.Count == 2);
                search.Hide();
            }
            using (var surface = new DesignSurface(typeof(ProfessionMeetings_Form)))
                Assert("Compiled form loads in WinForms design surface", surface.IsLoaded && surface.LoadErrors.Count == 0);
            foreach (string test in Passed) Console.WriteLine("PASS: " + test);
            Console.WriteLine("TOTAL: " + Passed.Count);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.ToString()); return 1; }
    }
}
