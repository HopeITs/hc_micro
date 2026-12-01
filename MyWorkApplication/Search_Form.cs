using System.Threading.Tasks;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.EMMA;
using DocumentFormat.OpenXml.Math;
using DocumentFormat.OpenXml.Office2010.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Vml.Office;
using DocumentFormat.OpenXml.Wordprocessing;
using MySql.Data.MySqlClient;
using MyWorkApplication.Classes;
using MyWorkApplication.Properties;
using MyWorkApplication.Visit_Forms;
using PresentationControls;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Security.Policy;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using static Google.Protobuf.Reflection.UninterpretedOption.Types;
using DataTable = System.Data.DataTable;
using Settings = MyWorkApplication.Properties.Settings;

namespace MyWorkApplication
{
    public partial class Search_Form : Form
    {
        private DataGridViewColumnSelector cs;
        private string ApplyDate_condition = "";
        private string FundedAmount_condition = "";
        private string FundedDate_condition = "";
        private string RequestedAmount_condition = "";
        private string lastvisit_condition = "";
        private string Original_Filter_String = "";

        private bool Hided;
        private int[] IDs_array, PIDs_array;
        private int MicroProject_ID, Person_ID, Family_ID, Image_ID, ExeFile_ID;
        private string[] P_Names_array;
        private int PW;

        private DataRow SelectedDataRow, LoanSelectedDataRow, PersonSelectedDataRow;
        private bool show_images;
        private List<string> searchBy_list;
        private int total_bind_count;

        private MainForm main_form;
        MySqlComponents MySS;
        NewTheme NewTheme;
        Select s; Log l;
        CheckList cl;
        Street st; SubCategory sub; Career career;
        bool user_mode;
        DataSet ds, combo_ds;
        private int tick;
        BindingSource bs = new BindingSource();
        string condition = "";

        public Search_Form(MainForm main_form)
        {
            InitializeComponent();
            this.main_form = main_form;
            reportingScope.InitializeCities(Program.User_In_Database, Program.selected_database);
        }

        public Search_Form(MainForm main_form
            , string FundType, string Type, string SubType
            , string Partners, string State
            , string Donor, string DonorGroup
            , string Category, string SubCategory, string Career
            , string Parish, string Age, string Sex, string MaritalStatus
            , string h_street, string w_street)
        {
            InitializeComponent();
            this.main_form = main_form;
            reportingScope.InitializeCities(Program.User_In_Database, Program.selected_database);

            user_mode = false;
            FundType_comboBox.Text = FundType;
            Type_comboBox.Text = Type;
            SubType_comboBox.Text = SubType;

            MP_Status_comboBox.Text = State;
            Partnership_comboBox.Text = Partners;

            Donor_comboBox.Text = Donor;
            DonorGroup_comboBox.Text = DonorGroup;

            Category_comboBox.Text = Category;
            SubCategory_comboBox.Text = SubCategory;
            Career_comboBox.Text = Career;

            P_Parish_comboBox.Text = Parish;
            Age_comboBox.Text = Age;
            Gender_comboBox.Text = Sex;
            MaritalStatus_comboBox.Text = MaritalStatus;

            HomeStreet_comboBox.Text = h_street;
            ProjectStreet_comboBox.Text = w_street;

            user_mode = true;
        }

        private void Search_Form_Load(object sender, EventArgs e)
        {
            try
            {
                MySS = new MySqlComponents();
                l = new Log();
                s = new Select();
                st = new Street();
                sub = new SubCategory();
                career = new Career();
                NewTheme = new NewTheme();
                cl = new CheckList();

                if (Settings.Default.theme == "Light") NewTheme.Search_ToLight(this, false);
                else NewTheme.Search_ToNight(this, false);

                PW = Search_panel.Height;
                Hided = true;
                Search_panel.Height = 0;
                MP_dataGridView.DoubleBuffered(true);

                //to scroll the show/hide lists 
                Hide_MenuItem.DropDown.Closing += Hide_MenuItem_Closing;
                Show_MenuItem.DropDown.Closing += Show_MenuItem_Closing;

                searchBy_list = new List<string>();
                searchBy_list.Add("Applications"); //0
                searchBy_list.Add("Family Members");
                
                searchBy_list.Add("Loans and Payments");
                searchBy_list.Add("Attachments"); 
                searchBy_list.Add("M&E Visits");
                searchBy_list.Add("Monitoring Visits(1 to 5)");
                searchBy_list.Add("Check Lists");
                searchBy_list.Add("Special Cases"); //7
                
                searchBy_list.Add("Project Required Materials"); 
                searchBy_list.Add("Project Power Sources");

                searchBy_list.Add("Home Power Sources"); //10
                searchBy_list.Add("Relief Aids");
                searchBy_list.Add("Aid Sources");   
                searchBy_list.Add("Assets");     
                searchBy_list.Add("Illnes & Medical Needs");
                searchBy_list.Add("Losses");
                searchBy_list.Add("Current Works");

                searchBy_list.Add("Work Experiences"); 
                searchBy_list.Add("Courses");
                searchBy_list.Add("Goals");         
                searchBy_list.Add("Educations");   //20
                searchBy_list.Add("Profession Meetings"); //21

                //searchBy_list.Add("Materials Purchased");


                for (int i = 0; i < searchBy_list.Count; i++)
                    SearchBy_comboBox.Items.Add(searchBy_list.ElementAt<string>(i));

                bs.ListChanged += bs_ListChanged;
                Bind_All_ComboBoxes();

                Check_UserPermission();
                SearchBy_comboBox.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        #region search and filter functions 
        private int filterReportType = -1;

        private void SearchBy_comboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (reportBusy || SearchBy_comboBox.SelectedItem == null) return;
            try
            {
                string previousApplyDate = ApplyDateFrom_label.Text;
                string previousFundedDate = FundedDateFrom_label.Text;
                Check_Visibility();
                if (filterReportType != CurrentReportType)
                {
                    ClearInactiveReportFilters(previousApplyDate, previousFundedDate);
                    filterReportType = CurrentReportType;
                }
                //MP_dataGridView.RowTemplate.Height = 28;

                tick = 0;
                timer1.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void ClearInactiveReportFilters(string previousApplyDate, string previousFundedDate)
        {
            foreach (var combo in filters_tableLayoutPanel.Controls.OfType<CheckBoxComboBox>())
                if (!combo.Visible) combo.ClearSelection();

            if (previousApplyDate != ApplyDateFrom_label.Text)
                ApplyDate_comboBox.ClearSelection();
            if (previousFundedDate != FundedDateFrom_label.Text)
                FundDate_comboBox.ClearSelection();

            if (!ApplyDate_checkBox.Visible || previousApplyDate != ApplyDateFrom_label.Text)
            {
                ApplyDate_checkBox.Checked = false;
                ApplyDate_condition = "";
            }
            if (!FundedDate_checkBox.Visible || previousFundedDate != FundedDateFrom_label.Text)
            {
                FundedDate_checkBox.Checked = false;
                FundedDate_condition = "";
            }
            if (!LastVisit_checkBox.Visible)
                LastVisit_checkBox.Checked = false;

            if (!RequestedFrom_textBox.Visible && !RequestedTo_textBox.Visible)
            {
                RequestedFrom_textBox.Text = RequestedTo_textBox.Text = "";
                RequestedAmount_condition = "";
            }
            if (!FundedFrom_textBox.Visible && !FundedTo_textBox.Visible)
            {
                FundedFrom_textBox.Text = FundedTo_textBox.Text = "";
                FundedAmount_condition = "";
            }
        }
        private async void timer1_Tick(object sender, EventArgs e)
        {
            timer1.Stop();
            if (reportBusy) return;
            if (tick == 0)
            {
                try
                {
                    BeginReport();
                    user_mode = false;
                    // Set cursor as hourglass
                    Cursor.Current = Cursors.WaitCursor;
                    ResetSearchBinding();
                    user_mode = true;

                    // applications //
                    if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(0))
                    {
                        await bind_Applications();
                    }
                    // families //
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(1))
                    {
                        await FamilyMember_bind();
                    }
                    // Loans //
                    else if (CurrentReportType == 2)
                    {
                        await Loan_bind();
                    }
                    // Attachments //
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(3))
                    {
                        await bind_Images();
                    }
                    // Visits //
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(4))
                    {
                        await bind_Visits();
                    }
                    // New Visit Forms //
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(5))
                    {
                        await bind_NewVisits();
                    }
                    // Check Lists //
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(6))
                    {
                        await bind_CheckList();
                    }
                    // Special Cases //
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(7))
                    {
                        await bind_SpecialCases();
                    }
                    // Materials Required //
                    //else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(8))
                    //{
                    //    bind_Materials();
                    //}
                    // Aid Sources //
                    //else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(9))
                    //{
                    //    bind_AidSources();
                    //}

                    // Materials Purchased //
                    //else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(10))
                    //{
                    //    bind_Purchasing();
                    //}

