using ClosedXML.Excel;
using MySql.Data.MySqlClient;
using MyWorkApplication.Classes;
using MyWorkApplication.Properties;
using System;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace MyWorkApplication
{
    public partial class MeetingInterest_Form : Form
    {
        private static readonly string[] Categories = { "إعداد محتوى تدريبي", "تدريب مهني للمبتدئين", "إدارة المشاريع", "بازار أو معرض" };
        private DataTable sources;
        private DataTable people;
        private string[] appliedFilters;
        private string textFilter = "";

        public MeetingInterest_Form()
        {
            InitializeComponent();
            category_comboBox.Items.Add("كل أنواع المشاركة");
            category_comboBox.Items.AddRange(Categories);
            category_comboBox.SelectedIndex = 0;
        }

        private void MeetingInterest_Form_Load(object sender, EventArgs e)
        {
            try
            {
                Check_Theme();
                using (var connection = new MySqlConnection(Program.ConnectionString))
                using (var adapter = new MySqlDataAdapter("SELECT ID, TRIM(Name) AS Name FROM career WHERE TRIM(Name) NOT IN ('', '-') ORDER BY Name", connection))
                {
                    var careers = new DataTable();
                    adapter.Fill(careers);
                    var all = careers.NewRow();
                    all["ID"] = 0;
                    all["Name"] = "كل المهن";
                    careers.Rows.InsertAt(all, 0);
                    career_comboBox.DisplayMember = "Name";
                    career_comboBox.ValueMember = "ID";
                    career_comboBox.DataSource = careers;
                }
                Search_button_Click(sender, e);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void PeopleSortChanged(object sender, Zuby.ADGV.AdvancedDataGridView.SortEventArgs e)
        {
            if (people != null) people.DefaultView.Sort = people_grid.SortString;
        }

        private void PeopleFilterChanged(object sender, Zuby.ADGV.AdvancedDataGridView.FilterEventArgs e)
        {
            ApplyGridFilters();
        }

        private void ApplyGridFilters()
        {
            if (people == null) return;
            string columnFilter = people_grid.FilterString;
            people.DefaultView.RowFilter = string.IsNullOrEmpty(columnFilter) ? textFilter :
                string.IsNullOrEmpty(textFilter) ? columnFilter : "(" + columnFilter + ") AND (" + textFilter + ")";
        }

        private void HideFilters_Click(object sender, EventArgs e)
        {
            bool show = !filters.Visible;
            filters.Visible = dates.Visible = show;
            layout.RowStyles[1].Height = show ? 42F : 0F;
            layout.RowStyles[2].Height = 0F;
            hide_button.AccessibleName = show ? "Hide filters" : "Show filters";
            UpdateSearchIcons(show);
        }

        private void ResetFilters_Click(object sender, EventArgs e)
        {
            category_comboBox.SelectedIndex = 0;
            if (career_comboBox.Items.Count > 0)
                career_comboBox.SelectedIndex = 0;
            from_picker.Checked = to_picker.Checked = false;
            Search_button_Click(sender, e);
        }

        private void GridSearch_Search(object sender, Zuby.ADGV.AdvancedDataGridViewSearchToolBarSearchEventArgs e)
        {
            if (people == null) return;
            string value = (e.ValueToSearch ?? "").Trim().Replace("'", "''");
            if (!e.WholeWord)
                value = value.Replace("[", "[[]").Replace("%", "[%]").Replace("*", "[*]");
            var columns = people_grid.Columns.Cast<DataGridViewColumn>()
                .Where(column => column.Visible && (e.ColumnToSearch == null || column.Name == e.ColumnToSearch.Name));
            textFilter = value.Length == 0 ? "" : string.Join(" OR ", columns.Select(column =>
                "Convert([" + column.DataPropertyName.Replace("\\", "\\\\").Replace("]", "\\]") +
                "], 'System.String')" + (e.WholeWord ? " = '" + value + "'" : " LIKE '%" + value + "%'")));
            people.CaseSensitive = e.CaseSensitive;
            ApplyGridFilters();
        }

        private void UpdateSearchIcons(bool filtersShown)
        {
            bool light = Settings.Default.theme == "Light";
            hide_button.BackgroundImage = filtersShown
                ? (light ? Resources.Hide2_D : Resources.Hide2_L)
                : (light ? Resources.Show2_D : Resources.Show2_L);
            export_button.BackgroundImage = light ? Resources.Excel_D : Resources.Excel_L;
        }

        public void Check_Theme()
        {
            var theme = new NewTheme();
            bool light = Settings.Default.theme == "Light";
            if (light) theme.Search_ToLight(this, false);
            else theme.Search_ToNight(this, false);
            UpdateSearchIcons(layout.RowStyles[1].Height > 0);
            people_grid.BackgroundColor = sources_grid.BackgroundColor = light ? NewTheme.light_white : NewTheme.dark_grey2;
            foreach (DataGridView grid in new DataGridView[] { people_grid, sources_grid })
            {
                grid.DefaultCellStyle.SelectionBackColor = System.Drawing.Color.Silver;
                grid.DefaultCellStyle.SelectionForeColor = System.Drawing.Color.Black;
                grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = System.Drawing.Color.Silver;
                grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = System.Drawing.Color.Black;
                grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = System.Drawing.Color.Silver;
                grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            sources_label.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        }

        private void Search_button_Click(object sender, EventArgs e)
        {
            DateTime? from = from_picker.Checked ? (DateTime?)from_picker.Value.Date : null;
            DateTime? to = to_picker.Checked ? (DateTime?)to_picker.Value.Date : null;
            if (from.HasValue && to.HasValue && from.Value > to.Value)
            {
                MessageBox.Show("تاريخ البداية بعد تاريخ النهاية.");
                return;
            }
            int career = Convert.ToInt32(career_comboBox.SelectedValue ?? 0);
            string question = category_comboBox.SelectedIndex > 0 ? (18 + category_comboBox.SelectedIndex).ToString() : "";
            const string search = "";
            try
            {
                var matches = ReadSources(Program.ConnectionString, question, career, from, to, search);
                var summary = BuildSummary(matches);
                sources = matches;
                people = summary;
                textFilter = "";
                appliedFilters = new[] { category_comboBox.Text, career_comboBox.Text, search,
                    from.HasValue ? from.Value.ToString("yyyy-MM-dd") : "", to.HasValue ? to.Value.ToString("yyyy-MM-dd") : "" };
                people_grid.DataSource = people;
                people_grid.Columns["Key"].Visible = false;
                gridSearch.SetColumns(people_grid.Columns);
                FormatDate(people_grid, "آخر لقاء");
                int unidentified = people.AsEnumerable().Count(row => row.IsNull("رقم المستفيد"));
                count_label.Text = people.Rows.Count == 0 ? "لا توجد نتائج" :
                    "المستفيدون: " + (people.Rows.Count - unidentified) + "   |   سجلات بلا معرّف: " + unidentified;
                export_button.Enabled = people.Rows.Count > 0;
                PeopleSelectionChanged(people_grid, EventArgs.Empty);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        internal static DataTable ReadSources(string connectionString, string question, int career, DateTime? from, DateTime? to, string search)
        {
            const string name = "COALESCE(NULLIF(TRIM(p.Person_Name),''), NULLIF(TRIM(CONCAT_WS(' ',person.P_FirstName,person.P_LastName,person.P_FatherName)),''),'غير مسجل')";
            string query = @"SELECT p.ID, p.Person_ID, " + name + @" AS PersonName,
 p.MicroProject_ID, m.ID AS Meeting_ID, m.MeetingDate, q.Number, p.Speciality
 FROM profession_meeting_participant p
 JOIN profession_meeting m ON m.ID=p.Meeting_ID
 JOIN profession_question q ON q.ID=p.Question_ID
 LEFT JOIN person ON person.P_ID=p.Person_ID
 LEFT JOIN microproject mp ON mp.MP_ID=p.MicroProject_ID
 WHERE m.Record_State='Finalized' AND q.Number IN ('19','20','21','22')
 AND (@Question='' OR q.Number=@Question)
 AND (@Career=0 OR EXISTS (SELECT 1 FROM profession_meeting_career mc WHERE mc.Meeting_ID=m.ID AND mc.Career_ID=@Career))
 AND (@From IS NULL OR m.MeetingDate>=@From) AND (@To IS NULL OR m.MeetingDate<=@To)
 AND (@Search='' OR LOCATE(@Search," + name + @")>0 OR LOCATE(@Search,COALESCE(CAST(p.MicroProject_ID AS CHAR),''))>0
 OR LOCATE(@Search,COALESCE(mp.MP_Name,''))>0)
 ORDER BY m.MeetingDate DESC, m.ID DESC, p.ID";
            using (var connection = new MySqlConnection(connectionString))
            using (var command = new MySqlCommand(query, connection))
            using (var adapter = new MySqlDataAdapter(command))
            {
                command.Parameters.AddWithValue("@Question", question);
                command.Parameters.AddWithValue("@Career", career);
                command.Parameters.AddWithValue("@From", (object)from ?? DBNull.Value);
                command.Parameters.AddWithValue("@To", (object)to ?? DBNull.Value);
                command.Parameters.AddWithValue("@Search", search);
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        private static string RowKey(DataRow row)
        {
            return row.IsNull("Person_ID") ? "R" + row["ID"] : "P" + row["Person_ID"];
        }

        internal static DataTable BuildSummary(DataTable rows)
        {
            var table = new DataTable();
            table.Columns.Add("Key");
            table.Columns.Add("المستفيد");
            table.Columns.Add("رقم المستفيد", typeof(int));
            table.Columns.Add("المشاريع");
            table.Columns.Add("عدد اللقاءات", typeof(int));
            table.Columns.Add("آخر لقاء", typeof(DateTime));
            foreach (var group in rows.AsEnumerable().GroupBy(RowKey).OrderBy(g => Convert.ToString(g.First()["PersonName"])))
            {
                var first = group.First();
                table.Rows.Add(group.Key, first["PersonName"], first["Person_ID"],
                    string.Join(", ", group.Where(r => !r.IsNull("MicroProject_ID")).Select(r => r["MicroProject_ID"]).Distinct()),
                    group.Select(r => r["Meeting_ID"]).Distinct().Count(), first["MeetingDate"]);
            }
            return table;
        }

        internal static DataTable BuildDetails(DataTable rows, string key)
        {
            var table = new DataTable();
            table.Columns.Add("المستفيد");
            table.Columns.Add("رقم المستفيد", typeof(int));
            table.Columns.Add("رقم اللقاء", typeof(int));
            table.Columns.Add("تاريخ اللقاء", typeof(DateTime));
            table.Columns.Add("المشاركة");
            table.Columns.Add("رقم المشروع", typeof(int));
            table.Columns.Add("الاختصاص");
            foreach (DataRow row in rows.Rows)
            {
                if (key != null && RowKey(row) != key) continue;
                table.Rows.Add(row["PersonName"], row["Person_ID"], row["Meeting_ID"], row["MeetingDate"],
                    Categories[Convert.ToInt32(row["Number"]) - 19], row["MicroProject_ID"], row["Speciality"]);
            }
            return table;
        }

        private void PeopleSelectionChanged(object sender, EventArgs e)
        {
            var selected = people_grid.CurrentRow == null ? null : people_grid.CurrentRow.DataBoundItem as DataRowView;
            sources_grid.DataSource = sources == null || selected == null ? null : BuildDetails(sources, Convert.ToString(selected["Key"]));
            FormatDate(sources_grid, "تاريخ اللقاء");
        }

        private static void FormatDate(DataGridView grid, string name)
        {
            if (grid.Columns.Contains(name)) grid.Columns[name].DefaultCellStyle.Format = "yyyy-MM-dd";
        }

        private void Export_button_Click(object sender, EventArgs e)
        {
            exportSelectedItem.Enabled = people_grid.SelectedRows.Count > 0;
            exportMenu.Show(export_button, new System.Drawing.Point(0, -exportMenu.PreferredSize.Height));
        }

        private void SourcesSortChanged(object sender, Zuby.ADGV.AdvancedDataGridView.SortEventArgs e)
        {
            var table = sources_grid.DataSource as DataTable;
            if (table != null) table.DefaultView.Sort = sources_grid.SortString;
        }

        private void SourcesFilterChanged(object sender, Zuby.ADGV.AdvancedDataGridView.FilterEventArgs e)
        {
            var table = sources_grid.DataSource as DataTable;
            if (table != null) table.DefaultView.RowFilter = sources_grid.FilterString;
        }

        private void ExportAll_Click(object sender, EventArgs e)
        {
            ExportSelection(false);
        }

        private void ExportSelected_Click(object sender, EventArgs e)
        {
            ExportSelection(true);
        }

        private void ExportSelection(bool selectedOnly)
        {
            if (people == null || people.Rows.Count == 0) return;
            var exportPeople = people;
            var exportSources = sources;
            if (selectedOnly)
            {
                var keys = people_grid.SelectedRows.Cast<DataGridViewRow>()
                    .Select(row => row.DataBoundItem as DataRowView)
                    .Where(row => row != null)
                    .Select(row => Convert.ToString(row["Key"])).ToArray();
                if (keys.Length == 0) return;
                exportPeople = people.Clone();
                exportSources = sources.Clone();
                foreach (DataRow row in people.Rows)
                    if (keys.Contains(Convert.ToString(row["Key"]))) exportPeople.ImportRow(row);
                foreach (DataRow row in sources.Rows)
                    if (keys.Contains(RowKey(row))) exportSources.ImportRow(row);
            }
            using (var dialog = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = "Meeting Interests.xlsx" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { ExportResults(dialog.FileName, exportPeople, exportSources, appliedFilters); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
            }
        }

        internal static void ExportResults(string path, DataTable people, DataTable sources, string[] filters)
        {
            using (var workbook = new XLWorkbook { RightToLeft = true })
            {
                WriteSheet(workbook, "المستفيدون", people, true);
                WriteSheet(workbook, "المشاركات", BuildDetails(sources, null), false);
                var filterTable = new DataTable();
                filterTable.Columns.Add("الفلتر"); filterTable.Columns.Add("القيمة");
                string[] labels = { "المشاركة", "المهنة", "البحث", "من", "إلى" };
                for (int i = 0; i < labels.Length; i++) filterTable.Rows.Add(labels[i], filters[i]);
                WriteSheet(workbook, "الفلاتر", filterTable, false);
                workbook.SaveAs(path);
            }
        }

        private static void WriteSheet(XLWorkbook workbook, string name, DataTable table, bool skipKey)
        {
            var sheet = workbook.Worksheets.Add(name);
            int offset = skipKey ? 1 : 0;
            for (int col = offset; col < table.Columns.Count; col++)
            {
                int target = col - offset + 1;
                sheet.Cell(1, target).SetValue(table.Columns[col].ColumnName).Style.Font.Bold = true;
                for (int row = 0; row < table.Rows.Count; row++)
                {
                    object value = table.Rows[row][col];
                    var cell = sheet.Cell(row + 2, target);
                    if (value is DateTime) cell.SetValue((DateTime)value).Style.DateFormat.Format = "yyyy-mm-dd";
                    else if (value is int) cell.SetValue((int)value);
                    else if (value != DBNull.Value) cell.SetValue(Convert.ToString(value));
                }
                sheet.Column(target).Width = 24;
                sheet.Column(target).Style.Alignment.WrapText = true;
            }
            sheet.SheetView.FreezeRows(1);
        }
    }
}
