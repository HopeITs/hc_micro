using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using MySql.Data.MySqlClient;

public static class PM06SurveyTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int passed;
    private delegate bool WindowCallback(IntPtr window, IntPtr state);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint id, WindowCallback callback, IntPtr state);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder value, int size);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    private static object Field(object form, string name) { return form.GetType().GetField(name, Private).GetValue(form); }
    private static object Call(object form, string name, params object[] args)
    {
        try { return form.GetType().GetMethod(name, Private).Invoke(form, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
    }
    private static void Assert(string name, bool condition)
    {
        if (!condition) throw new InvalidOperationException("PM06: " + name);
        passed++; Console.WriteLine("PASS06: " + name);
    }
    private static void Validate(object form, string name, string method, bool expected, params object[] args)
    {
        bool actual=false;
        int dialogs=WithDialogs(delegate { actual=(bool)Call(form,method,args); });
        Assert(name,actual==expected && (expected ? dialogs==0 : dialogs>0));
    }
    private static int WithDialogs(Action action)
    {
        int dialogs=0;
        using (var timer=new Timer { Interval=50 })
        {
            timer.Tick += delegate {
                EnumThreadWindows(GetCurrentThreadId(), delegate(IntPtr window, IntPtr state) {
                    var className=new StringBuilder(64);
                    GetClassName(window,className,className.Capacity);
                    if(className.ToString()=="#32770") { dialogs++; PostMessage(window,0x111,(IntPtr)1,IntPtr.Zero); }
                    return true;
                },IntPtr.Zero);
            };
            timer.Start();
            action();
            timer.Stop();
            return dialogs;
        }
    }
    private static string Scalar(string connection,string sql)
    {
        using(var conn=new MySqlConnection(connection))
        {conn.Open();using(var cmd=new MySqlCommand(sql,conn)) return Convert.ToString(cmd.ExecuteScalar());}
    }
    public static void Run(Form form,string connection,string artifactDirectory)
    {
        passed=0;
        var academic=(NumericUpDown)Field(form,"question1Academic_numericUpDown");
        var other=(NumericUpDown)Field(form,"question1Other_numericUpDown");
        var detail=(TextBox)Field(form,"question1Other_textBox");
        var layout=(TableLayoutPanel)Field(form,"countOptions1_tableLayoutPanel");
        var numbers=new[]{(NumericUpDown)Field(form,"countOption1_numericUpDown"),(NumericUpDown)Field(form,"countOption2_numericUpDown"),(NumericUpDown)Field(form,"countOption3_numericUpDown"),academic,other};
        Assert("Question one presents five vertically stacked options",layout.RowCount==5 && numbers.Take(4).Select((control,index)=>layout.GetRow(control)==index && layout.GetColumn(control)==0).All(value=>value) && layout.GetRow(other.Parent)==4);
        other.Value=1; layout.PerformLayout();
        Assert("Counts align right of labels and Other details align left",other.Left>((Label)Field(form,"question1Other_label")).Right && detail.Right<((Label)Field(form,"question1Other_label")).Left);
        Assert("Stacked options do not overlap the following question",layout.Bottom<((Label)Field(form,"question7_label")).Top);
        academic.Value=2; other.Value=0;
        Assert("Question one Other details stay visible with zero count",detail.Visible);
        other.Value=1;
        Assert("Other count keeps detail field visible",detail.Visible);
        detail.Text="retained fixture"; other.Value=0;
        Assert("Zeroing Other preserves its visible editable details",detail.Visible && detail.Text=="retained fixture");
        var reference=(TextBox)Field(form,"countOption15_other_textBox");
        Assert("Question one Other textbox matches question seven size margins and alignment",detail.Size==reference.Size && detail.Margin==reference.Margin && detail.RightToLeft==reference.RightToLeft && detail.TextAlign==reference.TextAlign);
        var audienceOther=(CheckBox)Field(form,"targetAudience_other_checkBox");
        var audienceDetail=(TextBox)Field(form,"targetAudience_other_textBox");
        Assert("Question four Other textbox is visible without selecting Other",!audienceOther.Checked && audienceDetail.Visible);
        audienceOther.Checked=true; audienceDetail.Text="retained audience fixture"; audienceOther.Checked=false;
        Assert("Unchecking question four Other retains visible text",audienceDetail.Visible && audienceDetail.Text=="retained audience fixture");
        var attendance=(NumericUpDown)Field(form,"attendanceCount_numericUpDown");
        attendance.Value=8;
        string[][] groups={
            new[]{"countOption1_numericUpDown","countOption2_numericUpDown","countOption3_numericUpDown","question1Academic_numericUpDown","question1Other_numericUpDown"},
            new[]{"countOption4_numericUpDown","countOption5_numericUpDown","countOption6_numericUpDown"},
            new[]{"countOption7_numericUpDown","countOption8_numericUpDown","countOption9_numericUpDown"},
            new[]{"numericUpDown1","numericUpDown2","numericUpDown3"},
            Enumerable.Range(10,6).Select(i=>"countOption"+i+"_numericUpDown").ToArray(),
            Enumerable.Range(1,8).Select(i=>"marketingOption"+i+"_numericUpDown").ToArray(),
            Enumerable.Range(16,4).Select(i=>"countOption"+i+"_numericUpDown").ToArray(),
            Enumerable.Range(20,4).Select(i=>"countOption"+i+"_numericUpDown").ToArray()
        };
        string[] questions={"1","2","3","6","7","11","13","17"};
        for(int index=0;index<groups.Length;index++)
        {
            var controls=groups[index].Select(name=>(NumericUpDown)Field(form,name)).ToArray();
            foreach(var control in controls)control.Value=0;
            controls[0].Value=1;
            Validate(form,"Q"+questions[index]+" below attendance accepted","ValidateQuestionTotal",true,questions[index],controls);
            controls[0].Value=20;
            Validate(form,"Q"+questions[index]+" above attendance accepted","ValidateQuestionTotal",true,questions[index],controls);
            controls[0].Value=0;
            Validate(form,"Q"+questions[index]+" zero count accepted","ValidateQuestionTotal",true,questions[index],controls);
        }
        var season=(DataGridView)Field(form,"season_dataGridView");
        var challenges=(DataGridView)Field(form,"challenges_dataGridView");
        foreach(var pair in new[]{Tuple.Create("8",season,0),Tuple.Create("16",challenges,1)})
        {
            pair.Item2.Rows.Clear();
            int row=pair.Item2.Rows.Add();
            pair.Item2.Rows[row].Cells[pair.Item3].Value=1;
            Validate(form,"Grid Q"+pair.Item1+" below attendance accepted","ValidateQuestionGridTotal",true,pair.Item1,pair.Item2,pair.Item3);
            pair.Item2.Rows[row].Cells[pair.Item3].Value=20;
            Validate(form,"Grid Q"+pair.Item1+" above attendance accepted","ValidateQuestionGridTotal",true,pair.Item1,pair.Item2,pair.Item3);
            pair.Item2.Rows[row].Cells[pair.Item3].Value=-1;
            Validate(form,"Grid Q"+pair.Item1+" rejects negative count","ValidateQuestionGridTotal",false,pair.Item1,pair.Item2,pair.Item3);
            pair.Item2.Rows[row].Cells[pair.Item3].Value="0.5";
            Validate(form,"Grid Q"+pair.Item1+" rejects fractional count","ValidateQuestionGridTotal",false,pair.Item1,pair.Item2,pair.Item3);
        }
        foreach(var field in form.GetType().GetFields(Private))
        {
            if(field.FieldType==typeof(NumericUpDown) && field.Name!="invitedCount_numericUpDown" && field.Name!="attendanceCount_numericUpDown" && field.Name!="absenceCount_numericUpDown")
                ((NumericUpDown)field.GetValue(form)).Value=2;
            if(field.FieldType==typeof(TextBox))((TextBox)field.GetValue(form)).Text="Synthetic detail";
            if(field.FieldType==typeof(RichTextBox))((RichTextBox)field.GetValue(form)).Text="Synthetic answer";
        }
        ((NumericUpDown)Field(form,"invitedCount_numericUpDown")).Value=10;
        attendance.Value=8;
        ((CheckBox)Field(form,"targetAudience_checkBox1")).Checked=true;
        ((CheckBox)Field(form,"guild_checkBox3")).Checked=true;
        season.Rows.Clear(); season.Rows.Add(2,"From","To","Reason");
        challenges.Rows.Clear(); challenges.Rows.Add("Fixture challenge",2,"Solution");
        var equipment=(DataGridView)Field(form,"equipment_dataGridView");
        equipment.Rows.Clear();equipment.Rows.Add("Fixture specialty","Fixture equipment");
        var attendees=(DataGridView)Field(form,"attendees_dataGridView");
        attendees.Rows.Clear();
        Validate(form,"Final save accepts empty attendee list and mismatched answer totals","ValidateBeforeSave",true);
        for(int i=0;i<9;i++)
        {int row=attendees.Rows.Add();attendees.Rows[row].Cells[1]=new DataGridViewTextBoxCell{Value="Synthetic attendee "+i};attendees.Rows[row].Cells[2].Value="Fixture";}
        Validate(form,"Final save accepts more attendee names than attendance","ValidateBeforeSave",true);
        detail.Clear();
        Validate(form,"Other details remain required for final save","ValidateBeforeSave",false);
        detail.Text="تعلم ذاتي";
        audienceOther.Checked=true; audienceDetail.Clear();
        Validate(form,"Question four Other details remain conditionally required","ValidateBeforeSave",false);
        audienceDetail.Text="Synthetic audience details"; audienceOther.Checked=false;
        var place=(TextBox)Field(form,"place_textBox");place.Clear();
        Validate(form,"Required meeting place remains enforced","ValidateBeforeSave",false);
        place.Text="Synthetic place";
        var memo=(RichTextBox)Field(form,"memo1_richTextBox");memo.Clear();
        Validate(form,"Required text answer remains enforced","ValidateBeforeSave",false);
        memo.Text="Synthetic answer";
        attendance.Value=0;
        Validate(form,"Required final attendance remains enforced","ValidateBeforeSave",false);
        attendance.Value=8;
        Validate(form,"Complete fixture remains valid after negative tests","ValidateBeforeSave",true);
        var suggestions=(AutoCompleteStringCollection)Call(form,"GetSpecializationSuggestions");
        Assert("Specialization suggestions include project, equipment, attendance and participant history",
            new[]{"Fixture","تخصص المعدات","تخصص الحضور","Synthetic speciality"}.All(value=>suggestions.Cast<string>().Contains(value,StringComparer.OrdinalIgnoreCase)));
        Assert("Specialization suggestions trim and deduplicate existing values",
            suggestions.Cast<string>().Count(value=>string.Equals(value,"Fixture",StringComparison.OrdinalIgnoreCase))==1 && suggestions.Cast<string>().All(value=>value==value.Trim()));
        const string newSpecialization="اختصاص جديد";
        equipment.CurrentCell=equipment.Rows[0].Cells[0];
        using(var editor=new DataGridViewTextBoxEditingControl{EditingControlDataGridView=equipment,Text=newSpecialization})
        {
            var editorEvent=new DataGridViewEditingControlShowingEventArgs(editor,new DataGridViewCellStyle());
            Call(form,"dataGridView_EditingControlShowing",equipment,editorEvent);
            Assert("Specialization editor suggests without replacing new Arabic text",
                editor.AutoCompleteMode==AutoCompleteMode.Suggest && editor.AutoCompleteSource==AutoCompleteSource.CustomSource && editor.RightToLeft==RightToLeft.Yes && editor.Text==newSpecialization);
            equipment.CurrentCell=equipment.Rows[0].Cells[1];
            Call(form,"dataGridView_EditingControlShowing",equipment,editorEvent);
            Assert("Reused editor clears autocomplete in other columns",editor.AutoCompleteMode==AutoCompleteMode.None && editor.AutoCompleteSource==AutoCompleteSource.None);
            foreach(string field in new[]{"attendees_dataGridView","participant1_dataGridView","participant2_dataGridView","participant3_dataGridView","participant4_dataGridView"})
            {
                var grid=(DataGridView)Field(form,field);
                grid.CurrentCell=grid.Rows[0].Cells[2];
                Call(form,"dataGridView_EditingControlShowing",grid,editorEvent);
                Assert("Specialization suggestions enabled for "+field,editor.AutoCompleteMode==AutoCompleteMode.Suggest);
            }
        }
        equipment.Rows[0].Cells[0].Value="  "+newSpecialization+"  ";
        int meetingId;
        using(var draft=(Form)Activator.CreateInstance(form.GetType()))
        {
            WithDialogs(delegate { Call(draft,"SaveMeeting",true); });
            meetingId=(int)Field(draft,"currentMeetingId");
            Assert("Untouched form saves as draft with missing header values",meetingId>0 && Scalar(connection,"SELECT CONCAT(Record_State,':',Career_ID IS NULL,':',MeetingDate IS NULL,':',InvitedCount IS NULL,':',AttendanceCount IS NULL,':',AbsenceCount IS NULL) FROM profession_meeting WHERE ID="+meetingId)=="Draft:1:1:1:1:1");
            Assert("Untouched draft creates no fabricated survey responses",Scalar(connection,"SELECT (SELECT COUNT(*) FROM profession_meeting_competition WHERE Meeting_ID="+meetingId+")+(SELECT COUNT(*) FROM profession_meeting_challenge WHERE Meeting_ID="+meetingId+")+(SELECT COUNT(*) FROM profession_meeting_option_answer WHERE Meeting_ID="+meetingId+")")=="0");
            Call(draft,"PopulateProfessionComboBox");
            Call(draft,"LoadProfessionMeeting",meetingId);
            Assert("Blank draft reopens without selecting a date",(bool)Field(draft,"isDraftRecord") && !((DateTimePicker)Field(draft,"dateTimePicker1")).Checked);
            WithDialogs(delegate { Call(draft,"SaveMeeting",false); });
            Assert("Incomplete draft cannot be finalized",Scalar(connection,"SELECT Record_State FROM profession_meeting WHERE ID="+meetingId)=="Draft");
            ((TextBox)Field(draft,"question1Other_textBox")).Text="Draft detail";
            draft.GetType().GetField("professionMeeting_IsDirty",Private).SetValue(draft,true);
            WithDialogs(delegate { Call(draft,"SaveMeeting",true); });
            Assert("Draft edits update the same record and retain unselected details",(int)Field(draft,"currentMeetingId")==meetingId && Scalar(connection,"SELECT CONCAT(Is_Selected,':',Other_Text) FROM profession_meeting_option_answer WHERE Meeting_ID="+meetingId)=="0:Draft detail");
            Call(draft,"LoadProfessionMeeting",meetingId);
            Assert("Unselected details reload without selecting Other",((NumericUpDown)Field(draft,"question1Other_numericUpDown")).Value==0 && ((TextBox)Field(draft,"question1Other_textBox")).Text=="Draft detail");

            Call(form,"SetProfessionMeetingUpdateMode",meetingId);
            form.GetType().GetField("isDraftRecord",Private).SetValue(form,true);
            WithDialogs(delegate { Call(form,"SaveMeeting",false); });
            Assert("Finalizing keeps the same ID and hides Draft",(int)Field(form,"currentMeetingId")==meetingId && !((Button)Field(form,"Draft_button")).Visible && Scalar(connection,"SELECT Record_State FROM profession_meeting WHERE ID="+meetingId)=="Finalized");
            ((TextBox)Field(draft,"place_textBox")).Text="Stale edit";
            draft.GetType().GetField("professionMeeting_IsDirty",Private).SetValue(draft,true);
            WithDialogs(delegate { Call(draft,"SaveMeeting",true); });
            Assert("Stale draft cannot overwrite a finalized meeting",Scalar(connection,"SELECT CONCAT(Record_State,':',Place) FROM profession_meeting WHERE ID="+meetingId)=="Finalized:Synthetic place");
            place.Text="Updated finalized place";
            WithDialogs(delegate { Call(form,"SaveMeeting",false); });
            Assert("Finalized meeting remains editable",Scalar(connection,"SELECT CONCAT(Record_State,':',Place) FROM profession_meeting WHERE ID="+meetingId)=="Finalized:Updated finalized place");
        }
        Assert("Academic and Other counts persist by stable sort identities",Scalar(connection,
            "SELECT GROUP_CONCAT(CONCAT(o.Sort_Order,':',a.Rank_Value) ORDER BY o.Sort_Order) FROM profession_meeting_option_answer a JOIN profession_option o ON o.ID=a.Option_ID WHERE a.Meeting_ID="+meetingId+" AND o.Question_ID=1 AND o.Sort_Order IN(4,5)")=="4:2,5:2");
        Assert("Arabic Other details persist",Scalar(connection,"SELECT Other_Text FROM profession_meeting_option_answer a JOIN profession_option o ON o.ID=a.Option_ID WHERE a.Meeting_ID="+meetingId+" AND o.Question_ID=1 AND o.Sort_Order=5")=="تعلم ذاتي");
        Assert("New specialization saves trimmed and appears in refreshed suggestions",
            Scalar(connection,"SELECT Specialization FROM profession_meeting_equipment WHERE Meeting_ID="+meetingId)==newSpecialization &&
            ((AutoCompleteStringCollection)Call(form,"GetSpecializationSuggestions")).Contains(newSpecialization));
        var loaded=(DataSet)Call(form,"SelectProfessionMeeting",meetingId);
        Call(form,"ClearProfessionMeetingInputs");Call(form,"LoadOptionAnswers",loaded.Tables[2]);
        Assert("New answers reload including visible Other details",academic.Value==2 && other.Value==2 && detail.Text=="تعلم ذاتي" && detail.Visible);
        Assert("Reset and reload keep question four Other visible",audienceDetail.Visible && !audienceOther.Checked);
        var audienceRow=(Control)Field(form,"targetAudience_checkRow10_flowLayoutPanel");
        using(var bitmap=new Bitmap(audienceRow.Width,audienceRow.Height))
        {audienceRow.DrawToBitmap(bitmap,audienceRow.ClientRectangle);bitmap.Save(System.IO.Path.Combine(artifactDirectory,"PM-06-Question4-Other.png"));}
        Assert("Legacy source answer and option IDs are unchanged",Scalar(connection,"SELECT CONCAT((SELECT Value_Text FROM profession_meeting_answer WHERE Meeting_ID=1),':',(SELECT GROUP_CONCAT(ID ORDER BY Sort_Order) FROM profession_option WHERE Question_ID=1 AND Sort_Order<=3))")=="preserve answer:1,2,3");
        Scalar(connection,"DELETE FROM profession_meeting WHERE ID="+meetingId);
        Console.WriteLine("PM06 TOTAL: "+passed);
    }
}
