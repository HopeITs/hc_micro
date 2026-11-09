# PM-06 - Question 1 and Unrestricted Response Totals

Status: implemented and verified locally. Prior work was committed as d94ea3f before this task began. PM-06 changes are not committed yet. Branch: profession-meetings-improvements. No live database migration or application deployment occurred.

## Delivered behavior

- Question 1 has five numeric options: the three original choices, Academic Specialization (sort 4), and Other (sort 5). Per the user's reference image, options are stacked in five rows, with counts on the right, labels beside them and the Other detail textbox to the left of its row. All controls live in the Designer using existing font/theme/spacing patterns.
- Per the latest user request, the question-1 Other textbox is always visible and uses question 7's flow-row arrangement, 360-pixel width, margins and text alignment. Returning Other to zero no longer hides or clears typed text. Academic Specialization has no additional text field. Other details remain required for finalized Save only when its count is positive; input length is limited to the existing 300-character storage capacity.
- The question-4 Other textbox is also always visible, including after unchecking Other and resetting/reloading the form. Unchecking does not erase typed text. Its existing conditional validation and persistence remain: details are required and saved only when Other is selected.
- Load/save/reset paths include both new option counts and Other_Text. Existing option identities are preserved; the already-prepared PM-04 upgrade supplies new lookup records. No additional migration is necessary for PM-06.
- No numeric question's total is compared with attendance. Nonnegative integer values, including zero, are accepted independently of attendance. Existing fixed control limits and database integer capacity remain; no attendance-derived caps were added.
- Grid count validation retains integer/nonnegative checks, without summing or comparing with attendance. This also avoids total-sum overflow. Row-specific reason/period/solution requirements remain unchanged.
- Attendee-list count equality has been removed, including its unused helper. Zero, fewer or more attendee names than header attendance no longer block final Save.
- Explicit existing final-save requirements remain: selected profession, authenticated current identity, meeting place, positive header attendance/invitation counts and header consistency, required checkbox/text/minute answers and conditional details. Draft lifecycle is PM-07, not implemented here.

## Verification evidence

MSBuild Debug: success, zero compile errors. Existing unrelated warnings remain. git diff --check passed. A native screenshot was inspected: PM-06-Form.png shows both new choices and Arabic Other details without overlapping the next question.

The isolated compiled WinForms/MySQL suite passed 54 PM-06 checks plus 16 PM-05 regression checks (70 feature checks total), including vertical placement, right-aligned counts, separation from the following question, question-7-matching Other field styling, always-visible question-1/question-4 fields, typed-text preservation and conditional validation. The runner also repeats the separate PM-04 migration rehearsal. See PM-06-TestResults.txt.

PM-06 coverage: Other/Academic visibility; all eight numeric question groups with totals below/above attendance and zero; both numeric grid questions below/above attendance; negative/fractional grid rejection; empty and over-attendance attendee lists accepted by full final validation; conditional Other details, place, text and header-attendance requirements still enforced; real synthetic survey/minutes persistence; stable option identities; Arabic detail round-trip; preservation of the historical fixture answer. Modal validation dialogs are observed and closed only within the isolated test process.

Tests run on a dedicated loopback MySQL 8.4.3 instance with synthetic entities and the migrated exported baseline. They do not connect to application databases or use production credentials. The generated PM-06 fixture meeting is deleted from that synthetic database after round-trip assertions; other source fixtures remain intact. The server is shut down after the suite.

## Reproduction

After building the Debug application to an isolated output folder, run from this documentation folder:

```powershell
.\Verify-PM05.ps1 -BuildDirectory 'C:\Users\asus\Documents\Micro Project\PM05-Build' -AdditionalTestSource '.\PM06-SurveyTests.cs' -ArtifactPrefix 'PM-06'
```

PM05-FormTests.cs and Verify-PM05.ps1 now accept optional extra compiled tests and artifact prefixes, preserving the base PM-05 workflow. PM06-SurveyTests.cs contains the additional cases. The harness uses a normal WinForms message loop and x86 compilation matching the app's Debug preference. Compiled DesignSurface loading is covered by the regression suite; an interactive Visual Studio Designer session and full login/menu acceptance remain separate checks.

## Next task and release gate

PM-07 is next: Save/Draft actions, completely optional draft input, irreversible finalization, finalized edits, dirty-state handling, and state-aware query/export behavior. Keep untouched draft values distinguishable from actual recorded zeros where meaningful; permissive numeric validation here is not permission to manufacture answers for empty drafts.

The updated application still requires the PM-04 upgrade before use against an actual branch database. Do not deploy or migrate live data under this task. Other governorate schemas, MariaDB, real FTP transfers and full user acceptance remain outside this local verification.