                    //P. Project Required Materials
                    //P. Project Power Sources
                    else if ((SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(8))
                         || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(9)))
                        await bind_project_tables();

                    //B. Aid Sources
                    //B. Assets  //B. Cources
                    //B. Goals   //B. Relief Aids //B. Illnes & Medical Needs
                    //B. Losses  //B. Home Power Sources
                    //B. Current Works //B. Work Experiences
                    else if ((SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(10))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(11))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(12))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(13))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(14))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(15))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(16))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(17))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(18))
                    || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(19)))
                        await bind_person_tables();
                    //B. Educations
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(20))
                        await bind_Educations();
                    else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(21))
                        await bind_ProfessionMeetings();

                    tick++;
                    // Use of the DataGridViewColumnSelector
                    cs = new DataGridViewColumnSelector(MP_dataGridView);
                    cs.MaxHeight = 100;
                    cs.Width = 150;
                    restore_visible_columns(SearchBy_comboBox.SelectedIndex);

                    SearchToolBar.SetColumns(MP_dataGridView.Columns);
                    Bind_Show_Hide_ToolStrip();

                    Color_Duplicate_Beneficiaries();

                    // Set cursor as default arrow
                    Cursor.Current = Cursors.Default;
                    FinishSearchReport();
                }
                catch (OperationCanceledException) { ClearReport("Cancelled — run the report again."); }
                catch (Exception ex) { ClearReport("Incomplete — " + ex.Message); }
                finally { EndReport(); }
            }
            else
            {
                timer1.Stop();
            }
        }

        private void Category_comboBox_Leave(object sender, EventArgs e)
        {
            try
            {
                if (user_mode)
                {
                    if (Category_comboBox.Text != "" && Category_comboBox.Visible)
                        SubCategory_bind(Program.getSelectedItems_CheckboxComboBox(Category_comboBox, false));

                    //SearchBy_comboBox_SelectedIndexChanged(sender, e);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void SubCategory_comboBox_Leave(object sender, EventArgs e)
        {
            try
            {
                if (user_mode)
                {
                    if (SubCategory_comboBox.Text != "" && SubCategory_comboBox.Visible)
                        Career_bind(Program.getSelectedItems_CheckboxComboBox(SubCategory_comboBox, false));

                    //SearchBy_comboBox_SelectedIndexChanged(sender, e);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void Donor_comboBox_Leave(object sender, EventArgs e)
        {
            try
            {
                if (user_mode)
                {
                    if (Donor_comboBox.Text != "" && Donor_comboBox.Visible)
                        DonorGroup_bind(Program.getSelectedItems_CheckboxComboBox(Donor_comboBox, false));

                    //SearchBy_comboBox_SelectedIndexChanged(sender, e);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void Type_comboBox_Leave(object sender, EventArgs e)
        {
            try
            {
                if (user_mode)
                {
                    if (Type_comboBox.Text != "" && Type_comboBox.Visible)
                        SubType_bind(Program.getSelectedItems_CheckboxComboBox(Type_comboBox, false));

                    //SearchBy_comboBox_SelectedIndexChanged(sender, e);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void ApplyFilter_button_Click(object sender, EventArgs e)
        {
            try
            {
                if (user_mode)
                {
                    SearchBy_comboBox_SelectedIndexChanged(sender, e);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        #endregion

        private void Check_UserPermission()
        {
            switch (Program.role)
            {
                case 1: //admin  
                case 3: //Financial 
                case 8: //admin l0
                    break;
                case 2: //Data
                case 4: //Guest 
                case 6: //Out Of Service
                case 7: //Lawful
                case 9: //Media
                    {
                        SearchBy_comboBox.Items.Remove("Loans and Payments");
                    }
                    break;
            }
        }
        
        private void Check_Visibility()
        {
            ApplyDateFrom_label.Text = "Apply Date:";
            if (Sum_FamilyMembers_label.Visible) Sum_FamilyMembers_label.Visible = false;
            if (visit_statistics_tableLayoutPanel.Visible) visit_statistics_tableLayoutPanel.Visible = false;
            if (Financial_tableLayoutPanel.Visible) Financial_tableLayoutPanel.Visible = false;
            FundedDateFrom_label.Text = CurrentReportType == 2 ? "Paid Date:" : "Fund Date:";
            if (Export_usd_label.Visible) Export_usd_label.Visible = false;
            if (showHideProfileImagesToolStripMenuItem.Visible) showHideProfileImagesToolStripMenuItem.Visible = false;
            if (Delete_button.Visible) Delete_button.Visible = false;
            LastVisit_checkBox.Visible = false;

            // applications //
            if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(0))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible =
                    P_Parish_comboBox.Visible = Age_comboBox.Visible =
                    Gender_comboBox.Visible = MaritalStatus_comboBox.Visible =
                    HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = true;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_comboBox.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible
                    = true;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible =
                    ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;
                //Requested_checkBox.Visible = Funded_checkBox.Visible = 

                showHideProfileImagesToolStripMenuItem.Visible = true;
                Sum_FamilyMembers_label.Visible = true;
            }
            // families //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(1))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible =
                    P_Parish_comboBox.Visible = Age_comboBox.Visible = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible =
                    HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = false;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible
                    = false;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible =
                    ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = false;
                //Requested_checkBox.Visible = Funded_checkBox.Visible = 

                //delete button//
                if (Program.role == 1 || Program.role == 8)
                    Delete_button.Visible = true;
                else Delete_button.Visible = false;
            }
            // Loans //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(2))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible
                    = true;
                P_Parish_comboBox.Visible = Age_comboBox.Visible
                    = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
                    = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = false;


                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = true;

                P_Parish_label.Visible = Age_label.Visible
                    = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible
                    = false;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible =
                    from_label1.Visible = to_label1.Visible = year_label1.Visible =
                    from_label2.Visible = to_label2.Visible = year_label2.Visible =
                    ApplyDateFrom_label.Visible = FundedDateFrom_label.Visible =
                    ApplyDateFrom_dateTimePicker.Visible = ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_DateTimePicker.Visible = FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;
                //Requested_checkBox.Visible = Funded_checkBox.Visible =  

                Export_usd_label.Visible = Export_sp_label.Visible =
                Remaining_sp_label.Visible = Import_sp_label.Visible =
                Returned_sp_label.Visible = Net_sp_label.Visible = true;

                Financial_tableLayoutPanel.Visible = true;
            }
            // Attachments //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(3))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible
                    = true;
                P_Parish_comboBox.Visible = Age_comboBox.Visible
                    = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
                    = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = false;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = true;

                P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible = false;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible =
                    from_label1.Visible = to_label1.Visible = year_label1.Visible =
                    from_label2.Visible = to_label2.Visible = year_label2.Visible =
                    ApplyDateFrom_label.Visible = FundedDateFrom_label.Visible =
                    ApplyDateFrom_dateTimePicker.Visible = ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_DateTimePicker.Visible = FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = false;
                //Requested_checkBox.Visible = Funded_checkBox.Visible =

                showHideProfileImagesToolStripMenuItem.Visible = true;
            }
            // Visits //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(4))
            {
                //statistics table
                visit_statistics_tableLayoutPanel.Visible = true;

                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                FundDate_comboBox.Visible = ApplyDate_comboBox.Visible
                 = true;
                P_Parish_comboBox.Visible = Age_comboBox.Visible
                    = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
                    = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = false;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = true;
                P_Parish_label.Visible = Age_label.Visible
                    = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible
                    = false;

                ApplyDateFrom_label.Text = "Visit Date:";
                from_label1.Visible = to_label1.Visible = year_label1.Visible =
                    ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;

                from_label2.Visible = to_label2.Visible = year_label2.Visible =
                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible = false;
            }
            // New Visit Forms //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(5))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible =
                    P_Parish_comboBox.Visible = Age_comboBox.Visible = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
                    = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = true;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible
                    = true;

                LastVisit_checkBox.Visible = true;
                ApplyDateFrom_label.Text = "Visit Date:";
                ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible = false;
                //Requested_checkBox.Visible = Funded_checkBox.Visible =  
            }
            // Checklists //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(6))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible =
                    P_Parish_comboBox.Visible = Age_comboBox.Visible
                    = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
                    = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = false;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = P_Parish_label.Visible = Age_label.Visible
                    = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible = false;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible = RequestedFrom_label.Visible =
                        FundedFrom_textBox.Visible = FundedTo_textBox.Visible = FundedFrom_label.Visible =
                            ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                            ApplyDateTo_DateTimePicker.Visible =
                            FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                            FundedDateTo_DateTimePicker.Visible =
                            ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = false;
                //Requested_checkBox.Visible = Funded_checkBox.Visible = 
            }
            // Special Cases //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(7))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                FundDate_comboBox.Visible = ApplyDate_comboBox.Visible
                 = true;
                P_Parish_comboBox.Visible = Age_comboBox.Visible
                    = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
                    = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible = false;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = true;
                P_Parish_label.Visible = Age_label.Visible
                    = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible = false;

                ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible = false;
                //Requested_checkBox.Visible = Funded_checkBox.Visible = 
            }
            
            // Materials Required //
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(8))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                FundDate_comboBox.Visible = ApplyDate_comboBox.Visible
                 = true;
                P_Parish_comboBox.Visible = Age_comboBox.Visible
                    = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
                    = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible = false;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = true;
                P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible = false;

                ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible = true;
                //Requested_checkBox.Visible = Funded_checkBox.Visible = 
            }
             
            //B. Aid Sources 
            //B. Assets  //B. Cources     //B. Educations 
            //B. Goals   //B. Relief Aids //B. Illnes & Medical Needs 
            //B. Losses  //B. Home Power Sources 
            //B. Current Works //B. Work Experiences
            else if( (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(9))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(10))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(11))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(12))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(13))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(14))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(15))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(16))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(17))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(18))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(19))
                  || (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(20))
            ) {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible =
                    P_Parish_comboBox.Visible = Age_comboBox.Visible =
                    Gender_comboBox.Visible = MaritalStatus_comboBox.Visible =
                    HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = true;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = Category_label.Visible = SubCategory_label.Visible = Career_comboBox.Visible
                    = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
                    = P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible
                    = true;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible =
                    ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;
                //Requested_checkBox.Visible = Funded_checkBox.Visible = 
            }

            // Profession Meetings
            else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(21))
            {
                FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
                    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
                    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible =
                    P_Parish_comboBox.Visible = Age_comboBox.Visible =
                    Gender_comboBox.Visible = MaritalStatus_comboBox.Visible =
                    HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible
                    = false;

                Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible = true;

                FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
                    = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
                    = FundedDateFrom_label.Visible
                    = P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
                    = HomeStreet_label.Visible = ProjectStreet_label.Visible
                    = false;

                Category_label.Visible = SubCategory_label.Visible = Career_label.Visible = true;

                RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
                    RequestedFrom_label.Visible =
                    FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
                    FundedFrom_label.Visible =
                    FundedDateFrom_DateTimePicker.Visible =
                    FundedDateTo_DateTimePicker.Visible =
                    FundedDate_checkBox.Visible = false;

                ApplyDateFrom_label.Text = "Meeting Date:";
                ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
                    ApplyDateTo_DateTimePicker.Visible =
                    ApplyDate_checkBox.Visible = true;
            }

            // Materials Purchased //
            //else if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(10))
            //{
            //    FundType_comboBox.Visible = Type_comboBox.Visible = SubType_comboBox.Visible = Partnership_comboBox.Visible =
            //    MP_Status_comboBox.Visible = Donor_comboBox.Visible = DonorGroup_comboBox.Visible =
            //    Category_comboBox.Visible = SubCategory_comboBox.Visible = Career_comboBox.Visible =
            //    FundDate_comboBox.Visible = ApplyDate_comboBox.Visible
            //     = true;
            //    P_Parish_comboBox.Visible = Age_comboBox.Visible
            //        = Gender_comboBox.Visible = MaritalStatus_comboBox.Visible
            //        = HomeStreet_comboBox.Visible = ProjectStreet_comboBox.Visible = false;

            //    FundType_label.Visible = Type_label.Visible = SubType_label.Visible = Partnership_label.Visible
            //        = MP_Status_label.Visible = Donor_label.Visible = DonorGroup_label.Visible
            //        = Category_label.Visible = SubCategory_label.Visible = Career_label.Visible
            //        = FundedDateFrom_label.Visible = ApplyDateFrom_label.Visible
            //        = true;
            //    P_Parish_label.Visible = Age_label.Visible = Gender_label.Visible = MaritalStatus_label.Visible
            //        = HomeStreet_label.Visible = ProjectStreet_label.Visible = false;

            //    ApplyDateFrom_label.Visible = ApplyDateFrom_dateTimePicker.Visible =
            //        ApplyDateTo_DateTimePicker.Visible =
            //        FundedDateFrom_label.Visible = FundedDateFrom_DateTimePicker.Visible =
            //        FundedDateTo_DateTimePicker.Visible =
            //        ApplyDate_checkBox.Visible = FundedDate_checkBox.Visible = true;

            //    RequestedFrom_textBox.Visible = RequestedTo_textBox.Visible =
            //        RequestedFrom_label.Visible =
            //        FundedFrom_textBox.Visible = FundedTo_textBox.Visible =
            //        FundedFrom_label.Visible = true;
            //    //Requested_checkBox.Visible = Funded_checkBox.Visible = 
            //}

             
        }

        public void Check_Conditions(string initial_cond)
        {
            condition = "";
            condition += initial_cond;

            //Fund Type
            if (FundType_comboBox.Text != "" && FundType_comboBox.Visible)
            {
                //condition += " and fundtype.Name like '" + FundType + "'";
                condition += " and fundtype.Name in ("
                    + ReportSelected(FundType_comboBox) + ")";
            }

            //Type
            if (Type_comboBox.Text != "" && Type_comboBox.Visible)
            {
                //condition += " and microprojecttype.Name like '" + Type + "'";
                condition += " and microprojecttype.Name in ("
                    + ReportSelected(Type_comboBox) + ")";
            }

            //Sub Type
            if (SubType_comboBox.Text != "" && SubType_comboBox.Visible)
            {
                //condition += " and microprojectsubtype.Name like '" + SubType + "'";
                condition += " and microprojectsubtype.Name in ("
                    + ReportSelected(SubType_comboBox) + ")";
            }

            //Partners
            if (Partnership_comboBox.Text != "" && Partnership_comboBox.Visible)
            {
                if (Partnership_comboBox.Text.Contains("شراكة"))
                    condition += " and Partnership > 1 ";

                if (Partnership_comboBox.Text.Contains("فردي"))
                    condition += " and Partnership = 1 ";
            }

            //MP Status
            if (MP_Status_comboBox.Text != "" && MP_Status_comboBox.Visible)
            {
                condition += " and state.Name_Ar in ("
                    + ReportSelected(MP_Status_comboBox) + ")";
            }
            //Donor
            if (Donor_comboBox.Text != "" && Donor_comboBox.Visible)
            {
                //condition += " and donor.Name like '" + Donor + "'";
                condition += " and donor.Name in ("
                    + ReportSelected(Donor_comboBox) + ")";
            }
            //Donor Group
            if (DonorGroup_comboBox.Text != "" && DonorGroup_comboBox.Visible)
            {
                condition += " and donorgroup.Name in ("
                    + ReportSelected(DonorGroup_comboBox) + ")";
            }
            //Parish
            if (P_Parish_comboBox.Text != "" && P_Parish_comboBox.Visible)
            {
                //if (Parish == "Christian")
                //    condition += " and parish.Name_en not like  N'Muslim'";
                //else condition += " and parish.Name_en like  N'" + Parish + "'";
                condition += " and parish.Name_en in ("
                    + ReportSelected(P_Parish_comboBox) + ")";
            }

            //Category
            if (Category_comboBox.Text != "" && Category_comboBox.Visible)
            {
                condition += " and C.Name in ("
                    + ReportSelected(Category_comboBox) + ")";
            }
            //SUBCategory
            if (SubCategory_comboBox.Text != "" && SubCategory_comboBox.Visible)
            {
                condition += " and sub.Name in ("
                    + ReportSelected(SubCategory_comboBox) + ")";
            }
            //Career
            if (Career_comboBox.Text != "" && Career_comboBox.Visible)
            {
                condition += " and career.Name in ("
                    + ReportSelected(Career_comboBox) + ")";
            }
            //Marital Status
            if (MaritalStatus_comboBox.Text != "" && MaritalStatus_comboBox.Visible)
            {
                condition += " and maritalstatus.Name in ("
                    + ReportSelected(MaritalStatus_comboBox) + ")";
            }

            //Age 
            if (Age_comboBox.Text != "" && Age_comboBox.Visible)
            {
                DataRow[] rows
                    = combo_ds.Tables[9].Select("Name in ("
                    + Program.getSelectedItems_CheckboxComboBox(Age_comboBox, true) + ")");

                condition += " and TIMESTAMPDIFF(YEAR, `P_DOB`, MP_DateOfRequest) BETWEEN "
                    + rows[0][2].ToString() + " and " + rows[0][3].ToString();
            }
            //Gender
            if (Gender_comboBox.Text != "" && Gender_comboBox.Visible)
            {
                if (Gender_comboBox.Text.Contains("ذكر")) condition += " and P_Sex like N'%ذكر%'";
                if (Gender_comboBox.Text.Contains("أنثى")) condition += " and P_Sex like N'%أنثى%'";
            }

            //Home Street
            if (HomeStreet_comboBox.Text != "" && HomeStreet_comboBox.Visible)
            {
                condition += " and h_street.Name in ("
                    + ReportSelected(HomeStreet_comboBox) + ")";
            }

            //Project Street 
            if (ProjectStreet_comboBox.Text != "" && ProjectStreet_comboBox.Visible)
            {
                condition += " and w_street.Name in ("
                    + ReportSelected(ProjectStreet_comboBox) + ")";
            }

            if (CurrentReportType == 2)
            {
                condition += LoanDateConditions();
            }
            else if (CurrentReportType == 0)
            {
                condition += ApplyDateFilter("microproject.MP_DateOfRequest");
                condition += FundingDateFilter("microproject.MP_ID");
            }
            else if (CurrentReportType == 4 || CurrentReportType == 5)
            {
                condition += FundingDateFilter("MP.MP_ID");
            }
            else
            {
                if (ApplyDate_checkBox.Visible && ApplyDate_checkBox.Checked)
                    condition += ApplyDate_condition;
                if (FundedDate_checkBox.Visible && FundedDate_checkBox.Checked)
                    condition += FundedDate_condition;
            }

            //Requested Amount
            if (RequestedFrom_textBox.Visible || RequestedTo_textBox.Visible)
                condition += RequestedAmount_condition;

            //Funded Amount 
            if (FundedFrom_textBox.Visible || FundedTo_textBox.Visible)
                condition += FundedAmount_condition;
        }

        #region bind queries 
        private async Task bind_Applications()
        {
            try
            {
                string from = @" From `microproject` 
    LEFT JOIN `person_microproject` PMP on microproject.MP_ID = PMP.MicroProject_ID 
    LEFT JOIN `person` on person.P_ID = PMP.Person_ID  
    
    LEFT JOIN `maritalstatus` on person.P_MaritalStatus_ID = maritalstatus.ID 
    LEFT JOIN `parish` on person.P_Parish_ID = parish.ID 
    LEFT JOIN `category` C on microproject.Category_ID = C.ID 
    LEFT JOIN `subcategory` sub on microproject.SubCategory_ID = sub.ID  
    LEFT JOIN `career` on microproject.Career_ID = career.ID   
    LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = microproject.MP_ID
    LEFT JOIN `state` on state.ID = mps.State_ID  
    
    LEFT JOIN `street` w_street on microproject.MP_Street_ID = w_street.ID 
    LEFT JOIN `street` h_street on person.Street_ID = h_street.ID 
  
    LEFT JOIN `priest` priest1 on priest1.Priest_ID = person.P_Priest_ID
    LEFT JOIN `priest` priest2 on priest2.Priest_ID = person.P_Priest2_ID

    LEFT JOIN `loan` on loan.MicroProject_ID = microproject.MP_ID
    LEFT JOIN `donor` on donor.ID = microproject.MP_Donor 
    LEFT JOIN `donorgroup` on donorgroup.ID = microproject.DonorGroup_ID 
    
    LEFT JOIN `fundtype` on microproject.MP_FundType_ID = fundtype.ID 
    LEFT JOIN `microprojecttype` on microproject.MP_Type_ID = microprojecttype.ID 
    LEFT JOIN `microprojectsubtype` on microproject.MP_SubType_ID = microprojectsubtype.ID ";

                //, (CASE WHEN state.Name_Ar IN('مغلق','ملغى') 
                //   THEN CONCAT(
                //   TIMESTAMPDIFF(YEAR, Loan_DateTaken, mps.Date), ' سنة و ',
                //   MOD(TIMESTAMPDIFF(MONTH, Loan_DateTaken, mps.Date), 12), ' شهر' )
                //   ELSE '' END) AS 'مدة_الاستدامة'

                string query1 = @" Select MP_ID as 'رقم المشروع'  
  , CONCAT(P_FirstName, ' ', P_LastName) as 'المستفيد'  
  , P_FatherName as 'اسم الأب'  
  , P_MotherName as 'اسم الأم'  
 
  , (SELECT CONCAT(p.P_FirstName, ' ', p.P_FatherName, ' ', p.P_LastName) 
      From `person` p 
      left join `person_family` pf on p.P_ID = pf.Person_ID 
      left join relation on relation.id = pf.Relation_ID
      WHERE relation.Name like N'زوج/ة' 
      and pf.P_Provider_ID = PMP.Person_ID limit 1) as 'الزوج / الزوجة' 
 
 , P_FullName_en as 'Beneficiary Name' 
 , career.Name_en as 'Career'
 , career.Name    as 'المهنة'
 , MP_Name as 'وصف المشروع'   
 , MP_Speciality as 'الاختصاص'   

 , C.Name 'Category' 
 , sub.Name as 'Sub Category'

 , microprojecttype.Name as 'نوع المشروع'
 , microprojectsubtype.Name as 'تفصيل نوع المشروع' 

 , (select visit.VehicleNumber 
        from visit 
        where visit.Kind like 'V-op' 
        and visit.MicroProject_ID = MP_ID limit 1) as 'رقم لوحة المركبة'

 , fundtype.Name as 'نوع التمويل' 
 , MP_DateOfRequest as 'تاريخ التقديم'  
 
 , state.Name_Ar as 'حالة المشروع' 
 , mps.Date as 'تاريخ الحالة'  
 , (select count(*) 
        from microproject_state 
        where microproject_state.MicroProject_ID = MP_ID) as 'عدد الحالات'
  
 , Loan_DateTaken as 'تاريخ التمويل' 
 , IFNULL(Loan_Amount,0) as 'مبلغ التمويل'
 , IFNULL(donor.Name,'') as 'الجهة الممولة' 
 , IFNULL(donorgroup.Name,'') as 'المجموعة' 

 , TIMESTAMPDIFF(MONTH, MP_DateOfRequest, Loan_DateTaken) as 'مدة الانتظار /شهر' 
 
 
 , (CASE WHEN state.Name_Ar IN('مغلق','ملغى') 
    THEN CONCAT(
        TIMESTAMPDIFF(YEAR, Loan_DateTaken, mps.Date), '.',
        MOD(TIMESTAMPDIFF(MONTH, Loan_DateTaken, mps.Date), 12))
    WHEN state.Name_Ar IN('ممول', 'منتهي')
    THEN CONCAT(
        TIMESTAMPDIFF(YEAR, Loan_DateTaken, NOW()), '.',
        MOD(TIMESTAMPDIFF(MONTH, Loan_DateTaken, NOW()), 12))
    ELSE '' END) AS 'مدة الاستدامة /سنة'
 
 , (CASE IsContentUpdated WHEN 0 THEN N'لا' ELSE N'نعم' End) as 'تبديل المشروع' 

 , IFNULL(P_DOB,'1900') as 'المواليد'  
 , TIMESTAMPDIFF(YEAR, IFNULL(P_DOB,'1900'), MP_DateOfRequest) AS 'العمر عند تقديم الطلب'

 , parish.Name_en as 'الطائفة'

 , IFNULL(priest1.Priest_Name,'') as '1الكاهن'
 , IFNULL(priest2.Priest_Name,'') as '2الكاهن'
 
 , h_street.Name as 'منطقة السكن' 
 , P_HomeAddress as 'العنوان' 
 , P_RegistrationPlace as 'القيد' 
 , P_NationalNumber as 'الرقم الوطني' 
 , P_Mobile  as 'الموبايل' 
 , P_Mobile2 as 'الموبايل2' 

 ,  IFNULL(P_NumOfMembers,0) as 'عدد أفراد العائلة'
 ,  IFNULL(P_NumAtHome,0) as 'عدد أفراد المقيمين في المنزل'

 , (SELECT IFNULL(count(*) ,0)
   From `person` p 
   left join `person_family` pf on p.P_ID = pf.Person_ID  
   left join `personstate` on personstate.ID = p.P_State_ID
   left join relation on relation.id = pf.Relation_ID
   WHERE relation.Name like N'ابن/ة' 
   AND lower(personstate.Type) like 'active'
   AND pf.P_Provider_ID = PMP.Person_ID limit 1) as 'عدد الأبناء في المنزل' 

 , ( SELECT IFNULL(count(*) ,0)
   From `person` p 
   left join `person_family` pf on p.P_ID = pf.Person_ID  
   left join `personstate` on personstate.ID = p.P_State_ID
   left join relation on relation.id = pf.Relation_ID
   WHERE relation.Name like N'ابن/ة'
   AND lower(personstate.Type) like 'active'    
   AND TIMESTAMPDIFF(YEAR, p.P_DOB, MP_DateOfRequest) < 18
   AND pf.P_Provider_ID = person.P_ID limit 1 ) as 'عدد الأبناء تحت 18'
 
 , P_MilitaryService as 'خدمة العلم'
 , P_MilitaryService_Date as 'تاريخ التسريح'
 , P_MilitaryService_Note as 'وصف الحالة العسكرية' 
 , (case P_IsMilitaryInWar when 0 then 'لا' when 1 then 'نعم' else 'N/A' End) as 'الخدمة خلال الحرب'

 , P_Sex as 'الجنس'
 , maritalstatus.Name as 'الحالة الاجتماعية'
  
 , w_street.Name as 'منطقة المشروع'
 , MP_AddressAfterFund  as 'موقع المشروع' 
  
 , PMP.PersonType as 'صفة مقدم الطلب' 
  
 , PMP_ID as 'ID' 
 , P_ID as 'رقم المستفيد' 
 , microproject.ApplicationState as 'نوع الاستمارة'";

                if (show_images) query1 += @" ,(Select image.image_NewPath 
 from image left join imagetype on image.ImageType_ID = imagetype.ID
 where Person_ID = P_ID
 and MicroProject_ID = MP_ID 
 and imagetype.Name_en like 'Profile' limit 1 ) as 'الصورة' ";

                // use the public condition to use it when exporting applications
                string i_cond = " where Current_State = 1 ";
                Check_Conditions(i_cond);

                string order_by = " order by MP_ID DESC ";

                query1 += from + condition + order_by + ";";

                //count rows 
                //calculate sum of family members for all projects// 
                string query2 = "select IFNULL(count(DISTINCT MP_ID),0),IFNULL(sum(P_NumAtHome),0)" + from + condition + ";";

                ////////////////////////////////////////////////////////////////////
                string query = " ";
                query += query1 + query2;
                ////////////////////////////////////////////////////////////////////

                DataSet ds = await ReadReportAsync(query);

                MP_dataGridView.SuspendLayout();

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                MP_dataGridView.ResumeLayout();

                //////calculate sum of projects// 
                total_bind_count = 0;
                total_bind_count = Convert.ToInt32(ds.Tables[1].Rows[0][0].ToString());
                Count_label.Text = "Projects Count: " + total_bind_count.ToString("#,##0");

                //////calculate sum of family members for all projects//  
                Decimal sumObject = 0;
                sumObject = Convert.ToDecimal(ds.Tables[1].Rows[0][1].ToString());
                Sum_FamilyMembers_label.Text = "Members Count: " + sumObject.ToString("#,##0");

                MP_dataGridView.Columns["تاريخ التقديم"].DefaultCellStyle.Format = "dd/MM/yyyy";
                MP_dataGridView.Columns["تاريخ الحالة"].DefaultCellStyle.Format = "dd/MM/yyyy";
                MP_dataGridView.Columns["مبلغ التمويل"].DefaultCellStyle.Format = "#,##0";

                MP_dataGridView.Columns["رقم المشروع"].Width = 70;
                MP_dataGridView.Columns["عدد الحالات"].Width = 50;

                MP_dataGridView.Columns["رقم المشروع"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["تاريخ التقديم"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["Category"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["Sub Category"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["Career"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["نوع المشروع"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["نوع التمويل"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["الطائفة"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["الموبايل"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["الرقم الوطني"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["حالة المشروع"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["الجهة الممولة"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["المجموعة"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["خدمة العلم"].DefaultCellStyle.Alignment =
                    DataGridViewContentAlignment.MiddleCenter;

                MP_dataGridView.Columns["رقم المشروع"].Frozen = true;

                var dgC1 = MP_dataGridView.Columns["رقم المستفيد"];
                dgC1.Visible = false;
                var dgC2 = MP_dataGridView.Columns["ID"];
                dgC2.Visible = false;

                // Add State History Button //
                var colCB = new DataGridViewButtonColumn();
                colCB.Name = "StateHistory";
                colCB.HeaderText = "حالات المشروع";
                colCB.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                colCB.FlatStyle = FlatStyle.Flat;
                MP_dataGridView.Columns.Insert(17, colCB); // add after state
                MP_dataGridView.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                MP_dataGridView.Columns["StateHistory"].Width = 80;

                // /////////////////////////////////////////////////// 
                //if (show_images)
                //{
                //    var column = MP_dataGridView.Columns["#"];
                //    column.Width = 70;
                //    ((DataGridViewImageColumn)MP_dataGridView.Columns["#"]).ImageLayout = DataGridViewImageCellLayout.Zoom;
                //}  
                //foreach (var r in allrows.Except(dupRos))
                //    r.DefaultCellStyle.BackColor = Color.White;

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }

        private async Task FamilyMember_bind()
        {
            string query = @" select p.P_ID as 'رقم الفرد'
, f.F_Number as 'رقم دفتر العائلة'
, CONCAT(P_FirstName, ' ' , P_LastName) as 'الفرد'
, P_FatherName as 'اسم الأب'
, P_MotherName as 'اسم الأم'

, relation.Name as 'الصفة'
, p.P_NationalNumber as 'الرقم الوطني'
, p.P_Sex as 'الجنس'
, p.P_DOB as 'تاريخ الولادة'
, personstate.Name as 'حالة الإقامة'

, case pf.HasWork when 1 then 'نعم' when 0 then 'لا' else '' end as 'يعمل'
, pf.Work_Name as 'العمل'

, PMP.MicroProject_ID as 'رقم المشروع'
, pf.P_Provider_ID as 'رقم المستفيد'
, pf.Family_ID as 'رقم العائلة'

    From `person` p 
    left join `person_family` pf on p.P_ID = pf.Person_ID  
    left join `family` f on f.F_ID = pf.Family_ID 
    left join `person_microproject` PMP on PMP.Person_ID = p.P_ID 
    left join `maritalstatus` on maritalstatus.ID = p.P_MaritalStatus_ID  
    left join `personstate` on personstate.ID = p.P_State_ID 
    left join `microproject` on PMP.MicroProject_ID = microproject.MP_ID
    left join `relation` on relation.ID = pf.Relation_ID 
    left join `career` on career.ID = microproject.Career_ID ";

            var i_cond = " where 1 ";
            Check_Conditions(i_cond);
            query += condition;

            DataSet ds = await ReadReportAsync(query);

            MP_dataGridView.DataSource = null;
            MP_dataGridView.Columns.Clear();
            MP_dataGridView.Rows.Clear();
            MP_dataGridView.ColumnHeadersVisible = false;
            MP_dataGridView.RowHeadersVisible = false;

            bs.DataSource = ds.Tables[0];
            MP_dataGridView.DataSource = bs;

            var dgC1 = MP_dataGridView.Columns["رقم المستفيد"];
            MP_dataGridView.Columns["تاريخ الولادة"].DefaultCellStyle.Format = "dd/MM/yyyy";
            dgC1.Visible = false;
            Count_label.Text = "All: " + ds.Tables[0].Rows.Count.ToString("#,##0");

            MP_dataGridView.Columns["رقم العائلة"].Width = 60;
            //MP_dataGridView.Columns["رقم دفتر العائلة"].Width = MP_dataGridView.Columns["اسم الأم"].Width =
            //    MP_dataGridView.Columns["الصفة"].Width = MP_dataGridView.Columns["الحالة الاجتماعية"].Width = 100;

            MP_dataGridView.Columns["رقم العائلة"].DefaultCellStyle.Alignment =
            //MP_dataGridView.Columns["الحالة"].DefaultCellStyle.Alignment =
                MP_dataGridView.Columns["رقم دفتر العائلة"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["تاريخ الولادة"].DefaultCellStyle.Alignment =
                        //MP_dataGridView.Columns["الحالة الاجتماعية"].DefaultCellStyle.Alignment =
                            MP_dataGridView.Columns["الصفة"].DefaultCellStyle.Alignment =
                                    DataGridViewContentAlignment.MiddleCenter;

            MP_dataGridView.ColumnHeadersVisible = true;
            MP_dataGridView.RowHeadersVisible = true;
        }

        private async Task Loan_bind()
        {
            MP_dataGridView.DataSource = null;
            MP_dataGridView.Columns.Clear();
            MP_dataGridView.Rows.Clear();
            MP_dataGridView.ColumnHeadersVisible = false;
            MP_dataGridView.RowHeadersVisible = false;

            var i_cond = "where Current_State = 1 ";
            Check_Conditions(i_cond);

            loadedLoanSummary = null;
            bool useReportSummary = CrossCityReport || loanPaymentDateCondition != "";
            string loanQuery = s.BuildLoanReportQuery("", condition, loanPaymentDateCondition);
            if (useReportSummary)
                loanQuery += ";" + s.BuildFilteredLoanSummaryQuery(
                    Donor_comboBox.Text == "" ? "" : ReportSelected(Donor_comboBox), loanPaymentDateCondition);
            DataSet loanData = await ReadReportAsync(loanQuery);
            if (useReportSummary)
            {
                loadedLoanSummary = loanData.Tables[1];
                BindLoanSummary(loadedLoanSummary);
            }
            bs.DataSource = loanData.Tables[0];
            MP_dataGridView.DataSource = bs;

            MP_dataGridView.Columns["تاريخ استلام القرض"].DefaultCellStyle.Format
                = MP_dataGridView.Columns["تاريخ آخر دفعة مدفوعة"].DefaultCellStyle.Format
                = MP_dataGridView.Columns["تاريخ الدفعة المستحقة"].DefaultCellStyle.Format
                = "dd/MM/yyyy";

            MP_dataGridView.Columns["القرض (sp)"].DefaultCellStyle.Format
                = MP_dataGridView.Columns["القرض (usd)"].DefaultCellStyle.Format
                = MP_dataGridView.Columns["القسط"].DefaultCellStyle.Format
                = MP_dataGridView.Columns["المبلغ المدفوع"].DefaultCellStyle.Format
                = MP_dataGridView.Columns["المبلغ المتبقي"].DefaultCellStyle.Format
                = MP_dataGridView.Columns["المبلغ المطلوب استرداده"].DefaultCellStyle.Format = "N2";

            MP_dataGridView.Columns["عدد الدفعات المتبقية"].DefaultCellStyle.Format = "N1";

            var dgc1 = MP_dataGridView.Columns["ID"];
            dgc1.Visible = false;



            decimal count = CountReportRows(loanData.Tables[0]);
            Count_label.Text = "All: " + count.ToString("#,##0");

            MP_dataGridView.Columns["رقم المشروع"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["القسط"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["عدد الدفعات المتبقية"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["عدد الدفعات المدفوعة"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["عدد الدفعات الكلي"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["تاريخ استلام القرض"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["القرض (sp)"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["القرض (usd)"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["نسبة الاسترجاع"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["المجموعة"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["رقم الإيصال"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["المبلغ المطلوب استرداده"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["المبلغ المدفوع"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["تاريخ آخر دفعة مدفوعة"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["تاريخ الدفعة المستحقة"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["المبلغ المتبقي"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["أشهر التأخير"].DefaultCellStyle.Alignment
                = MP_dataGridView.Columns["الدفعات المستحقة والغير مدفوعة"].DefaultCellStyle.Alignment
                = DataGridViewContentAlignment.MiddleCenter;


            MP_dataGridView.Columns["رقم المشروع"].Frozen = true;

            MP_dataGridView.ColumnHeadersVisible = true;
            MP_dataGridView.RowHeadersVisible = true;
        }

        private async Task bind_Images()
        {
            var from = @" from `image` 
 left OUTER join `imagetype` on image.ImageType_ID = imagetype.ID  
 left OUTER join `microproject` MP on image.MicroProject_ID = MP.MP_ID  
 LEFT OUTER join `person_microproject` PMP on PMP.MicroProject_ID = MP.MP_ID  
 LEFT OUTER join `person` P on P.P_ID = PMP.Person_ID  
 LEFT OUTER join `category` C on MP.Category_ID = C.ID  
 LEFT OUTER join `subcategory` sub on MP.SubCategory_ID = sub.ID  
 LEFT OUTER join `career` on MP.Career_ID = career.ID 
 LEFT OUTER JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
 LEFT OUTER JOIN `state` on state.ID = mps.State_ID 
 Left OUTER join `donor` on donor.ID = MP.MP_Donor
 LEFT OUTER join `loan` L on L.MicroProject_ID = MP.MP_ID
 LEFT OUTER join `donorgroup` on donorgroup.ID = MP.DonorGroup_ID
 LEFT OUTER JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
 LEFT OUTER JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
 LEFT OUTER JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID  ";

            string query = @"SELECT Image_ID as 'ID' 
 , image.MicroProject_ID as 'رقم المشروع' 
 , CONCAT(P_FirstName, ' ' , P_LastName , ' ابن/ة ', P_FatherName) as 'المستفيد'
 , P_FullName_en as 'Beneficiary Name'
 , career.Name as 'المهنة' 
 , career.Name_en as 'Career'  
 , Image_NewPath as 'الصورة' 
 , imagetype.Name as 'النوع'
 , imagetype.Name_en as 'Image Type' ";

            var i_cond = " where Current_State = 1 ";
            Check_Conditions(i_cond);

            //get image types by user permissions//
            switch (Program.role)
            {
                case 1: //admin 
                case 8: //Admin_L0 
                    {
                        break;
                    }
                case 3: //Financial
                    {
                        condition += " and imagetype.Category like 'أوراق مالية - Financial' ";
                        break;
                    }
                case 7: //Lawful
                    {
                        condition += " and imagetype.Category like 'أوراق قانونية - Legal' ";
                        break;
                    }
                case 2: //Data 
                    {
                        condition += " and (imagetype.Category like 'ثبوتيات شخصية - Personal' "
                                   + " or imagetype.Category like 'أوراق قانونية - Legal') ";
                        break;
                    }
            }


            query += from + condition + " order by image.MicroProject_ID asc ";

            DataSet ds = await ReadReportAsync(query);

            MP_dataGridView.DataSource = null;
            MP_dataGridView.Columns.Clear();
            MP_dataGridView.Rows.Clear();
            MP_dataGridView.ColumnHeadersVisible = false;
            MP_dataGridView.RowHeadersVisible = false;

            bs.DataSource = ds.Tables[0];
            MP_dataGridView.DataSource = bs;

            var dgC2 = MP_dataGridView.Columns["ID"];
            dgC2.Visible = false;

            //count rows
            var sel = "select count(DISTINCT MP_ID) " + from + condition;
            decimal count = CountReportRows(ds.Tables[0]);
            Count_label.Text = "Projects Count: " + count.ToString("#,##0");


            MP_dataGridView.Columns["رقم المشروع"].Width = MP_dataGridView.Columns["النوع"].Width = 80;
            MP_dataGridView.Columns["الصورة"].Width = 200;

            MP_dataGridView.Columns["رقم المشروع"].DefaultCellStyle.Alignment =
                MP_dataGridView.Columns["النوع"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["الصورة"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            //if (show_images)
            //{
            //    var column = MP_dataGridView.Columns["#"];
            //    column.Width = 70;
            //    ((DataGridViewImageColumn)MP_dataGridView.Columns["#"]).ImageLayout = DataGridViewImageCellLayout.Zoom;
            //}

            MP_dataGridView.ColumnHeadersVisible = true;
            MP_dataGridView.RowHeadersVisible = true;
        }

        private async Task bind_Visits()
        {
            try
            {
                string visitDate_condition = ApplyDateFilter("visit.Date");
                string mevisitDate_condition = ApplyDateFilter("mevisit.Date");
                var from =
                    @" from `microproject` MP 
 left OUTER join `person_microproject` PMP  on PMP.MicroProject_ID = MP.MP_ID
 left OUTER join `person` P on P.P_ID = PMP.Person_ID 
 left OUTER join `category` C on MP.Category_ID = C.ID 
 LEFT OUTER join `subcategory` sub on MP.SubCategory_ID = sub.ID  
 LEFT OUTER join `career` on MP.Career_ID = career.ID

 LEFT OUTER JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
 LEFT OUTER JOIN `state` on state.ID = mps.State_ID

 Left OUTER join `donor` on donor.ID = MP.MP_Donor
 LEFT OUTER join `loan` L on L.MicroProject_ID = MP.MP_ID
 LEFT OUTER join `donorgroup` on donorgroup.ID = MP.DonorGroup_ID
 LEFT OUTER JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
 LEFT OUTER JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
 LEFT OUTER JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID 
";

                string query = @"SELECT  MP.MP_ID as 'رقم المشروع'
, Group_Concat(CONCAT(P_FirstName, ' ' , P_LastName , ' ابن/ة ', P_FatherName)) as 'المستفيد'
, P_FullName_en as 'Beneficiary Name'
, career.Name as 'المهنة' 
, career.Name_en as 'Career'  

, C.Name 'Category' 
, sub.Name as 'Sub Category' 

, (select MAX(Date) from visit where visit.MicroProject_ID = MP.MP_ID and Kind like '%op' " + visitDate_condition + ") as 'Opening'"
+ string.Concat(Enumerable.Range(1, 5).Select(stage =>
    ", MAX((SELECT MAX(mevisit.Date) FROM (" + MonitoringVisits + ") mevisit" +
    " WHERE (mevisit.Project_ID = MP.MP_ID OR (mevisit.Project_ID IS NULL AND mevisit.Person_ID = PMP.Person_ID))" +
    " AND mevisit.Number = '" + stage + "'" +
    mevisitDate_condition + ")) AS 'M" + stage + "'"))
+ ", (select MAX(Date) from visit where visit.MicroProject_ID = MP.MP_ID and Kind like '%cl' " + visitDate_condition + ") as 'Closing' "
+ from;

                string visit_query = @"SELECT  
      COUNT(DISTINCT CASE WHEN visit.`Kind` LIKE '%op' THEN visit.ID END) as 'sum op'
    , COUNT(DISTINCT CASE WHEN visit.`Kind` LIKE '%cl' THEN visit.ID END) as 'sum cl'
    , COUNT(DISTINCT visit.ID) as 'total visit'
   
    from visit
 LEFT OUTER join `microproject` MP on visit.MicroProject_ID = MP.MP_ID
 LEFT OUTER join `category` C on MP.Category_ID = C.ID 
 LEFT OUTER join `subcategory` sub on MP.SubCategory_ID = sub.ID  
 LEFT OUTER join `career` on MP.Career_ID = career.ID
 LEFT OUTER JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
 LEFT OUTER JOIN `state` on state.ID = mps.State_ID
 LEFT OUTER join `donor` on donor.ID = MP.MP_Donor 
 LEFT OUTER join `loan` L on L.MicroProject_ID = MP.MP_ID
 LEFT OUTER join `donorgroup` on donorgroup.ID = MP.DonorGroup_ID 
 LEFT OUTER JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
 LEFT OUTER JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
 LEFT OUTER JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID 
";

                string mevisit_query = @" SELECT
      COUNT(DISTINCT CASE WHEN mevisit.Number = '1' THEN mevisit.VisitKey END) as 'sum m1'
    , COUNT(DISTINCT CASE WHEN mevisit.Number = '2' THEN mevisit.VisitKey END) as 'sum m2'
    , COUNT(DISTINCT CASE WHEN mevisit.Number = '3' THEN mevisit.VisitKey END) as 'sum m3'
    , COUNT(DISTINCT CASE WHEN mevisit.Number = '4' THEN mevisit.VisitKey END) as 'sum m4'
    , COUNT(DISTINCT CASE WHEN mevisit.Number = '5' THEN mevisit.VisitKey END) as 'sum m5'
    , COUNT(DISTINCT mevisit.VisitKey) as 'total mevisit'

    from `microproject` MP
 LEFT OUTER join `person_microproject` PMP on MP.MP_ID = PMP.MicroProject_ID 
 LEFT OUTER join (" + MonitoringVisits + @") mevisit ON mevisit.Project_ID = MP.MP_ID
 OR (mevisit.Project_ID IS NULL AND mevisit.Person_ID = PMP.Person_ID)
 LEFT OUTER join `category` C on MP.Category_ID = C.ID 
 LEFT OUTER join `subcategory` sub on MP.SubCategory_ID = sub.ID  
 LEFT OUTER join `career` on MP.Career_ID = career.ID
 
 LEFT OUTER JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
 LEFT OUTER JOIN `state` on state.ID = mps.State_ID

 LEFT OUTER join `donor` on donor.ID = MP.MP_Donor  
 LEFT OUTER join `loan` L on L.MicroProject_ID = MP.MP_ID
 LEFT OUTER join `donorgroup` on donorgroup.ID = MP.DonorGroup_ID 
 LEFT OUTER JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
 LEFT OUTER JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
 LEFT OUTER JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID  ";

                var i_cond = " where Current_State = 1  ";
                Check_Conditions(i_cond);



                query += condition;
                if (visitDate_condition != "")
                    query += @" AND (
 EXISTS (SELECT 1 FROM visit WHERE visit.MicroProject_ID = MP.MP_ID
 AND (visit.Kind LIKE '%op' OR visit.Kind LIKE '%cl')" + visitDate_condition + @")
 OR EXISTS (SELECT 1 FROM (" + MonitoringVisits + @") mevisit
 WHERE (mevisit.Project_ID = MP.MP_ID OR (mevisit.Project_ID IS NULL AND mevisit.Person_ID = PMP.Person_ID))
 AND mevisit.Number IN ('1','2','3','4','5')" + mevisitDate_condition + "))";
                query += " Group By MP_ID; ";
                visit_query += condition + visitDate_condition + ";";
                mevisit_query += condition + mevisitDate_condition + " AND (mevisit.Project_ID IS NOT NULL OR PMP.PersonType LIKE 'مستفيد');";

                string all_query = query + visit_query + mevisit_query;

                DataSet ds = await ReadReportAsync(all_query, includeMonitoringVisits: true);

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                MP_dataGridView.Columns["Opening"].DefaultCellStyle.Format =
                    MP_dataGridView.Columns["M1"].DefaultCellStyle.Format =
                    MP_dataGridView.Columns["M2"].DefaultCellStyle.Format =
                    MP_dataGridView.Columns["M3"].DefaultCellStyle.Format =
                    MP_dataGridView.Columns["M4"].DefaultCellStyle.Format =
                    MP_dataGridView.Columns["M5"].DefaultCellStyle.Format =
                    MP_dataGridView.Columns["Closing"].DefaultCellStyle.Format = "dd/MM/yyyy";

                //count rows
                var sel = "select count(DISTINCT MP_ID) " + from + condition;
                decimal count = CountReportRows(ds.Tables[0]);
                Count_label.Text = "Projects Count: " + count.ToString("#,##0");


                MP_dataGridView.Columns["رقم المشروع"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["Opening"].DefaultCellStyle.Alignment
                        = MP_dataGridView.Columns["M1"].DefaultCellStyle.Alignment
                        = MP_dataGridView.Columns["M2"].DefaultCellStyle.Alignment
                        = MP_dataGridView.Columns["M3"].DefaultCellStyle.Alignment
                        = MP_dataGridView.Columns["M4"].DefaultCellStyle.Alignment
                        = MP_dataGridView.Columns["M5"].DefaultCellStyle.Alignment
                        = MP_dataGridView.Columns["Closing"].DefaultCellStyle.Alignment
                        = DataGridViewContentAlignment.MiddleCenter;

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;

                sumOp_label.Text = Convert.ToDecimal(ds.Tables[1].Rows[0]["sum op"]).ToString("#,##0");
                sumCl_label.Text = Convert.ToDecimal(ds.Tables[1].Rows[0]["sum cl"]).ToString("#,##0");
                sumM1_label.Text = Convert.ToDecimal(ds.Tables[2].Rows[0]["sum m1"]).ToString("#,##0");
                sumM2_label.Text = Convert.ToDecimal(ds.Tables[2].Rows[0]["sum m2"]).ToString("#,##0");
                sumM3_label.Text = Convert.ToDecimal(ds.Tables[2].Rows[0]["sum m3"]).ToString("#,##0");
                sumM4_label.Text = Convert.ToDecimal(ds.Tables[2].Rows[0]["sum m4"]).ToString("#,##0");
                sumM5_label.Text = Convert.ToDecimal(ds.Tables[2].Rows[0]["sum m5"]).ToString("#,##0");

                decimal total = Convert.ToDecimal(ds.Tables[1].Rows[0]["total visit"]) +
                    Convert.ToDecimal(ds.Tables[2].Rows[0]["total mevisit"]);
                sumAll_label.Text = total.ToString("#,##0");
            }
            catch { throw; }
        }

        private async Task bind_NewVisits()
        {
            try
            {
                string mevisitDate_condition = ApplyDateFilter("mevisit.Date");
                var from = @" FROM (" + MonitoringVisits + @") mevisit
 left join `person` P on P.P_ID = mevisit.Person_ID 
 left join `person_microproject` PMP on PMP.Person_ID = P.P_ID
 AND (mevisit.Project_ID IS NULL OR mevisit.Project_ID = PMP.MicroProject_ID)
 left join `microproject` MP on MP.MP_ID = COALESCE(mevisit.Project_ID, PMP.MicroProject_ID)
 left join `category` C on MP.Category_ID = C.ID 
 LEFT join `subcategory` sub on MP.SubCategory_ID = sub.ID  
 LEFT join `career` on MP.Career_ID = career.ID
 LEFT JOIN `maritalstatus` on P.P_MaritalStatus_ID = maritalstatus.ID 
 
 LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
 LEFT JOIN `state` on state.ID = mps.State_ID

 Left join `donor` on donor.ID = MP.MP_Donor
 Left join `loan` L on L.MicroProject_ID = MP.MP_ID
 Left join `donorgroup` on donorgroup.ID = MP.DonorGroup_ID 
 LEFT JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
 LEFT JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
 LEFT JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID  ";

                string query = @"SELECT mevisit.`ID` as 'V_ID'
, MP.MP_ID as 'رقم المشروع'
, CONCAT(P_FirstName, ' ' , P_LastName , ' ابن/ة ', P_FatherName) as 'المستفيد'
, P_FullName_en as 'Beneficiary Name'
, career.Name as 'المهنة' 
, career.Name_en as 'Career'  
   
, mevisit.`Date` as 'تاريخ الزيارة'
, `Number` as 'رقم الزيارة'
, (case `Kind` WHEN 'v' then 'مركبات' else 'مشاريع أخرى' End) as 'نوع الزيارة'
, `Profit` as 'الربح الصافي التقريبي' 
, `Result` as 'النتيجة'
, (select concat(meresultranges.Evaluation,'/',meresultranges.Evaluation_en) 
 from meresultranges where Result >= Min and  Result <= Max limit 1) as 'التقييم' 

, (select concat(user.UserName , ':' , mevisit_user.Mark) FROM mevisit_user 
 LEFT JOIN user on mevisit_user.User_ID = user.UserID 
 WHERE mevisit_user.Visit_ID = mevisit.ID 
 ORDER by mevisit_user.ID ASC LIMIT 1) as 'رأي الزائر1'
, (select concat(user.UserName , ':' , mevisit_user.Mark) FROM mevisit_user 
 LEFT JOIN user on mevisit_user.User_ID = user.UserID 
 WHERE mevisit_user.Visit_ID = mevisit.ID 
 ORDER by mevisit_user.ID DESC LIMIT 1) as 'رأي الزائر2'

, donor.Name as 'الجهة الممولة' 

, C.Name as 'Category'
, sub.Name as 'Sub Category'
 
, MP.`Category_ID` as 'Category_ID'
, mevisit.Person_ID as 'رقم المستفيد'";

                var i_cond = " where Current_State = 1 ";
                Check_Conditions(i_cond);

                string orderby = " Order By MP.MP_ID asc ";

                query += from
                      + condition + mevisitDate_condition + lastvisit_condition
                      + orderby;

                DataSet ds = await ReadReportAsync(query, includeMonitoringVisits: true);

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                MP_dataGridView.Columns["تاريخ الزيارة"].DefaultCellStyle.Format = "dd/MM/yyyy";
                MP_dataGridView.Columns["الربح الصافي التقريبي"].DefaultCellStyle.Format = "#,##0";

                var dgC1 = MP_dataGridView.Columns["V_ID"];
                dgC1.Visible = false;
                var dgC2 = MP_dataGridView.Columns["رقم المستفيد"];
                dgC2.Visible = false;
                var dgC3 = MP_dataGridView.Columns["Category_ID"];
                dgC3.Visible = false;

                //count rows
                string sel = "select count(*) " + from + condition + mevisitDate_condition;
                string outer_sel = "";
                //if the query has a count function so we need an external subQuery
                if (lastvisit_condition != "")
                {
                    outer_sel = " SELECT COUNT(*) from ( " + sel + lastvisit_condition + " ) AS subQuery; ";
                    sel = outer_sel;
                }
                decimal count = CountReportRows(ds.Tables[0]);
                Count_label.Text = "All: " + count.ToString("#,##0");


                MP_dataGridView.Columns["رقم المشروع"].Width = 80;

                MP_dataGridView.Columns["رقم المشروع"].DefaultCellStyle.Alignment =
                    MP_dataGridView.Columns["الربح الصافي التقريبي"].DefaultCellStyle.Alignment
                        = MP_dataGridView.Columns["تاريخ الزيارة"].DefaultCellStyle.Alignment =
                            MP_dataGridView.Columns["النتيجة"].DefaultCellStyle.Alignment
                                = MP_dataGridView.Columns["رقم الزيارة"].DefaultCellStyle.Alignment =
                                    MP_dataGridView.Columns["نوع الزيارة"].DefaultCellStyle.Alignment
                                        = DataGridViewContentAlignment.MiddleCenter;


                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }

        private async Task bind_CheckList()
        {
            try
            {
                var i_cond = " where Current_State = 1 ";
                Check_Conditions(i_cond);

                ds = await ReadReportAsync(cl.BuildChecklistReportQuery("", condition, false));

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                //count rows
                Count_label.Text = "All: " + ds.Tables[0].Rows.Count.ToString("#,##0");

                MP_dataGridView.Columns["رقم المشروع"].Width = 80;

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }

        private async Task bind_SpecialCases()
        {
            try
            {
                var from = @"FROM specialcase sc
  left JOIN `microproject` MP on MP.MP_ID = sc.MicroProject_ID 
  left JOIN `user` on user.UserID = sc.User_ID
  left JOIN `specialcasetype` on specialcasetype.ID = sc.Type_ID 
  left JOIN `person_microproject` PMP on MP.MP_ID = PMP.MicroProject_ID 
  left JOIN `person` P on PMP.Person_ID = P.P_ID 
       
  left JOIN `category` C on MP.Category_ID = C.ID 
  LEFT JOIN `subcategory` sub on MP.SubCategory_ID = sub.ID  
  LEFT JOIN `career` on MP.Career_ID = career.ID   
  LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
  LEFT JOIN `state` on state.ID = mps.State_ID
       
  Left JOIN `donor` on donor.ID = MP.MP_Donor
  LEFT JOIN `loan` L on L.MicroProject_ID = MP.MP_ID
  LEFT JOIN `donorgroup` on donorgroup.ID = MP.DonorGroup_ID
  LEFT JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
  LEFT JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
  LEFT JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID 
";

                string query = @"SELECT MP_ID as 'رقم المشروع'
 , CONCAT(P_FirstName, ' ', P_LastName) as 'المستفيد' 
 , P.P_FatherName as 'اسم الأب' 
 , P_FullName_en as 'Beneficiary Name'
 , career.Name as 'المهنة' 
 , career.Name_en as 'Career'  

 , C.Name as 'Category'
 , sub.Name as 'Sub Category' 

 , sc.`Date` as 'تاريخ المراجعة'
 , user.UserName as 'مسجّل المراجعة'
 , specialcasetype.Name 'نوع المراجعة'
 , sc.`Reason` as 'السبب'
 , sc.`Description` as 'الوصف'
 , sc.`Action` as 'الإجراء' 
 , sc.ID as 'ID' ";

                var i_cond = " where Current_State = 1  ";
                Check_Conditions(i_cond);

                query += from + condition;
                query += " order by sc.Date Desc; ";

                DataSet ds = await ReadReportAsync(query);

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                ////////////////////////////////////////////////////////////////////
                //var s = new StringBuilder();
                //s.Append("select MP_ID from microproject where MP_ID in ");
                //s.Append("(");
                //s.Append("select PMP.MicroProject_ID as 'MicroProject_ID'" + from + condition);
                //s.Append(")");
                ////count rows
                //var sel = "select count(DISTINCT MP_ID) " + from + condition;
                //sc = new MySqlCommand(sel, Program.MyConn);
                //decimal count = Convert.ToDecimal(sc.ExecuteScalar());
                //Program.MyConn.Close();
                //Count_label.Text = "All:" + count.ToString("#,##0");
                //////////////////////////////////////////////////////////////////// 
                //MP_dataGridView.Columns["رقم المشروع"].Width = 80; 

                //count rows
                Count_label.Text = "All: " + ds.Tables[0].Rows.Count.ToString("#,##0");

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }

        //private void bind_Purchasing()
        //{
        //    try
        //    {
        //        var from = @"FROM purchasing 
        //  left JOIN `purchasingcategory` pc on pc.ID = purchasing.ItemCategory_ID 
        //  left JOIN `person_microproject` PMP on purchasing.MicroProject_ID = PMP.MicroProject_ID 
        //  left JOIN `person` P on PMP.Person_ID = P.P_ID 
        //  left JOIN `microproject` MP on MP.MP_ID = PMP.MicroProject_ID   

        //  left JOIN `category` C on MP.Category_ID = C.ID 
        //  LEFT JOIN `subcategory` sub on MP.SubCategory_ID = sub.ID  
        //  LEFT JOIN `career` on MP.Career_ID = career.ID   
        //  LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
        //  LEFT JOIN `state` on state.ID = mps.State_ID

        //  Left JOIN `donor` on donor.ID = MP.MP_Donor
        //  LEFT JOIN `loan` L on L.MicroProject_ID = MP.MP_ID
        //  LEFT JOIN `donorgroup` on donorgroup.ID = MP.DonorGroup_ID
        //  LEFT JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
        //  LEFT JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
        //  LEFT JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID 
        //";

        //        string query = @" SELECT MP_ID as 'رقم المشروع'
        // , CONCAT(P_FirstName, ' ', P_LastName) as 'المستفيد' 
        // , P.P_FatherName as 'اسم الأب'  
        // , P_FullName_en as 'Beneficiary Name'

        // , career.Name as 'المهنة' 
        // , career.Name_en as 'Project Name'  

        // , C.Name as 'Category'
        // , sub.Name as 'Sub Category' 

        // ,  ItemName          AS 'اسم المادة'
        // ,  Brand             AS 'الماركة'
        // ,  pc.Name           AS 'فئة المادة'
        // ,  Quantity          AS 'العدد'
        // ,  Price             AS 'السعر'
        // ,  Currency          AS 'نوع العملة'
        // ,  InvoiceDate       AS 'تاريخ الفاتورة'
        // ,  InvoiceNumber     AS 'رقم الفاتورة'
        // ,  TraderName        AS 'اسم التاجر'

        // ,  purchasing.ID as 'ID' ";

        //        var i_cond = " where Current_State = 1 ";
        //        Check_Conditions(i_cond);

        //        query += from + condition;
        //        query += " order by purchasing.ID Desc; ";

        //        Program.buildConnection();
        //        MySqlCommand sc = new MySqlCommand(query, Program.MyConn);
        //        sc.ExecuteNonQuery();
        //        MySqlDataAdapter da = new MySqlDataAdapter(sc);
        //        DataSet ds = new DataSet();
        //        da.Fill(ds);

        //        MP_dataGridView.DataSource = null;
        //        MP_dataGridView.Columns.Clear();
        //        MP_dataGridView.Rows.Clear();
        //        MP_dataGridView.ColumnHeadersVisible = false;
        //        MP_dataGridView.RowHeadersVisible = false;

        //        bs.DataSource = ds.Tables[0];
        //        MP_dataGridView.DataSource = bs;

        //        var dgc1 = MP_dataGridView.Columns["ID"];
        //        dgc1.Visible = false;

        //        MP_dataGridView.Columns["اسم المادة"].Width = 130;
        //        MP_dataGridView.Columns["رقم المشروع"].Frozen = true;

        //        //count rows
        //        Count_label.Text = "All: " + ds.Tables[0].Rows.Count.ToString("#,##0");

        //        MP_dataGridView.ColumnHeadersVisible = true;
        //        MP_dataGridView.RowHeadersVisible = true;
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show(ex.Message);
        //    }
        //}

        private async Task bind_project_tables()
        {
            try
            {
                var i_cond = " where Current_State = 1  ";
                string tablename = "";
                string table_query = "";


                //Project Power Sources
                if (SearchBy_comboBox.SelectedItem.ToString() == "Project Power Sources")
                {
                    tablename = "microproject_powersource";
                    table_query = @"
,(SELECT Name FROM powersource WHERE powersource.ID = mytable.PowerSource_ID LIMIT 1) as 'مصدر الطاقة'
,mytable.Note as 'شرح المنظومة'
,mytable.Cost as 'القيمة المدفوعة شهرياً'
,mytable.Responsability as 'الجهة الممولة'
    ";
                }

                //Project Required Materials
                if (SearchBy_comboBox.SelectedItem.ToString() == "Project Required Materials")
                {
                    tablename = "material";
                    table_query = @"
 , mytable.Name as 'اسم المادة'
 , mytable.Comments as 'النوع' 
 , mytable.Amount as 'الكمية' 
 , mytable.Price as 'سعر القطعة' 
    ";
                }

                //P. project purchasing
                //            if(tablename == "purchasing")
                //            {
                //                table_query = @"
                // ,  ItemName AS 'اسم المادة'
                // ,  Brand AS 'الماركة'
                // ,  (select Name from `purchasingcategory` where purchasingcategory.ID = mytable.ItemCategory_ID limit 1) AS 'فئة المادة'
                // ,  Quantity AS 'العدد'
                // ,  Price AS 'السعر'
                // ,  Currency AS 'نوع العملة'
                // ,  InvoiceDate AS 'تاريخ الفاتورة'
                // ,  InvoiceNumber AS 'رقم الفاتورة'
                // ,  TraderName AS 'اسم التاجر' 
                //";
                //            }

                var from = " FROM " + tablename + @" mytable 
          left JOIN `microproject` MP on mytable.MicroProject_ID = MP.MP_ID  
          LEFT JOIN `person_microproject` PMP on mytable.MicroProject_ID = PMP.MicroProject_ID  
          left JOIN `person` P on PMP.Person_ID = P.P_ID 

          left JOIN `category` C on MP.Category_ID = C.ID 
          LEFT JOIN `subcategory` sub on MP.SubCategory_ID = sub.ID  
          LEFT JOIN `career` on MP.Career_ID = career.ID   
          LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
          LEFT JOIN `state` on state.ID = mps.State_ID
       
          Left JOIN `donor` on donor.ID = MP.MP_Donor
          LEFT JOIN `loan` L on L.MicroProject_ID = MP.MP_ID
          LEFT JOIN `donorgroup` on donorgroup.ID = MP.DonorGroup_ID
          LEFT JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
          LEFT JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
          LEFT JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID 
        ";

                string query = @" SELECT MP_ID as 'رقم المشروع'
 , CONCAT(P_FirstName, ' ', P_LastName) as 'المستفيد' 
 , P.P_FatherName as 'اسم الأب'  
 , P_FullName_en as 'Beneficiary Name'
 
 , career.Name as 'المهنة' 
 , career.Name_en as 'Project Name'  

 , C.Name as 'Category'
 , sub.Name as 'Sub Category' "
                    + table_query
                    + @", mytable.ID as 'ID' ";

                Check_Conditions(i_cond);

                query += from + condition;
                query += " order by PMP.MicroProject_ID Desc; ";

                DataSet ds = await ReadReportAsync(query);

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                var dgc1 = MP_dataGridView.Columns["ID"];
                dgc1.Visible = false;

                //count rows
                Count_label.Text = "All: " + ds.Tables[0].Rows.Count.ToString("#,##0");

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }

        private async Task bind_person_tables()
        {
            try
            {
                string tablename = "";
                string table_query = "";
                var i_cond = " where Current_State = 1 ";

                //Aid Sources
                if (SearchBy_comboBox.SelectedItem.ToString() == "Aid Sources")
                {
                    tablename = "person_aidsource";
                    table_query = @" 
, (SELECT Name FROM aidsource WHERE aidsource.ID =`AidSource_ID` LIMIT 1) as 'الجهة الممولة' 
, mytable.DateYear as 'تاريخ الاستفادة' 
, mytable.Amount as 'المبلغ'
, mytable.ProjectType as 'نوع المشروع'
, mytable.Notes as 'المواد المستفاد منها' ";
                }

                //Assets
                if (SearchBy_comboBox.SelectedItem.ToString() == "Assets")
                {
                    tablename = "person_asset";
                    table_query = @"
, (SELECT Name FROM assettype WHERE assettype.ID = `Asset_Type_ID` LIMIT 1) as 'نوع الملك' 
, mytable.`Year` as 'سنة الشراء'
, (SELECT Name FROM asset WHERE asset.ID = `Asset_ID` LIMIT 1) as 'طبيعة الملك'
, mytable.`Description` as 'وصف الملك'
, (SELECT Name FROM assetbenefits WHERE assetbenefits.ID = `Asset_Benefits_ID` LIMIT 1) as 'مدى الاستفادة منه' 
, mytable.`Note` as 'ملاحظات'
";
                }

                //Courses
                if (SearchBy_comboBox.SelectedItem.ToString() == "Courses")
                {
                    tablename = "person_course";
                    table_query = @"
,(SELECT Name FROM subcategory WHERE subcategory.ID = mytable.`SubCategory_ID` LIMIT 1) as 'نوع الدورة'
,mytable.`Name` as 'اسم الدورة'
,mytable.`Place` as 'اسم المعهد'
,mytable.`Donor` as 'الجهة الممولة'
,mytable.`Date` as 'تاريخ الدورة'
";
                }

                //Goals
                if (SearchBy_comboBox.SelectedItem.ToString() == "Goals")
                {
                    tablename = "person_goals";
                    table_query = @",(SELECT Name FROM goal WHERE goal.ID = `Goal_ID` LIMIT 1) as 'الهدف من القرض' ";
                }

                //Relief Aids
                if (SearchBy_comboBox.SelectedItem.ToString() == "Relief Aids")
                {
                    tablename = "person_help";
                    table_query = @"
, (SELECT Name FROM aidsource WHERE aidsource.ID =`AidSource_ID` LIMIT 1) as 'جهة المساعدة'
, (SELECT Name FROM aid WHERE aid.ID =`Aid_ID` LIMIT 1) as 'نوع المساعدة'
, (SELECT Name FROM aidperiod WHERE aidperiod.ID =`AidPeriod_ID` LIMIT 1) as 'مدة المساعدة' 
, mytable.`Notes` as 'ملاحظات'
";
                }

                //Illnes & Medical Needs
                if (SearchBy_comboBox.SelectedItem.ToString() == "Illnes & Medical Needs")
                {
                    tablename = "person_illness";
                    table_query = @"
, (SELECT Name FROM illness WHERE illness.ID =`Illness_ID` LIMIT 1) as 'الحالة الصحية' 
, mytable.`Note` as 'وصف المرض'
, mytable.`Has_MedicalAid` as 'مساعدات طبية'
, (SELECT Name FROM aidsource WHERE aidsource.ID =`AidSource_ID` LIMIT 1) as 'الجهة المساعدة'
, (SELECT Name FROM aidperiod WHERE aidperiod.ID =`AidPeriod_ID` LIMIT 1) as 'مدة المساعدة' 
, (SELECT Name FROM medicalneeds WHERE medicalneeds.ID =`MedicalNeeds_ID` LIMIT 1) as 'احتياجات طبية'
 ";
                }

                //Losses
                if (SearchBy_comboBox.SelectedItem.ToString() == "Losses")
                {
                    tablename = "person_loss";
                    table_query = @"
 ,(SELECT Name FROM loss WHERE loss.ID = `Loss_ID` LIMIT 1) as 'نوع الخسارة'
 ,mytable.`Year` as 'سنة الواقعة'
 ,mytable.`Note` as 'ملاحظات'
 ";
                }

                //Home Power Sources
                if (SearchBy_comboBox.SelectedItem.ToString() == "Home Power Sources")
                {
                    tablename = "person_powersource";
                    table_query = @"
,(SELECT Name FROM powersource WHERE powersource.ID = mytable.PowerSource_ID LIMIT 1) as 'مصدر الطاقة'
,mytable.Note as 'شرح المنظومة'
,mytable.Cost as 'القيمة المدفوعة شهرياً'
,mytable.Responsability as 'الجهة الممولة'
 ";
                }

                //Current Works
                if (SearchBy_comboBox.SelectedItem.ToString() == "Current Works")
                {
                    tablename = "person_workexp";
                    table_query = @"
,(SELECT W_Name FROM `work` WHERE `work`.`W_ID` = `Work_ID` LIMIT 1) as 'المهنة'
,(SELECT Name FROM `worktype` WHERE `worktype`.ID = `W_WorkType_ID` LIMIT 1) as 'طبيعة العمل'
,`W_Description` as 'وصف العمل'
,`W_BeginDate` as 'تاريخ البداية' 
,`W_PlaceState` as 'ملكية العقار'
,`W_Place` as 'العنوان'
,`W_Contact`    as 'اسم ورقم صاحب العمل' 
,`W_Salary` as 'الربح / الراتب'
 ";

                    i_cond += " and lower(`W_Status`) like 'yes' ";
                }

                //Work Experiences
                if (SearchBy_comboBox.SelectedItem.ToString() == "Work Experiences")
                {
                    tablename = "person_workexp";
                    table_query = @"
,(SELECT W_Name FROM `work` WHERE `work`.`W_ID` = `Work_ID` LIMIT 1) as 'المهنة'
,(SELECT Name FROM `worktype` WHERE `worktype`.ID = `W_WorkType_ID` LIMIT 1) as 'طبيعة العمل'
,`W_Description` as 'وصف العمل'
,`W_BeginDate` as 'تاريخ البداية'
,`W_EndDate`   as 'تاريخ النهاية'
,`W_PlaceState` as 'ملكية العقار'
,`W_Place`     as 'العنوان'
,`W_Contact`    as 'اسم ورقم صاحب العمل'
,`W_CauseOfLoseDescription` as 'سبب التوقف'
 ";

                    i_cond += " and lower(`W_Status`) like 'no' ";
                }

                var from = " FROM " + tablename + @" mytable 
          left JOIN `person` P on mytable.Person_ID = P.P_ID 
          LEFT JOIN `person_family` on person_family.Person_ID = mytable.Person_ID
          LEFT JOIN `person_microproject` PMP on person_family.P_Provider_ID = PMP.Person_ID 
          left JOIN `microproject` MP on MP.MP_ID = PMP.MicroProject_ID  

          left JOIN `category` C on MP.Category_ID = C.ID 
          LEFT JOIN `subcategory` sub on MP.SubCategory_ID = sub.ID  
          LEFT JOIN `career` on MP.Career_ID = career.ID   
          LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
          LEFT JOIN `state` on state.ID = mps.State_ID
       
          Left JOIN `donor` on donor.ID = MP.MP_Donor
          LEFT JOIN `loan` L on L.MicroProject_ID = MP.MP_ID
          LEFT JOIN `donorgroup` on donorgroup.ID = MP.DonorGroup_ID
          LEFT JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
          LEFT JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
          LEFT JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID 
        ";

                string query = @"SELECT PMP.MicroProject_ID as 'رقم المشروع'
 , CONCAT(P_FirstName, ' ', P_LastName) as 'الاسم' 
 , (SELECT Name FROM relation WHERE relation.ID =person_family.Relation_ID LIMIT 1) as 'الصفة' "
                    + table_query
                    + @", mytable.Person_ID as 'رقم الفرد'
 , mytable.ID as 'ID' ";

                Check_Conditions(i_cond);

                query += from + condition;
                query += " order by PMP.MicroProject_ID Desc; ";

                DataSet ds = await ReadReportAsync(query);

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                var dgc1 = MP_dataGridView.Columns["ID"];
                dgc1.Visible = false;

                var dgc2 = MP_dataGridView.Columns["رقم الفرد"];
                dgc2.Visible = false;

                //count rows
                Count_label.Text = "All: " + ds.Tables[0].Rows.Count.ToString("#,##0");

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }

        private async Task bind_Educations()
        {
            try
            {
                var from = @" FROM person_family pf
  LEFT JOIN person P ON P.P_ID = pf.Person_ID
  LEFT JOIN person_microproject PMP ON PMP.Person_ID = pf.P_Provider_ID
  LEFT JOIN person_education pe ON pe.Person_ID = pf.P_Provider_ID AND pf.Person_ID = pf.P_Provider_ID
  left JOIN `microproject` MP on MP.MP_ID = PMP.MicroProject_ID 

  left JOIN `category` C on MP.Category_ID = C.ID 
  LEFT JOIN `subcategory` sub on MP.SubCategory_ID = sub.ID  
  LEFT JOIN `career` on MP.Career_ID = career.ID   
  LEFT JOIN `microproject_state` mps on mps.MicroProject_ID = MP.MP_ID
  LEFT JOIN `state` on state.ID = mps.State_ID
       
  Left JOIN `donor` on donor.ID = MP.MP_Donor
  LEFT JOIN `loan` L on L.MicroProject_ID = MP.MP_ID
  LEFT JOIN `donorgroup` on donorgroup.ID = MP.DonorGroup_ID
  LEFT JOIN `fundtype` on fundtype.ID = MP.MP_FundType_ID 
  LEFT JOIN `microprojecttype` on microprojecttype.ID = MP.MP_Type_ID
  LEFT JOIN `microprojectsubtype` on microprojectsubtype.ID = MP.MP_SubType_ID 
";
                //Family members use their own education fields from person_family.
                //The person_education fallback is only joined for the beneficiary's own row.

                string query = @"SELECT PMP.MicroProject_ID as 'رقم المشروع'
 , CONCAT(P_FirstName, ' ', P_LastName) as 'الاسم' 
 , (SELECT Name FROM relation WHERE relation.ID = pf.Relation_ID LIMIT 1) as 'الصفة' 
 
, (SELECT Name FROM educationlevel 
    WHERE educationlevel.ID = COALESCE(pf.EducationLevel_ID, pe.Level_ID) 
    LIMIT 1 ) AS 'التحصيل العلمي'
 
,(SELECT et.Name FROM educationtype et
   LEFT JOIN education e ON et.ID = e.Type_ID
   WHERE e.ID = COALESCE(pf.Education_ID, pe.Education_ID)
   LIMIT 1) AS 'الدرجة العلمية'

,(SELECT Name FROM education 
  WHERE education.ID = COALESCE(pf.Education_ID, pe.Education_ID)
  LIMIT 1) AS 'الاختصاص'

 , pf.Person_ID as 'رقم الفرد' ";


                var i_cond = " where Current_State = 1  ";
                Check_Conditions(i_cond);

                query += from + condition;
                query += " order by PMP.MicroProject_ID Desc; ";
                
                DataSet ds = await ReadReportAsync(query);

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                var dgc2 = MP_dataGridView.Columns["رقم الفرد"];
                dgc2.Visible = false;

                //count rows
                Count_label.Text = "All: " + ds.Tables[0].Rows.Count.ToString("#,##0");

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }

        private async Task bind_ProfessionMeetings()
        {
            try
            {
                string condition = " WHERE 1 = 1 ";
                string careerCondition = "";

                if (Category_comboBox.Text != "" && Category_comboBox.Visible)
                    careerCondition += " and filterCategory.Name in (" + ReportSelected(Category_comboBox) + ")";

                if (SubCategory_comboBox.Text != "" && SubCategory_comboBox.Visible)
                    careerCondition += " and filterSub.Name in (" + ReportSelected(SubCategory_comboBox) + ")";

                if (Career_comboBox.Text != "" && Career_comboBox.Visible)
                    careerCondition += " and filterCareer.Name in (" + ReportSelected(Career_comboBox) + ")";

                if (careerCondition != "")
                    condition += @" AND EXISTS (SELECT 1 FROM profession_meeting_career filterLink
JOIN career filterCareer ON filterCareer.ID=filterLink.Career_ID
LEFT JOIN subcategory filterSub ON filterSub.ID=filterCareer.SubCategory_ID
LEFT JOIN category filterCategory ON filterCategory.ID=filterSub.Category_ID
WHERE filterLink.Meeting_ID=pm.ID " + careerCondition + ")";

                if (ApplyDate_checkBox.Visible && ApplyDate_checkBox.Checked)
                {
                    string beg = ApplyDateFrom_dateTimePicker.Value.ToString("yyyy/MM/dd");
                    string end = ApplyDateTo_DateTimePicker.Value.ToString("yyyy/MM/dd");
                    condition += " and ( pm.MeetingDate between '" + beg + "' and '" + end + "' )";
                }

                string query = @"
SELECT pm.ID AS 'رقم الاجتماع',
       pm.MeetingDate AS 'تاريخ الاجتماع',
       CASE WHEN pm.Record_State='Draft' THEN 'مسودة' ELSE 'محفوظ' END AS 'حالة اللقاء',
       IFNULL(careerSummary.EnglishNames, '') AS 'Career',
       IFNULL(careerSummary.ArabicNames, '') AS 'المهنة',
       IFNULL(careerSummary.CategoryNames, '') AS 'Category',
       IFNULL(careerSummary.SubCategoryNames, '') AS 'Sub Category',
       IFNULL(pm.Place, '') AS 'المكان',
       IFNULL(pm.InvitedCount, 0) AS 'عدد المدعوين',
       IFNULL(pm.AttendanceCount, 0) AS 'عدد الحضور',
       IFNULL(pm.AbsenceCount, 0) AS 'عدد الغياب',
       IFNULL(paperUser.UserName, '') AS 'مسجل الاستمارة على الورق',
       IFNULL(programUser.UserName, '') AS 'مسجل الاستمارة على البرنامج',
       IFNULL(editorUser.UserName, '') AS 'تم التعديل من قبل'
FROM profession_meeting pm
LEFT JOIN (
    SELECT link.Meeting_ID,
           GROUP_CONCAT(DISTINCT career.Name_en ORDER BY career.Name_en SEPARATOR ', ') AS EnglishNames,
           GROUP_CONCAT(DISTINCT career.Name ORDER BY career.Name SEPARATOR ', ') AS ArabicNames,
           GROUP_CONCAT(DISTINCT C.Name ORDER BY C.Name SEPARATOR ', ') AS CategoryNames,
           GROUP_CONCAT(DISTINCT sub.Name ORDER BY sub.Name SEPARATOR ', ') AS SubCategoryNames
    FROM profession_meeting_career link
    JOIN career ON career.ID=link.Career_ID
    LEFT JOIN subcategory sub ON sub.ID=career.SubCategory_ID
    LEFT JOIN category C ON C.ID=sub.Category_ID
    GROUP BY link.Meeting_ID
) careerSummary ON careerSummary.Meeting_ID=pm.ID
LEFT JOIN `user` paperUser ON paperUser.UserID = pm.PaperRegistrar_UserID
LEFT JOIN `user` programUser ON programUser.UserID = pm.ProgramRegistrar_UserID
LEFT JOIN `user` editorUser ON editorUser.UserID = pm.Edited_By_UserID"
                    + condition +
@" ORDER BY pm.MeetingDate DESC, pm.ID DESC;";

                DataSet ds = await ReadReportAsync(query);

                MP_dataGridView.DataSource = null;
                MP_dataGridView.Columns.Clear();
                MP_dataGridView.Rows.Clear();
                MP_dataGridView.ColumnHeadersVisible = false;
                MP_dataGridView.RowHeadersVisible = false;

                bs.DataSource = ds.Tables[0];
                MP_dataGridView.DataSource = bs;

                if (MP_dataGridView.Columns.Contains("تاريخ الاجتماع"))
                    MP_dataGridView.Columns["تاريخ الاجتماع"].DefaultCellStyle.Format = "dd/MM/yyyy";

                foreach (DataGridViewColumn column in MP_dataGridView.Columns)
                {
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }

                Count_label.Text = "Meetings Count: " + ds.Tables[0].Rows.Count.ToString("#,##0");

                MP_dataGridView.ColumnHeadersVisible = true;
                MP_dataGridView.RowHeadersVisible = true;
            }
            catch { throw; }
        }


        private void Bind_All_ComboBoxes()
        {
            user_mode = false;
            string query = "";

            query += @"SELECT ID, Name from `category` ORDER BY Name ASC;"; //0
            query += @"SELECT ID, Name, Category_ID ,(SELECT Name from `category` where ID = Category_ID) as Category_Name 
                    from `subcategory` ORDER BY Name ASC;"; //1
            query += @"SELECT ID, Name, SubCategory_ID ,(SELECT Name from `subcategory` where ID = SubCategory_ID) as SubCategory_Name 
                    from `career` ORDER BY Name ASC;"; //2 

            query += @"SELECT ID, Name from `donor` ORDER BY Name ASC;"; //3
            query += @"SELECT ID, Name, Donor_ID ,(SELECT Name from `donor` where ID = Donor_ID) as Donor_Name 
                    from `donorgroup` ORDER BY Name ASC;"; //4

            query += @"SELECT ID, Name from `fundtype` ORDER BY ID ASC;"; //5
            query += @"SELECT ID, Name from `microprojecttype` ORDER BY ID ASC;"; //6
            query += @"SELECT ID, Name, Type_ID ,(SELECT Name from `microprojecttype` where ID = Type_ID) as Type_Name     
                    from `microprojectsubtype` ORDER BY ID ASC;"; //7

            query += @"SELECT ID, Name from `maritalstatus` order by ID ASC;"; //8
            query += @"SELECT ID, Name, Min, Max from `age` where isActive =1 order by ID ASC; "; //9   
            query += @"SELECT ID, Name_ar as 'Name', Name_en from `state` order by ID ASC; "; //10  
            query += @"SELECT ID, Name_en as 'Name' from `parish` order by Name_en ASC; "; //11  
            query += @"SELECT ID, Name from `street` as h_street order by Name ASC; "; //12 
            query += @"SELECT ID, Name from `street` as w_street order by Name ASC; "; //13 

            using (var lookupConnection = new MySqlConnection(Program.ConnectionString))
            using (var command = new MySqlCommand(query, lookupConnection))
            using (var adapter = new MySqlDataAdapter(command))
            {
                combo_ds = new DataSet();
                adapter.Fill(combo_ds);
            }

            //Set_comboBox_datasource(Category_comboBox, combo_ds.Tables[0]);
            //Set_comboBox_datasource(SubCategory_comboBox, combo_ds.Tables[1]);
            //Set_comboBox_datasource(Career_comboBox, combo_ds.Tables[2]);
            //Set_comboBox_datasource(Donor_comboBox, combo_ds.Tables[3]);
            //Set_comboBox_datasource(DonorGroup_comboBox, combo_ds.Tables[4]);
            //Set_comboBox_datasource(FundType_comboBox, combo_ds.Tables[5]);
            //Set_comboBox_datasource(Type_comboBox, combo_ds.Tables[6]);
            //Set_comboBox_datasource(SubType_comboBox, combo_ds.Tables[7]);
            //Set_comboBox_datasource(MaritalStatus_comboBox, combo_ds.Tables[8]);
            //Set_comboBox_datasource(Age_comboBox, combo_ds.Tables[9]);
            //Set_comboBox_datasource(P_Parish_comboBox, combo_ds.Tables[11]);

            Set_checkboxcomboBox_datasource(Category_comboBox, combo_ds.Tables[0]);
            Set_checkboxcomboBox_datasource(SubCategory_comboBox, combo_ds.Tables[1]);
            Set_checkboxcomboBox_datasource(Career_comboBox, combo_ds.Tables[2]);
            Set_checkboxcomboBox_datasource(Donor_comboBox, combo_ds.Tables[3]);
            Set_checkboxcomboBox_datasource(DonorGroup_comboBox, combo_ds.Tables[4]);
            Set_checkboxcomboBox_datasource(FundType_comboBox, combo_ds.Tables[5]);
            Set_checkboxcomboBox_datasource(Type_comboBox, combo_ds.Tables[6]);
            Set_checkboxcomboBox_datasource(SubType_comboBox, combo_ds.Tables[7]);
            Set_checkboxcomboBox_datasource(MaritalStatus_comboBox, combo_ds.Tables[8]);
            Set_checkboxcomboBox_datasource(Age_comboBox, combo_ds.Tables[9]);
            Set_checkboxcomboBox_datasource(MP_Status_comboBox, combo_ds.Tables[10]);
            Set_checkboxcomboBox_datasource(P_Parish_comboBox, combo_ds.Tables[11]);
            Set_checkboxcomboBox_datasource(HomeStreet_comboBox, combo_ds.Tables[12]);
            Set_checkboxcomboBox_datasource(ProjectStreet_comboBox, combo_ds.Tables[13]);

            ApplyDate_comboBox.Items.Clear();
            FundDate_comboBox.Items.Clear();
            for (int i = 2018; i <= DateTime.Today.Year; i++)
            {
                ApplyDate_comboBox.Items.Add(i.ToString());
                FundDate_comboBox.Items.Add(i.ToString());
            }

            ApplyDateTo_DateTimePicker.Value = FundedDateTo_DateTimePicker.Value = DateTime.Today;
            user_mode = true;
        }
        private void Set_comboBox_datasource(ComboBox cBox, DataTable c_dt)
        {
            cBox.DataSource = null;
            cBox.DisplayMember = "Name";
            cBox.ValueMember = "ID";
            cBox.DataSource = c_dt;
            cBox.SelectedIndex = -1;
        }
        private void Set_checkboxcomboBox_datasource(CheckBoxComboBox cBox, DataTable c_dt)
        {
            cBox.DataSource = null;
            cBox.DataSource =
                new ListSelectionWrapper<DataRow>(
                    c_dt.Rows,
                    "Name" // "SomePropertyOrColumnName" will populate the Name on ObjectSelectionWrapper.
                    );
            cBox.DisplayMemberSingleItem = "Name";
            cBox.DisplayMember = "NameConcatenated";
            cBox.ValueMember = "Selected";
        }
        private void SubCategory_bind(string Categories)
        {
            user_mode = false;
            SubCategory_comboBox.DataSource = null;
            //SubCategory_comboBox.DisplayMember = "Name";
            //SubCategory_comboBox.ValueMember = "ID";

            if (Categories != "")
            {
                DataRow[] rows = null;
                string[] categoryArray = Categories.Split(',');
                rows = combo_ds.Tables[1].AsEnumerable()
                    .Where(row => categoryArray.Contains(row.Field<string>("Category_Name"))).ToArray();
                //rows = combo_ds.Tables[1].Select("Category_ID=" + Category_ID);

                DataTable selected_rows_dt = new DataTable();
                selected_rows_dt = combo_ds.Tables[1].Copy();
                selected_rows_dt.Rows.Clear();
                foreach (DataRow row in rows)
                    selected_rows_dt.ImportRow(row);

                if (selected_rows_dt.Rows.Count != 0 && selected_rows_dt != null)
                    Set_checkboxcomboBox_datasource(SubCategory_comboBox, selected_rows_dt);
            }
            else
            {
                Set_checkboxcomboBox_datasource(SubCategory_comboBox, combo_ds.Tables[1]);

            }
            SubCategory_comboBox.SelectedIndex = -1;
            user_mode = true;
        }
        private void Career_bind(string SubCategories)
        {
            user_mode = false;
            Career_comboBox.DataSource = null;
            //Career_comboBox.DisplayMember = "Name";
            //Career_comboBox.ValueMember = "ID";

            if (SubCategories != "")
            {
                DataRow[] rows = null;
                //rows = combo_ds.Tables[2].Select("SubCategory_ID=" + SubCategory_ID);
                string[] Array = SubCategories.Split(',');
                rows = combo_ds.Tables[2].AsEnumerable()
                    .Where(row => Array.Contains(row.Field<string>("SubCategory_Name"))).ToArray();

                DataTable selected_rows_dt = new DataTable();
                selected_rows_dt = combo_ds.Tables[2].Copy();
                selected_rows_dt.Rows.Clear();
                foreach (DataRow row in rows)
                    selected_rows_dt.ImportRow(row);

                if (selected_rows_dt.Rows.Count != 0 && selected_rows_dt != null)
                    Set_checkboxcomboBox_datasource(Career_comboBox, selected_rows_dt);
            }
            else
            {
                Set_checkboxcomboBox_datasource(Career_comboBox, combo_ds.Tables[2]);

            }
            Career_comboBox.SelectedIndex = -1;
            user_mode = true;
        }
        private void SubType_bind(string Types)
        {
            user_mode = false;
            SubType_comboBox.DataSource = null;

            if (Types != "")
            {
                DataRow[] rows = null;
                string[] Array = Types.Split(',');
                rows = combo_ds.Tables[7].AsEnumerable()
                    .Where(row => Array.Contains(row.Field<string>("Type_Name"))).ToArray();

                DataTable selected_rows_dt = new DataTable();
                selected_rows_dt = combo_ds.Tables[7].Copy();
                selected_rows_dt.Rows.Clear();
                foreach (DataRow row in rows)
                    selected_rows_dt.ImportRow(row);

                if (selected_rows_dt.Rows.Count != 0 || selected_rows_dt != null)
                    Set_checkboxcomboBox_datasource(SubType_comboBox, selected_rows_dt);
            }
            else
            {
                Set_checkboxcomboBox_datasource(SubType_comboBox, combo_ds.Tables[7]);

            }
            SubType_comboBox.SelectedIndex = -1;
            user_mode = true;
        }
        private void DonorGroup_bind(string Donors)
        {
            user_mode = false;
            DonorGroup_comboBox.DataSource = null;

            if (Donors != "")
            {
                DataRow[] rows = null;
                //rows = combo_ds.Tables[4].Select("Donor_ID=" + Donor_ID);
                string[] Array = Donors.Split(',');
                rows = combo_ds.Tables[4].AsEnumerable()
                    .Where(row => Array.Contains(row.Field<string>("Donor_Name"))).ToArray();

                DataTable selected_rows_dt = new DataTable();
                selected_rows_dt = combo_ds.Tables[4].Copy();
                selected_rows_dt.Rows.Clear();
                foreach (DataRow row in rows)
                    selected_rows_dt.ImportRow(row);

                if (selected_rows_dt.Rows.Count != 0 || selected_rows_dt != null)
                    Set_checkboxcomboBox_datasource(DonorGroup_comboBox, selected_rows_dt);
            }
            else
            {
                Set_checkboxcomboBox_datasource(DonorGroup_comboBox, combo_ds.Tables[4]);

            }
            DonorGroup_comboBox.SelectedIndex = -1;
            user_mode = true;
        }
        #endregion

        private void Calculate_ImportExportMoney(string str)
        {
            if (CrossCityReport || reportReadOnly || reportBusy) return;
            string donor = "";
            if (Donor_comboBox.Text != "")
            {
                //donor = Program.ReplaceQuotation(Donor_comboBox.Text);
                donor = Program.getSelectedItems_CheckboxComboBox(Donor_comboBox, true);
            }

            var dt2 = s.Select_Loan_Sum(str, donor);
            BindLoanSummary(dt2);
        }

        private void BindLoanSummary(DataTable dt2)
        {
            if (dt2.Rows.Count != 0)
            {
                Export_sp_label.Text = //"Loans: " +
                                       (dt2.Rows[0]["Export(SP)"] == DBNull.Value
                    ? "0"
                    : Convert.ToDecimal(dt2.Rows[0]["Export(SP)"]).ToString("#,##0"));
                Export_usd_label.Text =// "Loans($): " +
                                       (dt2.Rows[0]["Export(USD)"] == DBNull.Value
                    ? "0"
                    : Convert.ToDecimal(dt2.Rows[0]["Export(USD)"]).ToString("#,##0"));
                
                Import_sp_label.Text = //"Repayments: " +
                                       (dt2.Rows[0]["Import(SP)"] == DBNull.Value
                    ? "0"
                    : Convert.ToDecimal(dt2.Rows[0]["Import(SP)"]).ToString("#,##0"));
                Import_usd_label.Text =// "Repayments($): " +
                                       (dt2.Rows[0]["Import(USD)"] == DBNull.Value
                    ? "0"
                    : Convert.ToDecimal(dt2.Rows[0]["Import(USD)"]).ToString("#,##0"));
                 
                Returned_sp_label.Text = //"Returned: " +
                                         (dt2.Rows[0]["Returned(SP)"] == DBNull.Value
                   ? "0"
                   : Convert.ToDecimal(dt2.Rows[0]["Returned(SP)"]).ToString("#,##0"));
                Returned_usd_label.Text =// "Returned($): " +
                                         (dt2.Rows[0]["Returned(USD)"] == DBNull.Value
                   ? "0"
                   : Convert.ToDecimal(dt2.Rows[0]["Returned(USD)"]).ToString("#,##0"));
                 
                Net_sp_label.Text =// "Net Repayments: " +
                                   (dt2.Rows[0]["Net(SP)"] == DBNull.Value
                   ? "0"
                   : Convert.ToDecimal(dt2.Rows[0]["Net(SP)"]).ToString("#,##0"));
                Net_usd_label.Text =// "Net Repayments($): " +
                                    (dt2.Rows[0]["Net(USD)"] == DBNull.Value
                   ? "0"
                   : Convert.ToDecimal(dt2.Rows[0]["Net(USD)"]).ToString("#,##0"));

                //NEW
                RepayLoans_sp_label.Text = //"Repayment Loans: " +
                                           (dt2.Rows[0]["RepayLoans(SP)"] == DBNull.Value
                   ? "0"
                   : Convert.ToDecimal(dt2.Rows[0]["RepayLoans(SP)"]).ToString("#,##0"));
                RepayLoans_usd_label.Text =// "Repayment Loans($): " +
                                           (dt2.Rows[0]["RepayLoans(USD)"] == DBNull.Value
                   ? "0"
                   : Convert.ToDecimal(dt2.Rows[0]["RepayLoans(USD)"]).ToString("#,##0"));

                Remaining_sp_label.Text = //"Repayment Balance: " +
                                          (dt2.Rows[0]["Remaining(SP)"] == DBNull.Value
                    ? "0"
                    : Convert.ToDecimal(dt2.Rows[0]["Remaining(SP)"]).ToString("#,##0"));
                Remaining_usd_label.Text =// "Repayment Balance($): " +
                                          (dt2.Rows[0]["Remaining(USD)"] == DBNull.Value
                    ? "0"
                    : Convert.ToDecimal(dt2.Rows[0]["Remaining(USD)"]).ToString("#,##0"));
            }
        }

        private void Color_Duplicate_Beneficiaries()
        {
            // Check if the column exists
            if (!MP_dataGridView.Columns.Contains("المستفيد"))
                return; // Column not found, so exit safely

            //color duplicate rows//
            var allrows = MP_dataGridView.Rows.OfType<DataGridViewRow>().Reverse().Skip(1);//ignore the last empty line
            var dupRos = allrows.GroupBy(r => (MP_dataGridView.Columns.Contains("City") ? r.Cells["City"].Value + "|" : "") + r.Cells["المستفيد"].Value)
                                .Where(g => g.Count() > 1)
                                .SelectMany(r => r.ToList());
            foreach (var r in dupRos)
            {
                r.Cells["المستفيد"].Style.BackColor = System.Drawing.Color.LightCoral;
                if (Settings.Default.theme == "Light") { }
                else r.Cells["المستفيد"].Style.ForeColor = System.Drawing.Color.Black;
            }

        }

        #region textbox checkbox functions change
        private void RequestedFrom_textBox_TextChanged(object sender, EventArgs e)
        {
            try
            {
                if (RequestedFrom_textBox.Text != "")
                {
                    RequestedFrom_textBox.Text =
                        Regex.Replace(string.Format("{0:n" + 4 + "}", Convert.ToDecimal(RequestedFrom_textBox.Text)),
                            @"[" + NumberFormatInfo.CurrentInfo.NumberDecimalSeparator + "]?0+$", "");

                    RequestedFrom_textBox.SelectionStart = RequestedFrom_textBox.Text.Length;
                    RequestedFrom_textBox.SelectionLength = 0;
                }

                if (RequestedTo_textBox.Text != "")
                {
                    RequestedTo_textBox.Text =
                        Regex.Replace(string.Format("{0:n" + 4 + "}", Convert.ToDecimal(RequestedTo_textBox.Text)),
                            @"[" + NumberFormatInfo.CurrentInfo.NumberDecimalSeparator + "]?0+$", "");

                    RequestedTo_textBox.SelectionStart = RequestedTo_textBox.Text.Length;
                    RequestedTo_textBox.SelectionLength = 0;
                }

                if (FundedFrom_textBox.Text != "")
                {
                    FundedFrom_textBox.Text =
                        Regex.Replace(string.Format("{0:n" + 4 + "}", Convert.ToDecimal(FundedFrom_textBox.Text)),
                            @"[" + NumberFormatInfo.CurrentInfo.NumberDecimalSeparator + "]?0+$", "");

                    FundedFrom_textBox.SelectionStart = FundedFrom_textBox.Text.Length;
                    FundedFrom_textBox.SelectionLength = 0;
                }

                if (FundedTo_textBox.Text != "")
                {
                    FundedTo_textBox.Text =
                        Regex.Replace(string.Format("{0:n" + 4 + "}", Convert.ToDecimal(FundedTo_textBox.Text)),
                            @"[" + NumberFormatInfo.CurrentInfo.NumberDecimalSeparator + "]?0+$", "");

                    FundedTo_textBox.SelectionStart = FundedTo_textBox.Text.Length;
                    FundedTo_textBox.SelectionLength = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void RequestedFrom_textBox_Leave(object sender, EventArgs e)
        {
            try
            {
                RequestedAmount_condition = "";
                if (RequestedFrom_textBox.Text != "" || RequestedTo_textBox.Text != "")
                {
                    var NeededFrom = RequestedFrom_textBox.Text.Replace(",", "");
                    var NeededTo = RequestedTo_textBox.Text.Replace(",", "");

                    double Needed_from_d, Needed_to_d;
                    if (NeededFrom == "")
                        Needed_from_d = 0;
                    else Needed_from_d = Convert.ToDouble(NeededFrom);

                    if (NeededTo == "")
                        Needed_to_d = 0;
                    else Needed_to_d = Convert.ToDouble(NeededTo);
                    RequestedAmount_condition = " and (`MP_RequestedAmount` BETWEEN "
                        + Needed_from_d + " and " + Needed_to_d + ") ";

                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void FundedFrom_textBox_Leave(object sender, EventArgs e)
        {
            FundedAmount_condition = "";
            if (FundedFrom_textBox.Text != "" || FundedTo_textBox.Text != "")
            {
                var FinancedFrom = FundedFrom_textBox.Text.Replace(",", "");
                var FinancedTo = FundedTo_textBox.Text.Replace(",", "");

                double Financed_from_d, Financed_To_d;
                if (FinancedFrom == "")
                    Financed_from_d = 0;
                else Financed_from_d = Convert.ToDouble(FinancedFrom);

                if (FinancedTo == "")
                    Financed_To_d = 0;
                else Financed_To_d = Convert.ToDouble(FinancedTo);
                FundedAmount_condition +=
                   // " and (L.Loan_Amount BETWEEN " + Financed_from_d + " and " + Financed_To_d + ") ";
                   @" and ( Round( 
                        (CASE Currency 
                        WHEN 'SP'  THEN Loan_Amount / ExchangeRate
                        WHEN 'USD' THEN Loan_Amount 
                        END) , 2 ) BETWEEN " + Financed_from_d + " and " + Financed_To_d + ") ";

            }
        }

        private void ApplyDate_checkBox_CheckedChanged(object sender, EventArgs e)
        {
            if (ApplyDate_checkBox.Checked)
            {
                ApplyDateFrom_dateTimePicker.Enabled = ApplyDateFrom_label.Enabled
                    = ApplyDateTo_DateTimePicker.Enabled = true;

                ApplyDateFrom_dateTimePicker_ValueChanged(sender, e);
            }
            else
            {
                ApplyDate_condition = "";
                ApplyDateFrom_dateTimePicker.Enabled = ApplyDateFrom_label.Enabled
                    = ApplyDateTo_DateTimePicker.Enabled = false;

            }
        }

        private void FundedDate_checkBox_CheckedChanged(object sender, EventArgs e)
        {
            if (FundedDate_checkBox.Checked)
            {
                FundedDateFrom_DateTimePicker.Enabled = FundedDateFrom_label.Enabled
                    = FundedDateTo_DateTimePicker.Enabled = true;
                FundedDateFrom_bcDateTimePicker_ValueChanged(sender, e);
            }
            else
            {
                FundedDate_condition = "";
                FundedDateFrom_DateTimePicker.Enabled = FundedDateFrom_label.Enabled
                    = FundedDateTo_DateTimePicker.Enabled = false;
            }
        }

        private void LastVisit_checkBox_CheckedChanged(object sender, EventArgs e)
        {
            lastvisit_condition = "";
            if (LastVisit_checkBox.Checked)
            {
                lastvisit_condition = " AND mevisit.Date = (SELECT MAX(me.Date) FROM (" + MonitoringVisits +
                    ") me WHERE me.Person_ID = P.P_ID AND (me.Project_ID IS NULL OR me.Project_ID = MP.MP_ID)) Group By P.P_ID,MP.MP_ID ";
            }
        }

        private void ApplyDateFrom_dateTimePicker_ValueChanged(object sender, EventArgs e)
        {
            if (!ApplyDate_checkBox.Checked) return;
            try
            {
                if (ApplyDateFrom_dateTimePicker.Value.Date > ApplyDateTo_DateTimePicker.Value.Date)
                {
                    ApplyDate_condition = "";
                    throw new InvalidOperationException("لا يمكن أن يكون تاريخ البداية أكبر من تاريخ النهاية");
                }

                string beg, end;
                beg = ApplyDateFrom_dateTimePicker.Value.ToString("yyyy/MM/dd");
                end = ApplyDateTo_DateTimePicker.Value.ToString("yyyy/MM/dd");

                ApplyDate_condition = " and ( MP_DateOfRequest between '" + beg + "' and '" + end + "' )";

            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void FundedDateFrom_bcDateTimePicker_ValueChanged(object sender, EventArgs e)
        {
            FundedDate_condition = "";
            if (!FundedDate_checkBox.Checked) return;
            try
            {
                if (FundedDateFrom_DateTimePicker.Value.Date > FundedDateTo_DateTimePicker.Value.Date)
                    throw new InvalidOperationException("لا يمكن أن يكون تاريخ البداية أكبر من تاريخ النهاية");

                DateTime beg, end;
                beg = FundedDateFrom_DateTimePicker.Value;
                end = FundedDateTo_DateTimePicker.Value;

                FundedDate_condition = " and MP_ID in (select MicroProject_ID from loan where " +
                                       " Loan_DateTaken between '" + beg.Year + "/" + beg.Month + "/" + beg.Day + "' " +
                                       " and '" + end.Year + "/" + end.Month + "/" + end.Day + "' )";

            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        #endregion

        #region button clicks 

        private void show_hide_button_Click(object sender, EventArgs e)
        {
            if (Hided)
            {
                Hided = false;
                if (Settings.Default.theme == "Light")
                    ShowHide_button.BackgroundImage = Resources.Hide2_L;
                else ShowHide_button.BackgroundImage = Resources.Hide2_D;
                Search_panel.Height = PW;
                ApplyFilter_button.Visible = ApplyFilter_button.Enabled = true;
            }
            else
            {
                Hided = true;
                if (Settings.Default.theme == "Light")
                    ShowHide_button.BackgroundImage = Resources.Show2_L;
                else ShowHide_button.BackgroundImage = Resources.Show2_D;
                Search_panel.Height = 0;
                ApplyFilter_button.Visible = ApplyFilter_button.Enabled = false;
            }
        }
        
        private void Refresh_button_Click(object sender, EventArgs e)
        {
            save_visible_columns(SearchBy_comboBox.SelectedIndex);
            SearchBy_comboBox_SelectedIndexChanged(sender, e);
        }

        private async void Delete_button_Click(object sender, EventArgs e)
        {
            if (CrossCityReport || reportReadOnly || reportBusy || !reportReady || CurrentReportType != 1) return;
            try
            {
                var rows = MP_dataGridView.SelectedRows.Cast<DataGridViewRow>()
                    .Where(row => !row.IsNewRow && row.DataBoundItem is DataRowView)
                    .Select(row => ((DataRowView)row.DataBoundItem).Row).ToArray();
                if (rows.Length == 0) return;
                var groups = rows.GroupBy(RecordCity).ToDictionary(group => group.Key,
                    group => group.Select(row => Convert.ToInt64(row["رقم الفرد"])).Distinct().ToArray());
                string summary = string.Join(Environment.NewLine, groups.Select(group => group.Key + ": " + group.Value.Length + " people"));
                if (MessageBox.Show(this, "Delete the selected people?" + Environment.NewLine + summary,
                    "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                string connection = reportConnection;
                string username = Program.UserName;
                BeginReport();
                try
                {
                    var outcomes = await Task.Run(() =>
                    {
                        var messages = new List<string>();
                        foreach (var group in groups)
                        {
                            try
                            {
                                using (var cityConnection = new MySqlConnection(CityRecordWindow.ConnectionFor(connection, group.Key)))
                                {
                                    cityConnection.Open();
                                    using (var permission = new MySqlCommand("SELECT UserRoleID FROM `user` WHERE UserName=@user", cityConnection))
                                    {
                                        permission.Parameters.AddWithValue("@user", username);
                                        object role = permission.ExecuteScalar();
                                        if (role == null || (Convert.ToInt32(role) != 1 && Convert.ToInt32(role) != 8))
                                            throw new InvalidOperationException("Your role in this city does not permit deletion.");
                                    }
                                    using (var transaction = cityConnection.BeginTransaction())
                                    using (var command = new MySqlCommand("", cityConnection, transaction))
                                    {
                                        var names = new List<string>();
                                        for (int i = 0; i < group.Value.Length; i++)
                                        {
                                            string parameter = "@id" + i;
                                            names.Add(parameter);
                                            command.Parameters.AddWithValue(parameter, group.Value[i]);
                                        }
                                        command.CommandText = "DELETE FROM person WHERE P_ID IN (" + string.Join(",", names) + ")";
                                        int deleted = command.ExecuteNonQuery();
                                        command.Parameters.Clear();
                                        command.CommandText = "INSERT INTO `log` (Log_Type,Log_OnTable,Log_User,Log_Date,Log_Seen) VALUES (@text,'Person',@user,@date,0)";
                                        command.Parameters.AddWithValue("@text", "Delete from Persons: " + string.Join(",", group.Value));
                                        command.Parameters.AddWithValue("@user", username);
                                        command.Parameters.AddWithValue("@date", DateTime.Now);
                                        command.ExecuteNonQuery();
                                        transaction.Commit();
                                        messages.Add(group.Key + ": deleted " + deleted + " people.");
                                    }
                                }
                            }
                            catch (Exception error)
                            {
                                messages.Add(group.Key + ": deletion was not confirmed. Refresh before retrying. " +
                                    (CityReportingService.IsCityFailure(error) ? CityReportingService.DescribeFailure(error) : error.Message));
                            }
                        }
                        return string.Join(Environment.NewLine, messages);
                    });
                    if (!IsDisposed && !Disposing) MessageBox.Show(this, outcomes, "Deletion results");
                }
                finally { EndReport(); }
                if (!IsDisposed && !Disposing) SearchBy_comboBox_SelectedIndexChanged(sender, e);
            }
            catch (Exception error) { if (!IsDisposed) MessageBox.Show(this, error.Message, "Delete"); }
        }

        private void ExportToExcel_button_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && SearchBy_comboBox.SelectedIndex == 0)//application
            {
                System.Windows.Forms.Button btnSender = (System.Windows.Forms.Button)sender;
                System.Drawing.Point ptLowerLeft = new System.Drawing.Point(0, btnSender.Height);
                ptLowerLeft = btnSender.PointToScreen(ptLowerLeft);
                exportExcel_contextMenuStrip.Show(ptLowerLeft);
            }
            else
            {
                ExportToExcel_button_Click(sender, e);
            }
        }

        private void ExportToExcel_button_Click(object sender, EventArgs e)
        {
            if (!reportReady || reportBusy) return;
            try
            {
                //if Guest - Out of service - lawful - Media//
                if (Program.role == 4 ||
                    Program.role == 6 ||
                    Program.role == 7 ||
                    Program.role == 9)
                    throw new InvalidOperationException("Sorry ! You Don't have the permission for this action.");

                SaveCallDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private async void export_applications_ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (!reportReady || reportBusy) return;
            try
            {
                //if Guest - Out of service - lawful - Media//
                if (Program.role == 4 ||
                    Program.role == 6 ||
                    Program.role == 7 ||
                    Program.role == 9)
                    throw new InvalidOperationException("Sorry ! You Don't have the permission for this action.");

                await ExportSelectedCityApplicationsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void SaveCallDialog()
        {
            try
            {
                SaveFileDialog saveFileDialog1 = new SaveFileDialog();
                saveFileDialog1.Title = "Save Excel File";
                saveFileDialog1.Filter = "Excel files (*.xlsx)|*.xlsx";
                saveFileDialog1.ValidateNames = true;

                var res = saveFileDialog1.ShowDialog();
                if (res == DialogResult.OK && saveFileDialog1.FileName != "")
                {
                    string filename = filename = saveFileDialog1.FileName;
                    XLWorkbook wb = new XLWorkbook { RightToLeft = true };
                    DataTable ex_dt = new DataTable();

                    //defaultView gets the visible rows only//
                    if (bs.DataSource == null)
                        ex_dt = ((DataTable)MP_dataGridView.DataSource).DefaultView.ToTable();
                    else ex_dt = ((DataTable)bs.DataSource).DefaultView.ToTable();

                    //Remove invisible columns//
                    for (var j = 0; j <= MP_dataGridView.ColumnCount - 1; j++)
                    {
                        if (MP_dataGridView.Columns[j].Name == "StateHistory" || MP_dataGridView.Columns[j].Name == "City") continue;
                        if (MP_dataGridView.Columns[j].Visible == false)
                            ex_dt.Columns.Remove(MP_dataGridView.Columns[j].Name.ToString());
                    }
                    wb.Worksheets.Add(ex_dt, "Exported from App");

                    AddReportCoverage(wb);
                    wb.SaveAs(filename);
                    wb.Dispose();

                    Process.Start(filename);
                }
                else
                    return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void SaveCallDialog_2()
        {
            try
            {
                SaveFileDialog saveFileDialog1 = new SaveFileDialog();
                saveFileDialog1.Title = "Save Excel File";
                saveFileDialog1.Filter = "Excel files (*.xlsx)|*.xlsx";
                saveFileDialog1.ValidateNames = true;

                var res = saveFileDialog1.ShowDialog();
                if (res == DialogResult.OK && saveFileDialog1.FileName != "")
                {
                    string filename = filename = saveFileDialog1.FileName;
                    XLWorkbook wb = new XLWorkbook { RightToLeft = true };

                    //ADD bs.filter to Condition String//
                    //get visible IDs from datagrid
                    string mp_cond = " and PMP_ID in (";
                    for (int i = 0; i < MP_dataGridView.Rows.Count; i++)
                    {
                        if (MP_dataGridView.Rows[i].Visible)
                        {
                            mp_cond += MP_dataGridView.Rows[i].Cells["ID"].Value.ToString();
                            mp_cond += ",";
                        }
                    }
                    mp_cond = mp_cond.Remove(mp_cond.Length - 1, 1);
                    mp_cond += ")";

                    string export_cond = this.condition;
                    if (bs.Filter != "")
                        export_cond += mp_cond;
                     
                    DataTable ex_dt = s.Application_Details_Procedure(export_cond);

                    wb.Worksheets.Add(ex_dt, "Exported from App");

                    AddReportCoverage(wb);
                    wb.SaveAs(filename);
                    wb.Dispose();

                    Process.Start(filename);
                }
                else
                    return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        #endregion

        #region datagridview functions 
        private async void MP_dataGridView_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (CrossCityReport || reportReadOnly || reportBusy || !reportReady || e == null || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (SearchBy_comboBox.SelectedIndex != 0 || MP_dataGridView.Columns[e.ColumnIndex].Name != "StateHistory") return;
            try
            {
                var row = ((DataRowView)MP_dataGridView.Rows[e.RowIndex].DataBoundItem).Row;
                string city = RecordCity(row);
                var parameters = new Dictionary<string, object> { { "@project", row["رقم المشروع"] } };
                var report = await new CityReportingService().QueryAsync(reportConnection, Program.User_In_Database,
                    new[] { city }, "SELECT MicroProject_ID AS 'رقم المشروع', state.Name_ar AS 'الحالة', Date AS 'تاريخ الحالة' FROM microproject_state mps LEFT JOIN state ON mps.State_ID=state.ID WHERE MicroProject_ID=@project ORDER BY Date DESC", parameters, CancellationToken.None);
                if (IsDisposed || Disposing) return;
                if (report.FailedCities.Count > 0) throw new InvalidOperationException(report.Coverage);
                using (var details = new ShowDetails_Form(report.Cities[city].Tables[0], "حالات المشروع - " + city)) details.ShowDialog(this);
            }
            catch (Exception error) { if (!IsDisposed) MessageBox.Show(this, error.Message, "Project history"); }
        }
        private void MP_dataGridView_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (reportBusy) return;
            try
            {
                if (SearchBy_comboBox.SelectedIndex != 0) //just when search applications
                    return;

                if (e.RowIndex == MP_dataGridView.NewRowIndex || e.RowIndex < 0)
                    return;

                if (e.ColumnIndex != -1)
                    if (MP_dataGridView.Columns.Contains("StateHistory"))
                        if (e.ColumnIndex == MP_dataGridView.Columns["StateHistory"].Index)
                        {
                            Image image = Resources.show_item16;
                            e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
                            var size = image.Size;
                            var location = new System.Drawing.Point(
                                (e.CellBounds.Width - size.Width) / 2,
                                (e.CellBounds.Height - size.Height) / 2
                                );
                            location.Offset(e.CellBounds.Location);
                            e.Graphics.DrawImage(image, location);
                            e.Handled = true;
                        }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void dataGridView_FilterStringChanged(object sender, Zuby.ADGV.AdvancedDataGridView.FilterEventArgs e)
        {
            if (reportResetting || bs.DataSource == null) return;
            try
            {
                Original_Filter_String = MP_dataGridView.FilterString;
                bs.Filter = Original_Filter_String;
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }
        }
        private void dataGridView_SortStringChanged(object sender, Zuby.ADGV.AdvancedDataGridView.SortEventArgs e)
        {
            if (reportResetting || bs.DataSource == null) return;
            try
            {
                bs.Sort = MP_dataGridView.SortString;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }
        private void MP_dataGridView_RowHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (CrossCityReport || reportReadOnly || reportBusy || !reportReady || e == null || e.RowIndex < 0) return;
            if (!new[] { 0, 1, 3, 4, 5, 6, 7, 21 }.Contains(CurrentReportType)) return;
            try
            {
                var view = MP_dataGridView.Rows[e.RowIndex].DataBoundItem as DataRowView;
                if (view == null) return;
                string city = RecordCity(view.Row);
                if (city != Program.selected_database)
                    openCityRecord(city, CurrentReportType, view.Row);
                else OpenReportRecord(view.Row, CurrentReportType);
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Open record"); }
        }

        internal void OpenReportRecord(DataRow record, int reportType)
        {
            if (record == null) return;
            s = s ?? new Select();
            try
            {
                // Applications //
                if (reportType == 0)
                    if (record != null)
                    {
                        string ApplicationState = "";
                        SelectedDataRow = record;
                        if (SelectedDataRow != null)
                        {
                            if (SelectedDataRow["رقم المشروع"] == null ||
                                SelectedDataRow["رقم المشروع"] == DBNull.Value)
                                MicroProject_ID = -1;
                            else MicroProject_ID = int.Parse(SelectedDataRow["رقم المشروع"].ToString());

                            if (SelectedDataRow["رقم المستفيد"] == null ||
                                SelectedDataRow["رقم المستفيد"] == DBNull.Value)
                                Person_ID = -1;
                            else Person_ID = int.Parse(SelectedDataRow["رقم المستفيد"].ToString());

                            if (SelectedDataRow["نوع الاستمارة"] == null ||
                              SelectedDataRow["نوع الاستمارة"] == DBNull.Value)
                                ApplicationState = "";
                            else ApplicationState = SelectedDataRow["نوع الاستمارة"].ToString();
                        }

                        Form Appplication_New_Form = new Application_New_Form(main_form, MicroProject_ID, Person_ID, ApplicationState);
                        main_form.showNewTab(Appplication_New_Form, "Application", 0);

                    }

                // families //
                if (reportType == 1)
                {
                    SelectedDataRow = record;
                    if (SelectedDataRow != null)
                    {
                        if (SelectedDataRow["رقم العائلة"].ToString() == "" ||
                            SelectedDataRow["رقم العائلة"].ToString() == null || SelectedDataRow["رقم العائلة"] == null)
                            throw new InvalidOperationException("This Person Doesn't belong to a family");
                        Family_ID = int.Parse(SelectedDataRow["رقم العائلة"].ToString());
                        var P_ID = int.Parse(SelectedDataRow["رقم المستفيد"].ToString());

                        DataTable dt111 = s.Select_FamilyMembers(Family_ID.ToString(), P_ID.ToString());

                        using (var ShowDetails_Form = new ShowDetails_Form(dt111, "أفراد العائلة"))
                        {
                            ShowDetails_Form.ShowDialog();
                        }
                    }
                }

                // Attachments //
                if (reportType == 3)
                    if (record != null)
                    {
                        SelectedDataRow = record;
                        if (SelectedDataRow != null)
                        {
                            if (SelectedDataRow["رقم المشروع"] == null ||
                                SelectedDataRow["رقم المشروع"] == DBNull.Value)
                                MicroProject_ID = -1;
                            else MicroProject_ID = int.Parse(SelectedDataRow["رقم المشروع"].ToString());

                            if (SelectedDataRow["ID"] == null || SelectedDataRow["ID"] == DBNull.Value)
                                Image_ID = -1;
                            else Image_ID = int.Parse(SelectedDataRow["ID"].ToString());
                            MicroProject_ID = Convert.ToInt32(SelectedDataRow["رقم المشروع"]);
                        }

                        Form attachments_Form = new Attachments_Form(MicroProject_ID, Image_ID, main_form);
                        main_form.showNewTab(attachments_Form, "Attachments", 0);
                    }

                // Visits //
                if (reportType == 4)
                    if (record != null)
                    {
                        SelectedDataRow = record;
                        if (SelectedDataRow != null)
                        {
                            if (SelectedDataRow["رقم المشروع"] == null ||
                                SelectedDataRow["رقم المشروع"] == DBNull.Value)
                                MicroProject_ID = -1;
                            else MicroProject_ID = Convert.ToInt32(SelectedDataRow["رقم المشروع"].ToString());


                            var _Form = new ChooseVisitKind_Form(MicroProject_ID, main_form);
                            _Form.ShowDialog();
                        }
                    }

                //New visit forms
                if (reportType == 5)
                {
                    SelectedDataRow = record;
                    if (SelectedDataRow != null)
                    {
                        if (SelectedDataRow.IsNull("V_ID"))
                        {
                            MessageBox.Show("Open Visit Results and select Kobo to view this synced visit.");
                            return;
                        }
                        var V_ID = int.Parse(SelectedDataRow["V_ID"].ToString());
                        var Beneficiary_ID = int.Parse(SelectedDataRow["رقم المستفيد"].ToString());
                        var Category_ID = int.Parse(SelectedDataRow["Category_ID"].ToString());
                        var V_Num = SelectedDataRow["رقم الزيارة"].ToString();

                        string V_NAME_TO_SHOW;
                        if (V_Num == "2") V_NAME_TO_SHOW = "Second visit";
                        else if (V_Num == "3*") V_NAME_TO_SHOW = "Third * visit";
                        else if (V_Num == "3") V_NAME_TO_SHOW = "Third visit";
                        else V_NAME_TO_SHOW = "";

                        if (Category_ID == 1 || Category_ID == 2)
                        {
                            Form Visit_V_Form = new V_ME_Taxi_Form(V_ID, main_form);
                            main_form.showNewTab(Visit_V_Form, V_NAME_TO_SHOW, 0);
                        }
                        else
                        {
                            Form Visit_O_Form = new V_ME_Other_Form(V_ID, main_form);
                            main_form.showNewTab(Visit_O_Form, V_NAME_TO_SHOW, 0);
                        }
                    }
                }

                // Checklists //
                if (reportType == 6)
                    if (record != null)
                    {
                        SelectedDataRow = record;
                        if (SelectedDataRow != null)
                        {
                            if (SelectedDataRow["رقم المشروع"] == null ||
                                SelectedDataRow["رقم المشروع"] == DBNull.Value)
                                MicroProject_ID = -1;
                            else MicroProject_ID = int.Parse(SelectedDataRow["رقم المشروع"].ToString());
                        }

                        Form Form = new CheckList_Form(MicroProject_ID, main_form);
                        main_form.showNewTab(Form, "Check List", 0);
                    }

                // SpecialCase //
                if (reportType == 7)
                    if (record != null)
                    {
                        int SC_ID = -1;
                        SelectedDataRow = record;
                        if (SelectedDataRow != null)
                        {
                            if (SelectedDataRow["ID"] == null || SelectedDataRow["ID"] == DBNull.Value)
                                SC_ID = -1;
                            else SC_ID = int.Parse(SelectedDataRow["ID"].ToString());

                        }

                        Form Form = new SpecialCase_Form(SC_ID, main_form);
                        main_form.showNewTab(Form, "SpecialCase", 0);
                    }

                // Profession Meetings //
                if (reportType == 21)
                    if (record != null)
                    {
                        int meetingId = -1;
                        SelectedDataRow = record;
                        if (SelectedDataRow != null)
                        {
                            if (SelectedDataRow["رقم الاجتماع"] != null &&
                                SelectedDataRow["رقم الاجتماع"] != DBNull.Value)
                                meetingId = int.Parse(SelectedDataRow["رقم الاجتماع"].ToString());
                        }

                        Form form = new ProfessionMeetings_Form(main_form, meetingId);
                        main_form.showNewTab(form, "Profession Meetings", 0);
                    }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private async void MP_dataGridView_SelectionChanged(object sender, EventArgs e)
        {
            int SelectedRowCount = MP_dataGridView.SelectedRows.Cast<DataGridViewRow>().Count(row => !row.IsNewRow);
            Selected_label.Text = "Selected: " + SelectedRowCount;
            if (selectionCancellation != null) selectionCancellation.Cancel();
            Sum_FamilyMembers_label.Text = "";
            PIDs_array = new int[0];
            P_Names_array = new string[0];
            if (reportBusy || reportResetting || !reportReady) return;
            try
            {
                if (user_mode && searchBy_list != null && SearchBy_comboBox.SelectedItem != null)
                {

                    // Applications //
                    if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(0))
                    {
                        if (SelectedRowCount >= 1)
                        {
                            double sum = 0;
                            for (var i = 0; i < SelectedRowCount; i++)
                            {
                                var SelectedDataRow = ((DataRowView)MP_dataGridView.SelectedRows[i].DataBoundItem).Row;
                                if (!SelectedDataRow.IsNull("عدد أفراد المقيمين في المنزل")) sum += Convert.ToDouble(SelectedDataRow["عدد أفراد المقيمين في المنزل"]);
                            }

                            Sum_FamilyMembers_label.Text = "Num At Home: " + sum.ToString("#,##0");
                        }
                    }

                    // Families //
                    if (SearchBy_comboBox.SelectedItem.ToString() == searchBy_list.ElementAt<string>(1))
                        if (SelectedRowCount >= 1)
                        {
                            PIDs_array = new int[SelectedRowCount];
                            P_Names_array = new string[SelectedRowCount];

                            for (var i = 0; i < SelectedRowCount; i++)
                            {
                                PersonSelectedDataRow = ((DataRowView)MP_dataGridView.SelectedRows[i].DataBoundItem).Row;
                                PIDs_array[i] = int.Parse(PersonSelectedDataRow["رقم الفرد"].ToString());
                                P_Names_array[i] = PersonSelectedDataRow["الفرد"].ToString();
                            }
                        }

                    // Keep each selected loan tied to its city before calculating totals.
                    if (CurrentReportType == 2 && loadedLoanSummary != null)
                        await UpdateSelectedLoanSummaryAsync();
                    // Loans //
                    else if (!CrossCityReport && CurrentReportType == 2)
                    {
                        if (SelectedRowCount >= 1)
                        {
                            IDs_array = new int[SelectedRowCount];

                            for (var i = 0; i < SelectedRowCount; i++)
                            {
                                LoanSelectedDataRow = ((DataRowView)MP_dataGridView.SelectedRows[i].DataBoundItem).Row;
                                IDs_array[i] = int.Parse(LoanSelectedDataRow["ID"].ToString());
                            }

                            var str = "(" + string.Join(", ",
                                Array.ConvertAll(IDs_array, v => v.ToString(CultureInfo.InvariantCulture))) + ")";

                            Calculate_ImportExportMoney(str);
                        }
                        else
                        {
                            Calculate_ImportExportMoney("");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void MP_dataGridView_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.Cancel = true;
        }
        private void SearchToolBar_Search(object sender, Zuby.ADGV.AdvancedDataGridViewSearchToolBarSearchEventArgs e)
        {
            if (reportBusy || bs.DataSource == null) return;
            try
            {
                var columns = e.ColumnToSearch != null
                    ? new[] { e.ColumnToSearch.Name }
                    : MP_dataGridView.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible && column.Name != "StateHistory")
                        .Select(column => column.Name).ToArray();
                bs.Filter = ReportFilterParameters.GridText(columns, e.ValueToSearch, e.WholeWord, Original_Filter_String);

                /*
                           bool restartsearch = true;
                           int startColumn = 0;
                           int startRow = 0;
                           if (!e.FromBegin)
                           {
                               bool endcol; bool endrow;

                               endcol = Search_DataGridView.CurrentCell.ColumnIndex + 1 >= Search_DataGridView.ColumnCount;
                               endrow = Search_DataGridView.CurrentCell.RowIndex + 1 >= Search_DataGridView.RowCount;

                               if (endcol && endrow)
                               {
                                   startColumn = Search_DataGridView.CurrentCell.ColumnIndex;
                                   startRow = Search_DataGridView.CurrentCell.RowIndex;
                               }
                               else
                               {
                                   startColumn = endcol ? 0 : Search_DataGridView.CurrentCell.ColumnIndex + 1;
                                   startRow = Search_DataGridView.CurrentCell.RowIndex + (endcol ? 1 : 0);
                               }
                           }
                           DataGridViewCell c = Search_DataGridView.FindCell(
                               e.ValueToSearch,
                               e.ColumnToSearch != null ? e.ColumnToSearch.Name : null,
                               startRow,
                               startColumn,
                               e.WholeWord,
                               e.CaseSensitive);
                           if (c == null && restartsearch)
                           {
                               c = Search_DataGridView.FindCell(
                               e.ValueToSearch,
                               e.ColumnToSearch != null ? e.ColumnToSearch.Name : null,
                               0,
                               0,
                               e.WholeWord,
                              e.CaseSensitive);
                           }

                           if (c != null)
                           {
                               Search_DataGridView.CurrentCell = c;
                               if (e.FromBegin)
                                   SearchToolBar.Items["button_frombegin"].PerformClick();
                           }
                           else
                               MessageBox.Show("لا يوجد نتائج لعرضها"); 
               */
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }
        }
        private void bs_ListChanged(object sender, System.ComponentModel.ListChangedEventArgs e)
        {
            if (reportResetting || bs.DataSource == null) return;
            try
            {
                if (MP_dataGridView.DataSource != null && MP_dataGridView.Rows.Count != 0)
                {
                    BindingSource f_bs = (BindingSource)MP_dataGridView.DataSource;
                    DataTable filtered_dt;

                    if (MP_dataGridView.Columns.Contains("رقم الاجتماع"))
                    {
                        filtered_dt = ((DataTable)f_bs.DataSource).DefaultView.ToTable(true, ReportIdentityColumns("رقم الاجتماع"));
                        Count_label.Text = "Meetings Count: " + filtered_dt.Rows.Count.ToString("#,##0");
                    }
                    else if (MP_dataGridView.Columns.Contains("رقم المشروع"))
                    {
                        filtered_dt = ((DataTable)f_bs.DataSource).DefaultView.ToTable(true, ReportIdentityColumns("رقم المشروع"));
                        Count_label.Text = "Projects Count: " + filtered_dt.Rows.Count.ToString("#,##0");
                    }
                    else
                    {
                        Count_label.Text = "All: " + MP_dataGridView.Rows.Count.ToString("#,##0");
                    }
                }

                Color_Duplicate_Beneficiaries();
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }
        }
        #endregion

        #region mouse hover

        private void ExportToExcel_button_MouseEnter(object sender, EventArgs e)
        {
            ExportToExcel_button.BackgroundImage = Resources.Excel_L;
        }

        private void ExportToExcel_button_MouseLeave(object sender, EventArgs e)
        {
            ExportToExcel_button.BackgroundImage = Resources.Excel_D;
        }

        private void Refresh_button_MouseEnter(object sender, EventArgs e)
        {
            if (Settings.Default.theme == "Light")
                Refresh_button.BackgroundImage = Resources.Refresh2_L;
            else Refresh_button.BackgroundImage = Resources.Refresh2_D;
        }

        private void Refresh_button_MouseLeave(object sender, EventArgs e)
        {
            if (Settings.Default.theme == "Light")
                Refresh_button.BackgroundImage = Resources.Refresh2_D;
            else Refresh_button.BackgroundImage = Resources.Refresh2_L;
        }

        private void button1_MouseEnter(object sender, EventArgs e)
        {
            if (Hided)
            {
                if (Settings.Default.theme == "Light")
                    ShowHide_button.BackgroundImage = Resources.Show2_D;
                else ShowHide_button.BackgroundImage = Resources.Show2_L;
            }
            else
            {
                if (Settings.Default.theme == "Light")
                    ShowHide_button.BackgroundImage = Resources.Hide2_D;
                else ShowHide_button.BackgroundImage = Resources.Hide2_L;
            }
        }

        private void button1_MouseLeave(object sender, EventArgs e)
        {
            if (Hided)
            {
                if (Settings.Default.theme == "Light")
                    ShowHide_button.BackgroundImage = Resources.Show2_L;
                else ShowHide_button.BackgroundImage = Resources.Show2_D;
            }
            else
            {
                if (Settings.Default.theme == "Light")
                    ShowHide_button.BackgroundImage = Resources.Hide2_L;
                else ShowHide_button.BackgroundImage = Resources.Hide2_D;
            }
        }

        private void ApplyFilter_button_MouseEnter(object sender, EventArgs e)
        {
            //if (Settings.Default.theme == "Light")
            ApplyFilter_button.BackgroundImage = Resources.Apply0;
            //else ShowHide_button.BackgroundImage = Resources.Show2_L; 
        }

        private void ApplyFilter_button_MouseLeave(object sender, EventArgs e)
        {
            //if (Settings.Default.theme == "Light")
            ApplyFilter_button.BackgroundImage = Resources.Apply1;
            //else ShowHide_button.BackgroundImage = Resources.Show2_D; 
        }

        #endregion

        #region right click menu 
        private void showHideProfileImagesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (CrossCityReport || reportReadOnly || reportBusy || !reportReady) return;
            try
            {
                if (show_images)
                    show_images = false;
                else show_images = true;
                SearchBy_comboBox_SelectedIndexChanged(sender, e);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private void refreshPageToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Refresh_button_Click(sender, e);
        }

        private void searchToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                Form Search_Form = new Search_Form(main_form);
                main_form.showNewTab(Search_Form, "Search", 0);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void statisticsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                Form Statistics_Form = new Statistics_Form(main_form);
                main_form.showNewTab(Statistics_Form, "Statistics", 0);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void taskBoardToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                var projectsTasks = new TaskBoard_Form(main_form);
                main_form.showNewTab(projectsTasks, "Task Board", 0);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        //private void showHideFiltersToolStripMenuItem_Click(object sender, EventArgs e)
        //{
        //    show_hide_button_Click(sender, e);
        //}

        private void clearAllFiltersToolStripMenuItem_Click(object sender, EventArgs e)
        {
            //clear checkboxComboboxes
            foreach (System.Windows.Forms.Control ctrl in filters_tableLayoutPanel.Controls)
            {
                if (ctrl is PresentationControls.CheckBoxComboBox cb)
                    cb.ClearSelection();
            }

            RequestedFrom_textBox.Text = RequestedTo_textBox.Text
                = FundedFrom_textBox.Text = FundedTo_textBox.Text = "";

            lastvisit_condition =
            ApplyDate_condition = FundedDate_condition
                = RequestedAmount_condition = FundedAmount_condition = "";

            LastVisit_checkBox.Checked =
            ApplyDate_checkBox.Checked = FundedDate_checkBox.Checked = false;

            //SearchBy_textBox.Text = "";
            Refresh_button_Click(sender, e);
        }
        #endregion

        #region show/hide coulumns button
        private void Show_Hide_ToolStrip_ButtonClick(object sender, EventArgs e)
        {
            try
            {
                Show_Hide_ToolStrip.ShowDropDown();
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }
        }
        private void Bind_Show_Hide_ToolStrip()
        {
            ToolStripMenuItem Hide_Columns = Show_Hide_ToolStrip.DropDownItems[0] as ToolStripMenuItem;
            ToolStripMenuItem Show_Columns = Show_Hide_ToolStrip.DropDownItems[1] as ToolStripMenuItem;

            Show_Columns.DropDownItems.Clear();
            Hide_Columns.DropDownItems.Clear();

            foreach (DataGridViewColumn C in MP_dataGridView.Columns)
            {
                //if (!C.Name.Contains("ID"))
                if (C.Visible)
                    Hide_Columns.DropDownItems.Add(C.Name);
                else
                    Show_Columns.DropDownItems.Add(C.Name);
            }
        }
        private void showHideFiltersToolStripMenuItem_Click(object sender, EventArgs e)
        {
            show_hide_button_Click(sender, e);
        }
        private void Show_MenuItem_DropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            try
            {
                MP_dataGridView.Columns[e.ClickedItem.Text].Visible = true;
                Bind_Show_Hide_ToolStrip();
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }
        }
        private void Hide_MenuItem_DropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            try
            {
                MP_dataGridView.Columns[e.ClickedItem.Text].Visible = false;
                Bind_Show_Hide_ToolStrip();
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }
        }
        private void showAllToolStripMenuItem_Clicked(object sender, EventArgs e)
        {
            try
            {
                for (int i = 0; i < MP_dataGridView.Columns.Count; i++)
                    MP_dataGridView.Columns[i].Visible = true;
                Bind_Show_Hide_ToolStrip();
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }
        }
        private void Show_MenuItem_Closing(object sender, ToolStripDropDownClosingEventArgs e)
        {
            try
            {
                if (Show_MenuItem.DropDownItems.Count > 0)
                {
                    if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)
                    {
                        e.Cancel = true;
                    }
                }
                SearchToolBar.SetColumns(MP_dataGridView.Columns);

            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }

        }
        private void Hide_MenuItem_Closing(object sender, ToolStripDropDownClosingEventArgs e)
        {
            try
            {
                if (Hide_MenuItem.DropDownItems.Count > 0)
                {
                    if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)
                    {
                        e.Cancel = true;
                    }
                }
                SearchToolBar.SetColumns(MP_dataGridView.Columns);

            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("MySql") || ex.Message.Contains("MySQL")) { MessageBox.Show("please check your network and try again", "Error"); } else if (ex.Message.Contains("host")) { MessageBox.Show("please check the server or your network connection and try again", "Error"); } else { MessageBox.Show(ex.Message, "Error"); }
            }

        }
        #endregion

        #region save visible arrays for each tab in search 
        private string[] arr_str;
        private void save_visible_columns(int index)
        { 
            //// Save visibility as 1/0 instead of names
            var values = MP_dataGridView.Columns
                .Cast<DataGridViewColumn>()
                .Select(c => c.Visible ? "1" : "0");

            string value_str = string.Join(",", values); 
            switch (index)
            {
                case 0:  Settings.Default.Search0_Visible_arr = value_str; break;
                case 1:  Settings.Default.Search1_Visible_arr = value_str; break;
                case 2:  Settings.Default.Search2_Visible_arr = value_str; break;
                case 3:  Settings.Default.Search3_Visible_arr = value_str; break;
                case 4:  Settings.Default.Search4_Visible_arr = value_str; break;
                case 5:  Settings.Default.Search5_Visible_arr = value_str; break;
                case 6:  Settings.Default.Search6_Visible_arr = value_str; break;
                case 7:  Settings.Default.Search7_Visible_arr = value_str; break;
                case 8:  Settings.Default.Search8_Visible_arr = value_str; break;
                case 9:  Settings.Default.Search9_Visible_arr = value_str; break;
                case 10: Settings.Default.Search10_Visible_arr = value_str; break;
                case 11: Settings.Default.Search11_Visible_arr = value_str; break;
                case 12: Settings.Default.Search12_Visible_arr = value_str; break;
                case 13: Settings.Default.Search13_Visible_arr = value_str; break;
                case 14: Settings.Default.Search14_Visible_arr = value_str; break;
                case 15: Settings.Default.Search15_Visible_arr = value_str; break;
                case 16: Settings.Default.Search16_Visible_arr = value_str; break;
                case 17: Settings.Default.Search17_Visible_arr = value_str; break;
                case 18: Settings.Default.Search18_Visible_arr = value_str; break;
                case 19: Settings.Default.Search19_Visible_arr = value_str; break;
                case 20: Settings.Default.Search20_Visible_arr = value_str; break;
            }  
            Settings.Default.Save();
        }
        private void restore_visible_columns(int index)
        {
            try
            {  
                //// Save visibility as 1/0 instead of names
                string saved = "";
                switch (index)
                {
                    case 0:  saved = Settings.Default.Search0_Visible_arr; break;
                    case 1:  saved = Settings.Default.Search1_Visible_arr; break;
                    case 2:  saved = Settings.Default.Search2_Visible_arr; break;
                    case 3:  saved = Settings.Default.Search3_Visible_arr; break;
                    case 4:  saved = Settings.Default.Search4_Visible_arr; break;
                    case 5:  saved = Settings.Default.Search5_Visible_arr; break;
                    case 6:  saved = Settings.Default.Search6_Visible_arr; break;
                    case 7:  saved = Settings.Default.Search7_Visible_arr; break;
                    case 8:  saved = Settings.Default.Search8_Visible_arr; break;
                    case 9:  saved = Settings.Default.Search9_Visible_arr; break;
                    case 10: saved = Settings.Default.Search10_Visible_arr; break;
                    case 11: saved = Settings.Default.Search11_Visible_arr; break;
                    case 12: saved = Settings.Default.Search12_Visible_arr; break;
                    case 13: saved = Settings.Default.Search13_Visible_arr; break;
                    case 14: saved = Settings.Default.Search14_Visible_arr; break;
                    case 15: saved = Settings.Default.Search15_Visible_arr; break;
                    case 16: saved = Settings.Default.Search16_Visible_arr; break;
                    case 17: saved = Settings.Default.Search17_Visible_arr; break;
                    case 18: saved = Settings.Default.Search18_Visible_arr; break;
                    case 19: saved = Settings.Default.Search19_Visible_arr; break;
                    case 20: saved = Settings.Default.Search20_Visible_arr; break;
                    default: saved = ""; break;
                }

                if (string.IsNullOrWhiteSpace(saved))
                {
                    // default: show all columns
                    foreach (DataGridViewColumn col in MP_dataGridView.Columns)
                        col.Visible = true;
                    return;
                }

                string[] values = saved.Split(',');
                for (int i = 0; i < MP_dataGridView.ColumnCount && i < values.Length; i++)
                {
                    MP_dataGridView.Columns[i].Visible = (values[i] == "1");
                }
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("Index was outside the bounds of the array")
                    || ex.Message.Contains("Input string was not in a correct format"))
                { }
                else MessageBox.Show(ex.Message);

                save_visible_columns(index);
            }
        }

        private void Search_Form_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (reportCancellation != null) reportCancellation.Cancel();
            save_visible_columns(SearchBy_comboBox.SelectedIndex);
        }

        #endregion

    }
}
