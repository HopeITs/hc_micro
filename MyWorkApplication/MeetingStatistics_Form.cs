using ClosedXML.Excel;
using MySql.Data.MySqlClient;
using System;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Windows.Forms.DataVisualization.Charting;

namespace MyWorkApplication
{
    public partial class MeetingStatistics_Form : Form
    {
        private const string Scope = @"m.Record_State='Finalized'
AND (@from IS NULL OR m.MeetingDate >= @from)
AND (@to IS NULL OR m.MeetingDate <= @to)
/*career-filter*/";
        private sealed class CareerChoice
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public override string ToString() { return Name; }
        }
        private string[] context;
        private int[] appliedCareerIds;
        private DateTime? appliedStart, appliedEnd;
        private PresentationControls.ListSelectionWrapper<CareerChoice> professionChoices;
        private DataTable exportDistribution;
        private DataTable exportDetails;
        private bool professionFiltersLoaded;
        private bool professionRefreshPending;
        private static readonly string[] Questions = {
            "اكتساب الخبرة", "سنوات الممارسة", "مدة تعلم المهنة", "الفئة المستهدفة", "الخدمات المطلوبة",
            "مستوى المنافسة", "عوامل جذب الزبائن", "المواسم", "النقابة والمرجعيات", "الماركات",
            "وسائل جذب الزبائن", "المعدات", "التجهيزات الإضافية", "المهارات", "التقنيات الحديثة",
            "التحديات والحلول", "أساليب التدريب", "البرامج التدريبية", "الاهتمام بالمشاركة (19–22)"
        };

        public MeetingStatistics_Form()
        {
            InitializeComponent();
            for (int i = 0; i < Questions.Length; i++)
                question.Items.Add(i == 18 ? Questions[i] : (i + 1) + ". " + Questions[i]);
            question.SelectedIndex = 0;
        }

