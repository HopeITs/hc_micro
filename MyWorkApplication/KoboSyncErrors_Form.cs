using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using MyWorkApplication.Classes;
using MyWorkApplication.Properties;

namespace MyWorkApplication
{
    public partial class KoboSyncErrors_Form : Form
    {
        private readonly string database=Program.selected_database;
        private readonly string connectionString=Program.ConnectionString;
        public KoboSyncErrors_Form() { InitializeComponent(); }
        private void Form_Load(object sender,EventArgs e)
        {
            bool dark=Settings.Default.theme=="Dark";
            BackColor=dark?NewTheme.light_grey3:NewTheme.light_grey1;
            ForeColor=dark?Color.White:NewTheme.light_grey4;
            grid.BackgroundColor=dark?NewTheme.dark_grey2:Color.White;
            grid.DefaultCellStyle.BackColor=grid.BackgroundColor;grid.DefaultCellStyle.ForeColor=ForeColor;
            grid.DefaultCellStyle.SelectionBackColor=NewTheme.light_grey2;grid.DefaultCellStyle.SelectionForeColor=Color.Black;
            grid.ColumnHeadersDefaultCellStyle.BackColor=NewTheme.light_red;grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=NewTheme.light_red;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor=Color.White;
            details.BackColor=grid.BackgroundColor;details.ForeColor=ForeColor;
            refresh.BackColor=BackColor;refresh.ForeColor=ForeColor;
            Reload();
        }
        private void Refresh_Click(object sender,EventArgs e) { Reload(); }
        private void Reload()
        {
            try
            {
                if(database!=Program.selected_database || connectionString!=Program.ConnectionString)
                    throw new InvalidOperationException("تغيرت قاعدة البيانات. أغلق نافذة الأخطاء ثم افتحها مجدداً.");
                DataTable rows=new KoboSubmission().Get_Local_Import_Errors();
                rows.Columns.Add("User_Message");
                foreach(DataRow row in rows.Rows)
                {
                    string message=row["Error_Message"].ToString();
                    int technical=message.IndexOf("Technical details:",StringComparison.Ordinal);
                    if(technical>=0) message=message.Substring(0,technical).Trim();
                    else message=KoboSyncUserMessages.ImportError(row,new InvalidOperationException(message));
                    row["User_Message"]=message;
                }
                grid.DataSource=rows;
                grid.Columns["Error_Message"].Visible=false;
                grid.Columns["ID"].HeaderText="رقم السجل";grid.Columns["ID"].FillWeight=35;
                grid.Columns["Kobo_Submission_ID"].HeaderText="سجل كوبو";grid.Columns["Kobo_Submission_ID"].FillWeight=55;
                grid.Columns["Kobo_Form_Name"].HeaderText="النموذج";
                grid.Columns["Updated_At"].HeaderText="آخر تحديث";grid.Columns["Updated_At"].FillWeight=65;
                grid.Columns["User_Message"].HeaderText="المشكلة";grid.Columns["User_Message"].FillWeight=220;
                if(rows.Rows.Count==0) details.Text="لا توجد أخطاء مزامنة تحتاج إلى متابعة في قاعدة البيانات الحالية.";
                else Selection_Changed(this,EventArgs.Empty);
            }
            catch(Exception ex) { details.Text=ex.Message; }
        }
        private void Selection_Changed(object sender,EventArgs e)
        {
            DataRowView row=grid.CurrentRow==null?null:grid.CurrentRow.DataBoundItem as DataRowView;
            details.Text=row==null?"":Convert.ToString(row.Row["User_Message"]);
        }
    }
}
