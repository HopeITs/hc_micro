# PM-05 - Multi-Profession Meetings

Status: implemented and verified locally on profession-meetings-improvements. No production migration, deployment or commit performed.

## Changes

- ProfessionMeetings_Form.Designer.cs uses the existing PresentationControls.CheckBoxComboBox, not runtime-generated visible controls. The popup supports RTL and existing light/dark colors. Per the subsequent user request, the header displays selected profession names rather than a count, with single-line ellipsis when necessary and a full-name tooltip. The popup retains the full names and checkboxes.
- ProfessionMeetings_Form.cs stores stable selected IDs independently of the subcategory filter. Selected careers remain checked and visible across category changes. The existing control's wrappers are explicitly synchronized when rebuilding a same-length list.
- Project and beneficiary lookup queries combine parameterized career IDs; repeated person/project associations are deduplicated. Empty selections produce empty lookup lists without invalid IN clauses.
- Existing participant/attendee rows are not cleared when careers or selector filters change. Saved row projects remain available in those individual cells even when outside the current lookup. Project-state eligibility is still PM-08, not implemented here.
- Canonical links load from profession_meeting_career and save in the same transaction as header/answers. Legacy Career_ID projects to the lowest selected ID; SubCategory_ID is NULL for mixed categories. New-record edit mode is entered only after successful commit.
- Search_Form.cs displays all selected careers/categories on one meeting row. Correlated filters match any associated career without multiplying rows or hiding other selected-career labels.

## Verification

MSBuild Debug succeeded with zero compile errors using a separate output/intermediate directory. Existing unrelated warnings remain, including the missing SonarLint ruleset and legacy unused/deprecated code. git diff --check passed.

Verify-PM05.ps1 runs the PM-04 synthetic migration fixture, starts only the dedicated loopback MySQL server, then compiles PM05-FormTests.cs as x86 to match the app's Prefer32Bit Debug configuration. Tests run inside a WinForms message loop; the final run completed with exit code 0. It does not execute the application's login/main entry point or connect to production. The test harness does not save modified user theme preferences.

All 16 checks passed; see PM-05-TestResults.txt. Coverage: cross-category selection retention; category projection; combined project lookup; dirty tracking; saved participant/project preservation; atomic header/link insertion; rolled-back update preservation; reload; RTL popup size; dark-theme popup colors; one-row meeting display; all career labels; filtering by first and second careers; compiled-form DesignSurface load.

Actual synthetic screenshots were inspected: PM-05-Form.png, PM-05-Careers.png, PM-05-Careers-Dark.png. These verify native rendering of the selected controls, not a full manual Visual Studio Designer session. Earlier harness iterations exposed stale checkbox wrappers and missing normal UI hosting; these were corrected, then the final suite was rebuilt and rerun successfully.

Reproduce after building the app into a separate directory:

```powershell
.\Verify-PM05.ps1 -BuildDirectory 'C:\Users\asus\Documents\Micro Project\PM05-Build'
```

The driver requires the local MySQL executables, the original Damascus dump used by PM-04, the companion PM-04 verifier/upgrade and .NET Framework compiler. It creates only synthetic local data and shuts down the test server. No live fixtures or credentials are used. Full login/menu navigation, final validation, draft workflows, new question options, actual attachments and user acceptance remain later tasks.

## Release and next task

The updated editor and search require the PM-04 upgrade. Do not run them against an unupgraded live database or deploy the branch yet. All verified database writes in this task occurred in the isolated sandbox. Production migration remains separately authorized work, not part of this task.

PM-06 is next: add the question-1 controls and complete load/save/reset mapping for the new options; remove all question-answer/attendance restrictions and attendee-list equality, preserving independent validity and header rules.