        private void LoadFilters(object sender, EventArgs e)
        {
            try
            {
                using (var connection = new MySqlConnection(Program.ConnectionString))
                using (var adapter = new MySqlDataAdapter("SELECT ID, TRIM(Name) AS Name FROM career WHERE TRIM(Name) NOT IN ('','-') ORDER BY Name", connection))
                {
                    var careers = new DataTable();
                    adapter.Fill(careers);
                    var choices = new System.Collections.Generic.List<CareerChoice>();
                    foreach (DataRow row in careers.Rows)
                    {
                        string name = Convert.ToString(row["Name"]);
                        if (!name.Any(char.IsLetterOrDigit)) continue;
                        choices.Add(new CareerChoice { Id = Convert.ToInt32(row["ID"]), Name = name });
                    }
                    BindCareers(choices.ToArray());
                }
                professionFiltersLoaded = true;
                ApplyFilters(sender, e);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void QuestionChanged(object sender, EventArgs e)
        {
            if (question.SelectedIndex >= 0)
                ProfessionFilterChanged(sender, e);
        }

        private void ProfessionFilterChanged(object sender, EventArgs e)
        {
            if (!professionFiltersLoaded || professionRefreshPending || IsDisposed) return;
            professionRefreshPending = true;
            BeginInvoke(new Action(() =>
            {
                professionRefreshPending = false;
                if (!IsDisposed) ApplyFilters(sender, e);
            }));
        }

        private void SearchProfessions(object sender, EventArgs e)
        {
            career.FilterProfessions(professionSearch.Text);
        }

        private void ApplyFilters(object sender, EventArgs e)
        {
            export.Enabled = false;
            chart.Series.Clear();
            details.DataSource = null;
            ShowDetails(false);
            status.Text = "";
            if (from.Checked && to.Checked && from.Value.Date > to.Value.Date)
            {
                status.Text = "تاريخ البداية بعد تاريخ النهاية";
                return;
            }
            try
            {
                int number = question.SelectedIndex + 1;
                bool participation = number == 19;
                bool checkbox = number == 4 || number == 9;
                DateTime? start = from.Checked ? (DateTime?)from.Value.Date : null;
                DateTime? end = to.Checked ? (DateTime?)to.Value.Date : null;
                var choices = SelectedCareers();
                string appliedCareers = choices.Length == 0 ? "كل المهن" : string.Join("، ", choices.Select(choice => choice.Name));
                var careerIds = choices.Select(choice => choice.Id).ToArray();
                var report = ReadReport(Program.ConnectionString, number, careerIds, start, end);
                var distribution = report.Tables[1];
                long denominator = AddReportShares(distribution, participation);
                string measure = checkbox ? "حصة الاختيارات" : "حصة الإجابات المسجلة";
                int meetings = Convert.ToInt32(report.Tables[0].Rows[0][0]);
                status.Text = appliedCareers + " | اللقاءات المطابقة: " + meetings + " | " +
                    (participation ? "عدد المشاركين حسب السؤال" : denominator > 0 ? measure :
                    report.Tables[2].Rows.Count > 0 ? "تفاصيل الإجابات (بدون نسبة)" : "لا توجد إجابات");
                context = new[] { question.Text, appliedCareers, start?.ToString("yyyy-MM-dd") ?? "",
                    end?.ToString("yyyy-MM-dd") ?? "" };
                appliedCareerIds = careerIds;
                appliedStart = start;
                appliedEnd = end;
                exportDistribution = null;
                exportDetails = participation ? null : report.Tables[2];
                if (participation || denominator > 0)
                {
                    DrawChart(distribution, participation);
                    distribution.Columns.Remove(participation ? "النسبة" : "العدد");
                    exportDistribution = distribution;
                }
                else if (exportDetails.Rows.Count > 0)
                {
                    details.DataSource = exportDetails;
                    ShowDetails(true, true);
                }
                export.Enabled = true;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private CareerChoice[] SelectedCareers()
        {
            return professionChoices == null ? new CareerChoice[0] :
                professionChoices.Where(item => item.Selected).Select(item => item.Item).ToArray();
        }

        private void BindCareers(CareerChoice[] choices)
        {
            professionChoices = new PresentationControls.ListSelectionWrapper<CareerChoice>(choices, "Name");
            career.DisplayMemberSingleItem = "Name";
            career.DisplayMember = "NameConcatenated";
            career.DataSource = professionChoices;
            career.ValueMember = "Selected";
            career.DropDownStyle = ComboBoxStyle.DropDownList;
        }

        private void ToggleFilters(object sender, EventArgs e)
        {
            filters.Visible = !filters.Visible;
            hide.BackgroundImage = filters.Visible ? Properties.Resources.Hide2_D : Properties.Resources.Show2_D;
            hide.AccessibleName = filters.Visible ? "Hide filters" : "Show filters";
        }

        private void ShowDetails(bool show, bool full = false)
        {
            layout.RowStyles[1].Height = full ? 0 : show ? 68 : 100;
            layout.RowStyles[2].SizeType = show ? SizeType.Percent : SizeType.Absolute;
            layout.RowStyles[2].Height = full ? 100 : show ? 32 : 0;
            chart.Visible = !full;
            details.Visible = show;
        }

        private void DrawChart(DataTable data, bool participation)
        {
            var area = chart.ChartAreas[0];
            area.AxisX.Interval = 1;
            area.AxisX.IsReversed = false;
            area.AxisX.MajorGrid.LineColor = Color.Silver;
            area.AxisY.MajorGrid.LineColor = Color.Silver;
            area.AxisY.Minimum = 0;
            area.AxisY.Maximum = participation ? double.NaN : 100;
            area.AxisY.LabelStyle.Format = participation ? "0" : "0'%'";
            var series = new Series { ChartType = SeriesChartType.Column, Color = Color.Maroon };
            foreach (DataRow row in data.Rows)
            {
                string label = Convert.ToString(row["الإجابة"]);
                double value = Convert.ToDouble(row[participation ? "العدد" : "النسبة"]);
                int index = series.Points.AddXY(label, value);
                series.Points[index].Label = participation ? value.ToString("0") : value.ToString("0.00") + "%";
                series.Points[index].Tag = !participation && label.Trim() == "غير ذلك";
            }
            chart.Series.Add(series);
        }

        private void ChartClicked(object sender, MouseEventArgs e)
        {
            var hit = chart.HitTest(e.X, e.Y);
            if (hit.PointIndex < 0 || hit.Series == null || !Equals(hit.Series.Points[hit.PointIndex].Tag, true)) return;
            var other = exportDetails.AsEnumerable().Where(row => Convert.ToString(row["التفاصيل"]).StartsWith("غير ذلك:", StringComparison.Ordinal)).ToArray();
            if (other.Length == 0) return;
            var table = exportDetails.Clone();
            foreach (var row in other) table.ImportRow(row);
            details.DataSource = table;
            ShowDetails(!details.Visible);
        }

        internal static decimal[] AllocateShares(long[] counts)
        {
            long total = counts.Sum();
            if (total == 0) return new decimal[counts.Length];
            var exact = counts.Select(count => 10000m * count / total).ToArray();
            var units = exact.Select(value => (int)Math.Floor(value)).ToArray();
            foreach (int index in Enumerable.Range(0, counts.Length)
                .OrderByDescending(i => exact[i] - units[i]).ThenBy(i => i).Take(10000 - units.Sum()))
                units[index]++;
            return units.Select(value => value / 100m).ToArray();
        }

        internal static DataSet ReadReport(string connectionString, int number, int[] careerIds, DateTime? start, DateTime? end)
        {
            bool checkbox = number == 4 || number == 9;
            bool numeric = new[] { 1, 2, 3, 7, 11, 13, 17 }.Contains(number);
            string distribution = "SELECT '' AS `الإجابة`, 0 AS `العدد` WHERE 1=0";
            if (number == 19)
            {
                distribution = @"SELECT labels.Caption AS `الإجابة`, COALESCE(t.AnswerCount,0) AS `العدد`
FROM (SELECT 19 AS Number,'19. إعداد محتوى تدريبي' AS Caption UNION ALL
SELECT 20,'20. تدريب مهني للمبتدئين' UNION ALL SELECT 21,'21. إدارة المشاريع' UNION ALL
SELECT 22,'22. بازار أو معرض') labels
LEFT JOIN (SELECT q.Number, COUNT(DISTINCT
CASE WHEN p.Person_ID > 0 THEN CONCAT('person:',p.Person_ID) ELSE CONCAT('record:',p.ID) END) AS AnswerCount
FROM profession_question q JOIN profession_meeting_participant p ON p.Question_ID=q.ID
JOIN profession_meeting m ON m.ID=p.Meeting_ID WHERE " + Scope + @"
GROUP BY q.Number) t ON t.Number=labels.Number ORDER BY labels.Number";
            }
            else if (checkbox || numeric)
            {
                string count = checkbox ? "COUNT(DISTINCT CASE WHEN a.Is_Selected=1 THEN m.ID END)" :
                    "COALESCE(SUM(GREATEST(a.Rank_Value,0)),0)";
                distribution = @"SELECT o.Text_Ar AS `الإجابة`, COALESCE(t.AnswerCount,0) AS `العدد`
FROM profession_question q JOIN profession_option o ON o.Question_ID=q.ID
LEFT JOIN (SELECT a.Option_ID, " + count + @" AS AnswerCount
FROM profession_meeting_option_answer a
JOIN profession_meeting m ON m.ID=a.Meeting_ID
WHERE " + Scope + @" GROUP BY a.Option_ID) t ON t.Option_ID=o.ID
WHERE q.Number=@number ORDER BY o.Sort_Order,o.ID";
            }
            else if (number == 6 || number == 16)
            {
                string table = number == 6 ? "profession_meeting_competition" : "profession_meeting_challenge";
                string label = number == 6 ? "Competition_Level" : "Challenge";
                string count = number == 6 ? "CountValue" : "Challenge_Count";
                distribution = "SELECT a." + label + " AS `الإجابة`, SUM(GREATEST(COALESCE(a." + count +
                    ",0),0)) AS `العدد` FROM " + table + " a JOIN profession_meeting m ON m.ID=a.Meeting_ID WHERE " +
                    Scope + " GROUP BY a." + label + " ORDER BY MIN(a.Sort_Order),a." + label;
            }
            string source;
            switch (number)
            {
                case 6: source = "profession_meeting_competition a|CONCAT_WS(': ',a.Competition_Level,NULLIF(a.Reason,''))|NULLIF(a.Reason,'') IS NOT NULL"; break;
                case 8: source = "profession_meeting_season a|CONCAT_WS(' / ',a.Season_Count,a.From_Period,a.To_Period,a.Reason)|1=1"; break;
                case 10: source = "profession_meeting_brand a|a.Brand_Name|1=1"; break;
                case 12: source = "profession_meeting_equipment a|CONCAT_WS(': ',a.Specialization,a.Equipment)|1=1"; break;
                case 16: source = "profession_meeting_challenge a|CONCAT_WS(': ',a.Challenge,NULLIF(a.Suggested_Solution,''))|NULLIF(a.Suggested_Solution,'') IS NOT NULL"; break;
                default:
                    source = number >= 19 ? "profession_meeting_participant a JOIN profession_question q ON q.ID=a.Question_ID|CONCAT_WS(' / ',a.Person_Name,a.MicroProject_ID,a.Speciality)|q.Number=@number" :
                        checkbox || numeric ? "profession_meeting_option_answer a JOIN profession_option o ON o.ID=a.Option_ID JOIN profession_question q ON q.ID=o.Question_ID|CONCAT_WS(': ',o.Text_Ar,a.Other_Text)|q.Number=@number AND NULLIF(a.Other_Text,'') IS NOT NULL" :
                        "profession_meeting_answer a JOIN profession_question q ON q.ID=a.Question_ID|a.Value_Text|q.Number=@number AND NULLIF(a.Value_Text,'') IS NOT NULL";
                    break;
            }
            var fields = source.Split(new[] { '|' }, 3);
            string detailQuery = number == 19 ? "SELECT '' AS `التفاصيل` WHERE 1=0" :
                "SELECT m.ID AS `رقم اللقاء`, m.MeetingDate AS `التاريخ`, " + fields[1] + " AS `التفاصيل` FROM " +
                fields[0] + " JOIN profession_meeting m ON m.ID=a.Meeting_ID WHERE " + Scope + " AND " + fields[2] +
                " ORDER BY m.MeetingDate,m.ID";
            var ids = careerIds.Where(id => id > 0).Distinct().ToArray();
            var careerParameters = ids.Select((id, index) => "@career" + index).ToArray();
            string careerFilter = ids.Length == 0 ? "" : "AND EXISTS (SELECT 1 FROM profession_meeting_career mc " +
                "WHERE mc.Meeting_ID=m.ID AND mc.Career_ID IN (" + string.Join(",", careerParameters) + "))";
            string sql = ("SELECT COUNT(*) FROM profession_meeting m WHERE " + Scope + ";" + distribution + ";" + detailQuery + ";")
                .Replace("/*career-filter*/", careerFilter);
            using (var connection = new MySqlConnection(connectionString))
            using (var command = new MySqlCommand(sql, connection))
            using (var adapter = new MySqlDataAdapter(command))
            {
                command.Parameters.AddWithValue("@number", number.ToString());
                for (int i = 0; i < ids.Length; i++) command.Parameters.AddWithValue(careerParameters[i], ids[i]);
                command.Parameters.AddWithValue("@from", (object)start ?? DBNull.Value);
                command.Parameters.AddWithValue("@to", (object)end ?? DBNull.Value);
                var result = new DataSet();
                adapter.Fill(result);
                return result;
            }
        }

        private void ExportReport(object sender, EventArgs e)
        {
            exportMenu.Show(export, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }

        private void ExportCurrentQuestion(object sender, EventArgs e) => SaveReport(false);

        private void ExportAllQuestions(object sender, EventArgs e) => SaveReport(true);

        private static long AddReportShares(DataTable distribution, bool participation)
        {
            var counts = distribution.AsEnumerable().Select(row => Convert.ToInt64(row["العدد"])).ToArray();
            long total = counts.Sum();
            distribution.Columns.Add("النسبة", typeof(decimal));
            if (!participation && total > 0)
            {
                var shares = AllocateShares(counts);
                for (int i = 0; i < shares.Length; i++) distribution.Rows[i]["النسبة"] = shares[i];
            }
            return total;
        }

        private void SaveReport(bool allQuestions)
        {
            using (var dialog = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = allQuestions ? "Meeting Statistics - All Questions.xlsx" : "Meeting Statistics.xlsx" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var workbook = new XLWorkbook { RightToLeft = true })
                    {
                        if (allQuestions) WriteAllQuestions(workbook);
                        else
                        {
                            WriteQuestionSheet(workbook.AddWorksheet("النتائج"), exportDistribution ?? exportDetails, context[0]);
                            if (exportDistribution != null && exportDetails != null && exportDetails.Rows.Count > 0)
                                WriteReportSheet(workbook.AddWorksheet("التفاصيل"), exportDetails);
                        }
                        workbook.SaveAs(dialog.FileName);
                    }
                }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
            }
        }

        private void WriteAllQuestions(XLWorkbook workbook)
        {
            for (int number = 1; number <= Questions.Length; number++)
            {
                bool participation = number == Questions.Length;
                var report = ReadReport(Program.ConnectionString, number, appliedCareerIds, appliedStart, appliedEnd);
                var distribution = report.Tables[1];
                var detail = report.Tables[2];
                bool hasDistribution = AddReportShares(distribution, participation) > 0 || participation;
                distribution.Columns.Remove(participation ? "النسبة" : "العدد");
                var result = hasDistribution ? distribution : detail;
                string tab = participation ? "19–22" : number.ToString();
                var sheet = workbook.AddWorksheet(tab);
                int nextRow = WriteQuestionSheet(sheet, result, tab + ". " + Questions[number - 1]);
                if (hasDistribution && detail.Rows.Count > 0) WriteReportSheet(sheet, detail, nextRow);
            }
        }

        private int WriteQuestionSheet(IXLWorksheet sheet, DataTable result, string questionTitle)
        {
            WriteReportSheet(sheet, result);
            int offset = (result?.Rows.Count ?? 0) + 4;
            string[] labels = { "السؤال", "المهنة", "من", "إلى" };
            for (int i = 0; i < labels.Length; i++)
            {
                sheet.Cell(offset + i, 1).SetValue(labels[i]).Style.Font.Bold = true;
                sheet.Cell(offset + i, 2).SetValue(i == 0 ? questionTitle : context[i]).Style.Alignment.WrapText = true;
            }
            return offset + labels.Length + 1;
        }

        private static void WriteReportSheet(IXLWorksheet sheet, DataTable data, int firstRow = 1)
        {
            if (data == null || data.Rows.Count == 0) return;
            for (int c = 0; c < data.Columns.Count; c++)
            {
                sheet.Cell(firstRow, c + 1).SetValue(data.Columns[c].ColumnName).Style.Font.Bold = true;
                double width = data.Columns[c].ColumnName == "التفاصيل" ? 48 : c == 0 ? 32 : 18;
                sheet.Column(c + 1).Width = firstRow == 1 ? width : Math.Max(sheet.Column(c + 1).Width, width);
                for (int r = 0; r < data.Rows.Count; r++)
                {
                    var value = data.Rows[r][c];
                    var cell = sheet.Cell(firstRow + r + 1, c + 1);
                    if (data.Columns[c].ColumnName == "النسبة" && value != DBNull.Value)
                        cell.SetValue(Convert.ToDecimal(value) / 100m).Style.NumberFormat.Format = "0.00%";
                    else if (value is DateTime date) cell.SetValue(date).Style.DateFormat.Format = "yyyy-mm-dd";
                    else if (value is int || value is long || value is decimal) cell.SetValue(Convert.ToDecimal(value));
                    else cell.SetValue(Convert.ToString(value));
                    cell.Style.Alignment.WrapText = true;
                }
            }
            sheet.SheetView.FreezeRows(1);
        }
    }

    public class SearchableProfessionComboBox : PresentationControls.CheckBoxComboBox
    {
        internal TextBox SearchBox { get; set; }
        private bool closeOnClick;
        internal bool ProfessionListOpen => dropDown.Visible;
        internal event EventHandler ProfessionListClosed;

        public SearchableProfessionComboBox()
        {
            dropDown.Closed += (sender, e) => ProfessionListClosed?.Invoke(this, e);
        }

        internal void FilterProfessions(string text)
        {
            string search = text.Trim();
            var items = CheckBoxItems;
            if (items.Count == 0) return;
            var list = items[0].Parent;
            list?.SuspendLayout();
            try
            {
                foreach (var item in items)
                    item.Visible = search.Length == 0 || item.Text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;
            }
            finally { list?.ResumeLayout(true); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0201 && dropDown != null) closeOnClick = dropDown.Visible;
            // Handle the native dropdown notification without the legacy 500 ms lockout.
            if (m.Msg == 0x2111 && ((m.WParam.ToInt64() >> 16) & 0xffff) == 7)
            {
                if (closeOnClick) HideDropDown();
                else
                {
                    dropDown.Width = Math.Max(Width, DropDownControl.MinimumSize.Width);
                    ShowDropDown();
                    if (SearchBox != null)
                    {
                        SearchBox.Clear();
                        SearchBox.Focus();
                    }
                }
                closeOnClick = false;
                return;
            }
            base.WndProc(ref m);
        }
    }
}
