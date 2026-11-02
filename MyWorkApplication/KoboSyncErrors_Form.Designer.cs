namespace MyWorkApplication
{
    partial class KoboSyncErrors_Form
    {
        private System.ComponentModel.IContainer components=null;
        protected override void Dispose(bool disposing)
        { if(disposing && components!=null) components.Dispose();base.Dispose(disposing); }
        private void InitializeComponent()
        {
            this.layout=new System.Windows.Forms.TableLayoutPanel();
            this.grid=new System.Windows.Forms.DataGridView();
            this.details=new System.Windows.Forms.TextBox();
            this.refresh=new System.Windows.Forms.Button();
            this.SuspendLayout();this.layout.SuspendLayout();
            this.layout.Dock=System.Windows.Forms.DockStyle.Fill;
            this.layout.Padding=new System.Windows.Forms.Padding(18);
            this.layout.ColumnCount=1;this.layout.RowCount=3;
            this.layout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent,100F));
            this.layout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute,40F));
            this.layout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent,65F));
            this.layout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent,35F));
            this.refresh.Text="تحديث";this.refresh.Size=new System.Drawing.Size(100,34);
            this.refresh.FlatStyle=System.Windows.Forms.FlatStyle.Flat;
            this.refresh.Click+=new System.EventHandler(this.Refresh_Click);
            this.grid.Dock=System.Windows.Forms.DockStyle.Fill;this.grid.ReadOnly=true;
            this.grid.AllowUserToAddRows=false;this.grid.AllowUserToDeleteRows=false;
            this.grid.RowHeadersVisible=false;this.grid.MultiSelect=false;
            this.grid.SelectionMode=System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.grid.AutoSizeColumnsMode=System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.grid.EnableHeadersVisualStyles=false;
            this.grid.SelectionChanged+=new System.EventHandler(this.Selection_Changed);
            this.details.Dock=System.Windows.Forms.DockStyle.Fill;this.details.Multiline=true;
            this.details.ReadOnly=true;this.details.ScrollBars=System.Windows.Forms.ScrollBars.Vertical;
            this.layout.Controls.Add(this.refresh,0,0);this.layout.Controls.Add(this.grid,0,1);this.layout.Controls.Add(this.details,0,2);
            this.Controls.Add(this.layout);
            this.Font=new System.Drawing.Font("Microsoft Sans Serif",11F);
            this.AutoScaleMode=System.Windows.Forms.AutoScaleMode.Font;
            this.RightToLeft=System.Windows.Forms.RightToLeft.Yes;
            this.ClientSize=new System.Drawing.Size(1000,650);this.MinimumSize=new System.Drawing.Size(750,500);
            this.StartPosition=System.Windows.Forms.FormStartPosition.CenterParent;
            this.Name="KoboSyncErrors_Form";this.Text="أخطاء مزامنة كوبو";
            this.Load+=new System.EventHandler(this.Form_Load);
            this.layout.ResumeLayout(false);this.ResumeLayout(false);
        }
        private System.Windows.Forms.TableLayoutPanel layout;
        private System.Windows.Forms.DataGridView grid;
        private System.Windows.Forms.TextBox details;
        private System.Windows.Forms.Button refresh;
    }
}
