using ClosedXML.Excel;
using MyWorkApplication.Classes;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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
            public string Name { get; set; }
            public override string ToString() { return Name; }
        }
        private string[] context;
        private string[] appliedCareers, appliedCities, permittedCities;
        private string reportConnection, appliedCoverage;
        private readonly CityReportingService reporting = new CityReportingService();
        private readonly CancellationTokenSource reportLifetime = new CancellationTokenSource();
        private bool reportBusy;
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
            Disposed += (sender, e) => reportLifetime.Cancel();
            for (int i = 0; i < Questions.Length; i++)
                question.Items.Add(i == 18 ? Questions[i] : (i + 1) + ". " + Questions[i]);
            question.SelectedIndex = 0;
        }

        private async void LoadFilters(object sender, EventArgs e)
        {
            reportConnection = Program.ConnectionString;
            permittedCities = CityReportingService.PermittedCities(Program.User_In_Database);
            cities.InitializeCities(permittedCities, Program.selected_database);
            SetBusy(true);
            try
            {
                var lookup = await reporting.QueryAsync(reportConnection, permittedCities, permittedCities,
                    "SELECT DISTINCT TRIM(Name) AS Name FROM career WHERE TRIM(Name) NOT IN ('','-')",
                    new Dictionary<string, object>(), reportLifetime.Token);
                if (IsDisposed) return;
                BindCareers(lookup.Cities.Values.SelectMany(data => data.Tables[0].AsEnumerable())
                    .Select(row => Convert.ToString(row["Name"]))
                    .Where(name => name.Any(char.IsLetterOrDigit))
                    .Distinct(StringComparer.Ordinal).OrderBy(name => name)
                    .Select(name => new CareerChoice { Name = name }).ToArray());
                professionFiltersLoaded = true;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { if (!IsDisposed) status.Text = ex.Message; return; }
            finally { if (!IsDisposed) SetBusy(false); }
            ApplyFilters(sender, e);
        }

        private void SetBusy(bool busy)
        {
            reportBusy = busy;
            filters.Enabled = apply.Enabled = !busy;
            if (busy) export.Enabled = false;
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

        private async void ApplyFilters(object sender, EventArgs e)
        {
            if (!professionFiltersLoaded || reportBusy) return;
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
            var selectedCities = cities.SelectedCities;
            if (selectedCities.Length == 0)
            {
                status.Text = "Select at least one city.";
                return;
            }
            SetBusy(true);
            status.Text = "Loading report...";
            try
            {
                int number = question.SelectedIndex + 1;
                bool participation = number == 19;
                bool checkbox = number == 4 || number == 9;
                DateTime? start = from.Checked ? (DateTime?)from.Value.Date : null;
                DateTime? end = to.Checked ? (DateTime?)to.Value.Date : null;
                var choices = SelectedCareers();
                string appliedCareers = choices.Length == 0 ? "كل المهن" : string.Join("، ", choices.Select(choice => choice.Name));
                var careerNames = choices.Select(choice => choice.Name).ToArray();
                var cityReport = await ReadReportAsync(number, careerNames, selectedCities, start, end);
                if (IsDisposed) return;
                if (cityReport.Cities.Count == 0)
                {
                    status.Text = cityReport.Coverage;
                    return;
                }
                var report = CombineReports(cityReport);
                var distribution = report.Tables[1];
                long denominator = AddReportShares(distribution, participation);
                string measure = checkbox ? "حصة الاختيارات" : "حصة الإجابات المسجلة";
                long meetings = Convert.ToInt64(report.Tables[0].Rows[0][0]);
                status.Text = cityReport.Coverage + " | " + appliedCareers + " | اللقاءات المطابقة: " + meetings + " | " +
                    (participation ? "عدد المشاركين حسب السؤال" : denominator > 0 ? measure :
                    report.Tables[2].Rows.Count > 0 ? "تفاصيل الإجابات (بدون نسبة)" : "لا توجد إجابات");
                context = new[] { question.Text, appliedCareers, start?.ToString("yyyy-MM-dd") ?? "",
                    end?.ToString("yyyy-MM-dd") ?? "" };
                this.appliedCareers = careerNames;
                appliedCities = selectedCities;
                appliedCoverage = cityReport.Coverage;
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
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!IsDisposed) status.Text = ex.Message; }
            finally { if (!IsDisposed) SetBusy(false); }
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
            var series = new Series { LabelFormat = participation ? "0" : "0.00'%'" };
            foreach (DataRow row in data.Rows)
            {
                string label = Convert.ToString(row["الإجابة"]);
                double value = Convert.ToDouble(row[participation ? "العدد" : "النسبة"]);
                int index = series.Points.AddXY(label, value);
                var point = series.Points[index];
                point.LegendText = label;
                point.ToolTip = label + " (" + value.ToString(series.LabelFormat) + ")";
                point.Tag = !participation && label.Trim() == "غير ذلك";
            }
            chart.Series.Add(series);
            ChartTypeChanged(this, EventArgs.Empty);
        }

        private void ChartTypeChanged(object sender, EventArgs e)
        {
            if (chart.Series.Count == 0 || !(chartType.SelectedItem is SeriesChartType)) return;
            var type = (SeriesChartType)chartType.SelectedItem;
            bool doughnut = type == SeriesChartType.Doughnut;
            var series = chart.Series[0];
            chart.SuspendLayout();
            try
            {
                series.ChartType = type;
                foreach (DataPoint point in series.Points)
                {
                    double value = point.YValues[0];
                    bool hideLabel = doughnut && value == 0;
                    point.Label = hideLabel ? "" : value.ToString(series.LabelFormat);
                    if (hideLabel) point["PieLabelStyle"] = "Disabled";
                    else point.DeleteCustomProperty("PieLabelStyle");
                }
                series.Color = doughnut ? Color.Empty : Color.Maroon;
                chart.Palette = doughnut ? ChartColorPalette.BrightPastel : ChartColorPalette.None;
                chart.Legends.Clear();
                if (doughnut)
                {
                    chart.Legends.Add(new Legend("Answers") { Font = Font });
                    series.Legend = "Answers";
                }
                else series.Legend = "";
            }
            finally { chart.ResumeLayout(); }
            chart.Invalidate();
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

        private Task<CityReportResult> ReadReportAsync(int number, string[] careerNames, string[] selectedCities, DateTime? start, DateTime? end)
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
            var parameters = new Dictionary<string, object>
            {
                ["@number"] = number.ToString(),
                ["@from"] = (object)start ?? DBNull.Value,
                ["@to"] = (object)end ?? DBNull.Value
            };
            var careerParameters = careerNames.Select((name, index) => "@career" + index).ToArray();
            for (int i = 0; i < careerNames.Length; i++) parameters[careerParameters[i]] = careerNames[i];
            string careerFilter = careerNames.Length == 0 ? "" : "AND EXISTS (SELECT 1 FROM profession_meeting_career mc " +
                "JOIN career c ON c.ID=mc.Career_ID WHERE mc.Meeting_ID=m.ID AND TRIM(c.Name) IN (" +
                string.Join(",", careerParameters) + "))";
            string sql = ("SELECT COUNT(*) FROM profession_meeting m WHERE " + Scope + ";" + distribution + ";" + detailQuery + ";")
                .Replace("/*career-filter*/", careerFilter);
            return reporting.QueryAsync(reportConnection, permittedCities, selectedCities, sql, parameters, reportLifetime.Token);
        }

        internal static DataSet CombineReports(CityReportResult report)
        {
            var first = report.Cities.Values.First();
            var totals = first.Tables[0].Clone();
            var distribution = first.Tables[1].Clone();
            distribution.Columns[1].DataType = typeof(long);
            var detail = first.Tables[2].Clone();
            bool includeCity = report.RequestedCities.Length > 1;
            if (includeCity) detail.Columns.Add("City", typeof(string));
            long meetings = 0;
            var counts = new Dictionary<string, DataRow>(StringComparer.Ordinal);
            foreach (var city in report.Cities)
            {
                meetings += Convert.ToInt64(city.Value.Tables[0].Rows[0][0]);
                foreach (DataRow row in city.Value.Tables[1].Rows)
                {
                    string label = Convert.ToString(row[0]);
                    if (!counts.TryGetValue(label, out DataRow combined))
                    {
                        combined = distribution.Rows.Add(label, 0L);
                        counts.Add(label, combined);
                    }
                    combined[1] = (long)combined[1] + Convert.ToInt64(row[1]);
                }
                foreach (DataRow row in city.Value.Tables[2].Rows)
                {
                    var copy = detail.Rows.Add(row.ItemArray);
                    if (includeCity) copy["City"] = city.Key;
                }
            }
            totals.Rows.Add(meetings);
            var result = new DataSet();
            result.Tables.AddRange(new[] { totals, distribution, detail });
            return result;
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

        private async void SaveReport(bool allQuestions)
        {
            using (var dialog = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = allQuestions ? "Meeting Statistics - All Questions.xlsx" : "Meeting Statistics.xlsx" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (reportBusy || !export.Enabled) return;
                SetBusy(true);
                try
                {
                    using (var workbook = new XLWorkbook { RightToLeft = true })
                    {
                        if (allQuestions) await WriteAllQuestions(workbook);
                        else
                        {
                            workbook.AddWorksheet("Report coverage").Cell(1, 1).SetValue(appliedCoverage);
                            WriteQuestionSheet(workbook.AddWorksheet("النتائج"), exportDistribution ?? exportDetails, context[0]);
                            if (exportDistribution != null && exportDetails != null && exportDetails.Rows.Count > 0)
                                WriteReportSheet(workbook.AddWorksheet("التفاصيل"), exportDetails);
                        }
                        workbook.SaveAs(dialog.FileName);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { if (!IsDisposed) MessageBox.Show(ex.Message); }
                finally { if (!IsDisposed) { SetBusy(false); export.Enabled = true; } }
            }
        }

        private async Task WriteAllQuestions(XLWorkbook workbook)
        {
            var coverage = workbook.AddWorksheet("Report coverage");
            for (int number = 1; number <= Questions.Length; number++)
            {
                bool participation = number == Questions.Length;
                var cityReport = await ReadReportAsync(number, appliedCareers, appliedCities, appliedStart, appliedEnd);
                reportLifetime.Token.ThrowIfCancellationRequested();
                coverage.Cell(number, 1).SetValue(participation ? "19-22" : number.ToString());
                coverage.Cell(number, 2).SetValue(cityReport.Coverage);
                if (cityReport.Cities.Count == 0) continue;
                var report = CombineReports(cityReport);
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
