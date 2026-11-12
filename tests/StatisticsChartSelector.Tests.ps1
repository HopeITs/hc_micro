param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Windows.Forms.DataVisualization
$app=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
function Field($form,$name){ ,$form.GetType().GetField($name,$flags).GetValue($form) }
$statistics=[Activator]::CreateInstance($app.GetType('MyWorkApplication.Statistics_Form'),[object[]]@($null))
$meeting=[Activator]::CreateInstance($app.GetType('MyWorkApplication.MeetingStatistics_Form'))
try {
    $statistics.ClientSize=New-Object Drawing.Size(1300,650)
    $statistics.PerformLayout()
    $axis=Field $statistics 'X_Axis_comboBox'
    $cities=Field $statistics 'reportingScope'
    $selector=Field $statistics 'comboBox1'
    if([Math]::Abs($selector.Top-$axis.Top) -gt 1 -or [Math]::Abs($selector.Top-$cities.Top) -gt 1){throw 'Statistics dropdowns are not aligned'}
    $question=Field $meeting 'question'
    $selector=Field $meeting 'chartType'
    $chart=Field $meeting 'chart'
    if($question.Top -ne $selector.Top){throw 'Meeting dropdowns are not aligned'}
    $data=New-Object Data.DataTable
    foreach($name in @('الإجابة','العدد','النسبة')){[void]$data.Columns.Add($name)}
    [void]$data.Rows.Add('First','2','40')
    [void]$data.Rows.Add('غير ذلك','3','60')
    [void]$data.Rows.Add('Zero','0','0')
    $draw=$meeting.GetType().GetMethod('DrawChart',$flags)
    $checks=0
    foreach($participation in @($false,$true)){
        $chart.Series.Clear()
        $draw.Invoke($meeting,@($data.PSObject.BaseObject,$participation))
        for($i=0;$i -lt $selector.Items.Count;$i++){
            $selector.SelectedIndex=$i
            $series=$chart.Series[0]
            if($series.ChartType -ne $selector.SelectedItem -or $series.Points.Count -ne 3){throw 'Switching chart type must preserve points'}
            if($series.Points[1].YValues[0] -ne $(if($participation){3}else{60})){throw "Unexpected value $($series.Points[1].YValues[0]) for $($series.ChartType), participation=$participation"}
            if(!$participation -and $series.Points[1].Tag -ne $true){throw 'Switching chart type lost drill-down metadata'}
            if($series.ChartType -eq 'Doughnut'){
                if($series.Points[0].LegendText -ne 'First'){throw 'Doughnut legend must show only the answer'}
                if($series.Points[2].Label -ne ''){throw 'Zero-value doughnut labels must be hidden'}
                if($series.Points[2].GetCustomProperty('PieLabelStyle') -ne 'Disabled'){throw 'Disable the chart renderer fallback to the answer name'}
                if($series.Points[2].LegendText -ne 'Zero'){throw 'Zero-value answers must stay in the legend'}
                if($series.Points[0].Label -ne $(if($participation){'2'}else{(40.0).ToString("0.00'%'")})){throw 'Nonzero doughnut labels must remain visible'}
            } elseif($series.Points[2].Label -eq ''){
                throw 'Other chart types must keep zero labels'
            }
            $stream=New-Object IO.MemoryStream
            try {
                $chart.SaveImage($stream,[System.Windows.Forms.DataVisualization.Charting.ChartImageFormat]::Png)
                if($stream.Length -lt 100){throw 'Chart did not render'}
            } finally {$stream.Dispose()}
            $checks++
        }
    }
    "Passed dropdown alignment and $checks chart render checks."
} finally {$statistics.Dispose();$meeting.Dispose()}
