# PM-01 - Profession Meetings Implementation Baseline

## Status and scope

PM-01 is complete under the user-approved scope adjustment: actual attachment-server upload/download and failure-path verification moves to PM-12. Source review, exported-schema comparison, live read-only database inspection and five isolated attachment-routing tests completed on 2026-11-05. Real server transfers remain untested, not implicitly passed. No application behavior, database records or server files were changed. No application build or WinForms runtime tests were run.

Repository: `C:/Users/asus/Desktop/microproject/microproject`

Branch created: `profession-meetings-improvements`. Repository was clean before branch creation.

Application: `MyWorkApplication`, C# WinForms targeting .NET Framework 4.8. Preserve Designer-visible controls, existing theme handling, Arabic RTL, and unrelated loan/payment workflows.

## Verified implementation map

Paths below are relative to the repository root.

| Boundary | Evidence | Required delta |
| --- | --- | --- |
| Navigation | `MyWorkApplication/MainForm.cs:728`, `professionMeetingsToolStripMenuItem_Click` | Reuse existing meeting entry; add new interest/report entry points consistently after specifications are settled. |
| Profession lookup | `MyWorkApplication/ProfessionMeetings_Form.cs:562`, `BindCareerComboBox`; single `professionCareer_comboBox` | Replace single selection with multiple careers and update every save/load/filter consumer. |
| Project lookup | `MyWorkApplication/ProfessionMeetings_Form.cs:636`, `GetProjectsByProfession` | Current query filters only `MP.Career_ID`; add current-state eligibility and union selected careers without duplicate projects. |
| Save | `MyWorkApplication/ProfessionMeetings_Form.cs:1708`, `Save_button_Click` | Retain transactional writes and dirty-grid commit handling; add draft/finalized policy. |
| Meeting load | `MyWorkApplication/ProfessionMeetings_Form.cs:2036` | Current record loads one Career_ID; restore multiple careers and state. |
| Validation | `MyWorkApplication/ProfessionMeetings_Form.cs:2419`, `ValidateBeforeSave` | Split minimal draft validation from finalized validation; remove answer-total/attendance restrictions. |
| Header counts | `MyWorkApplication/ProfessionMeetings_Form.cs:2635`, `ValidateMeetingCounts` | Currently requires positive invited/attendance counts and derives absence. Decide draft behavior separately; do not remove header rules by accident. |
| Grid answer counts | `MyWorkApplication/ProfessionMeetings_Form.cs:2743`, `ValidateQuestionGridTotal` | Separate numeric validity from attendance equality; removing the method wholesale could remove useful numeric checks. |
| Attendee count | `MyWorkApplication/ProfessionMeetings_Form.cs:2775`, `ValidateAttendeeRowsTotal` | Current attendee-list count must equal attendance. Clarify whether the request to remove question constraints also changes this minutes/header consistency rule. |
| Numeric answer counts | `MyWorkApplication/ProfessionMeetings_Form.cs:2805`, `ValidateQuestionTotal` | Remove attendance equality across all callers. Audit Designer numeric maxima separately against schema capacity. |
| Header persistence | `MyWorkApplication/ProfessionMeetings_Form.cs:2844`, `InsertProfessionMeeting`; `:2879`, update method | Add state and multi-career persistence without duplicating authoritative relationships. |
| Replace-on-save details | `MyWorkApplication/ProfessionMeetings_Form.cs:2912`, `DeleteProfessionMeetingDetails` | Answer, attendee, participant and minute rows are deleted/recreated during updates. Keep new attachment metadata outside that deletion set. |
| Survey persistence | `MyWorkApplication/ProfessionMeetings_Form.cs:2933`, `SaveSurveyAnswers` | Question 1 currently maps three numeric options by sort order. Extend load/save/reset/validation mappings together. |
| Interest participants | `MyWorkApplication/ProfessionMeetings_Form.cs:3192`, `SaveParticipantRows` | Existing person/project/name/speciality data supports the new query view without a second registration workflow. |
| Minutes | `MyWorkApplication/ProfessionMeetings_Form.cs:2976`, `SaveMeetingMinutes`; `:3265`, `SaveMinuteText` | Existing five section notes; add separate general notes without overwriting sections. |
| Theme and Designer | `MyWorkApplication/ProfessionMeetings_Form.Designer.cs`; MainForm theme dispatch at `:206` and `:269` | Keep new controls in Designer and include light/dark theme and dirty-state handling. |

Line numbers describe the reviewed source and can shift after edits.

## Schema baseline and migration risks

Reviewed `MyWorkApplication/ProfessionMeetings_Schema.sql`, the Damascus export `hcsyria_micro_d (2).sql` generated 2026-11-02, and the configured online Damascus database using read-only metadata queries on 2026-11-05. No beneficiary details were retrieved. Local database access was unavailable. Findings are specific to Damascus, not proof that all branch databases match.

- `profession_meeting` has required single `Career_ID`, optional `SubCategory_ID`, date, place, counts, registrar/audit fields and `ChurchFunders_Note`. No explicit draft state is defined in this file.
- `Created_By_UserID` is NOT NULL with no default in the SQL file, but is absent from the export and the inspected online schema. The current insert matches that aspect of the deployed schema. This is confirmed schema-file drift, not evidence that the deployed insert currently fails. Reconcile future migration and audit fields explicitly rather than applying the repository CREATE script as a migration.
- Existing tables already cover options, numeric/text answers, competition, seasons, brands, equipment, challenges, attendees, participants and minutes. Reuse them.
- `profession_meeting_participant` supports `Question_ID`, person/project identifiers, name, speciality, notes and ordering. Questions 19-22 represent four distinct participation interests, not a named-course catalog.
- `profession_meeting_minute` has unique `(Meeting_ID, Section_ID)`, plain notes and optional `Rtf_Content`. General minutes notes should not reuse a survey section identity without a deliberate contract.
- Proposed additive schema: career junction with unique meeting/career pairs; explicit draft state; general notes; meeting attachment metadata; two additional question-1 options. Exact migration follows PM-02 and actual-schema comparison.
- Backfill old career links once, preserving existing answers and identities. Treat historical state defaults as a product decision, not an inferred database fact. Do not drop legacy columns until compatibility is understood.
- Both the export and online database have zero meeting, participant and minute records. Historical record review is therefore not applicable to this observed baseline. Migration rehearsal still needs synthetic old-format fixtures; if another branch database contains historical meetings, inspect its schema and data separately before rollout.

### Confirmed column differences

All 14 profession tables were inventoried. Live column names matched the export inventory inspected here; this does not claim identical server settings, all defaults, or data across environments.

| Table | Repository-only columns | Export-only columns |
| --- | --- | --- |
| profession_meeting | Created_By_UserID, ChurchFunders_Note | None |
| profession_meeting_answer | Rtf_Content | None |
| profession_meeting_minute | Rtf_Content | None |
| profession_meeting_participant | List_Type | None |
| profession_meeting_season | None | Season_Count |

The form reads Season_Count, so preserve it. Participant save uses Question_ID, not List_Type. Do not blindly recreate tables from the SQL file. The observed schema uses utf8mb3; new feature work should not silently convert unrelated tables or change collation.

Live indexes and foreign-key metadata were inspected: unique answer keys `(Meeting_ID, Question_ID)`, option-answer keys `(Meeting_ID, Option_ID)`, minute keys `(Meeting_ID, Section_ID)` and option keys `(Question_ID, Sort_Order)` and `(Question_ID, Text_Ar)` exist. Child meeting relationships cascade on delete. New junction and attachment constraints must respect these ownership boundaries.

Live question 1 has option IDs 1, 2 and 3 with sort orders 1, 2 and 3, all non-Other. Preserve these identities. Resolve added options by question identity and stable sort/label contracts; never renumber existing options.

## Existing attachment contract

Evidence: `MyWorkApplication/Attachments_Form.cs:500` permission check, `:570` Save_Attachments; `MyWorkApplication/Classes/Document.cs:24` SaveDocument and related existence/download helpers.

- Current caller generates a server filename, checks both locations for collision, uploads, then stores image metadata only after a true upload result.
- SaveDocument uploads to the local server only when `Settings.Default.Online` is false, then uploads to the online server in either mode. It is not an offline queue or background synchronization mechanism.
- SaveDocument catches exceptions and returns false. Local upload can succeed before online upload fails; the caller cannot infer per-server success from the boolean alone. New meeting UI must not report complete success after false or silently create duplicate retries.
- Reuse the document transfer layer and configured roots/credentials. New metadata must link to Meeting_ID rather than misuse project image records. Preserve original filenames separately and use collision-safe server filenames.
- Existing upload/download permission switch explicitly allows roles 1, 8, 3, 7 and 2 and denies 4 and 9; other values fall through. Do not copy that fall-through as a newly approved policy. Confirm mapping for meeting attachments and enforce it in handlers.
- Limit the new feature to Word/PDF files as requested. Existing attachment UI includes image-specific preview/download code; reuse transport, not image-only assumptions.
- Five isolated tests passed against the unchanged production SaveDocument method with recording transfer stubs: online-only success; local-then-online success; online failure; local failure stopping online upload; local success followed by online failure. These verify routing, call order and boolean outcomes, not actual network transfers.
- Server connectivity and real upload/download remain unverified. No designated test storage was found in the reviewed configuration; the visible roots are application storage, not proof of an isolated test environment. Do not probe production with writes merely to mark this task complete.

### Integration contract for PM-12

Use persisted Meeting_ID as metadata owner. Keep transport in the existing Document/FtpConnector boundary; keep meeting metadata out of project-image tables and the answer replacement loop. Use configured roots and credentials without copying secrets to reports or new source files. Preserve local-then-online versus online-only routing. Treat false as unsuccessful overall, explain that a local copy may exist, and retry with a stable unique stored name rather than create duplicates. Do not use GetImageByName for Word/PDF download: that helper is image-specific; use the general CopyToLocal path with the correct source root. Confirm attachment role policy rather than treating unhandled roles as allowed.

## Word generation baseline

`MyWorkApplication/MyWorkApplication.csproj` references Open XML 2.7.2 and Word Interop 15. `MyWorkApplication/CheckList_Form.cs:1756` opens a DOCX template through Word Interop and performs mail merge; `MyWorkApplication/DocPrint` contains existing checklist templates.

Existing Word export conventions therefore exist, but they do not prove compatibility with the supplied profession templates. Inspect both original templates before choosing the smallest compatible exporter; do not copy unrelated temporary spreadsheet or file-renaming behavior blindly. Word/COM availability and template pagination remain unverified. Deliver Word only, with no draft export, as requested.

## Decisions required before downstream work

PM-02: draft minimum header fields; finalized-to-draft transition; cross-subcategory career selection; remaining final-save completeness checks; historical eligibility handling; attendee-list equality scope; historical meeting default state.

PM-03: four interest categories versus named courses; draft inclusion and repeat-person display in interest results; percentage denominator and aggregation; checkbox/qualitative treatment; zero responses; filters and output format; shared responses when filtering multi-career meetings.

## Migration handoff for PM-04

After PM-02 decisions, create a reviewed upgrade against the observed deployed baseline rather than run CREATE TABLE IF NOT EXISTS and assume it upgrades tables. Preflight required columns/indexes; fail clearly for incompatible variants. Add state, career links, notes and attachment metadata without destructive replacement. Backfill career links transactionally where supported, leaving old identities intact. Account for MySQL DDL implicit commits: a transaction alone is not rollback protection for ALTER TABLE. Rehearse on a separate database with synthetic single-career meetings, option counts, participant links, seasons and minutes; verify before/after data, retry behavior and application compatibility. Keep a backup/restore route; no production migration was performed or authorized here.

## Verification evidence and remaining gate

`Verify-PM01.ps1` reproduces the offline 14-table inventory and five isolated SaveDocument tests. The bounded SQL inventory is not a general SQL parser or full constraint comparator. Export SHA-256: `564477781A876066220903771559C1E3CF8C9BF697CDD540B53F4B50BA7BE3C0`. Its generated JSON evidence contains no credentials or beneficiary details. Live checks were run separately as read-only metadata/aggregate queries, ending with ROLLBACK; the offline script does not reconnect to servers.

- Completed: source map; validation inventory; deployed/export schema comparison; creator-field discrepancy resolution; indexes/relationships and option identities; migration approach; attachment integration contract; five routing/failure tests.
- Not applicable on observed Damascus data: historical meeting samples, because all three inspected entity counts are zero.
- Transferred to PM-12 with explicit user approval: obtain an authorized isolated local/online storage location and test identity/role policy, then verify actual upload/download and failure paths. Mock tests do not satisfy that PM-12 acceptance gate; PM-15 consumes its evidence.
- PM-01 is complete following this scope adjustment. This closes the baseline task only, not attachment integration or release acceptance.

Next independent work: PM-02 and PM-03 product decisions. Do not implement downstream policies by silently choosing unanswered business rules. No production deployment, live migration or commit was authorized by this baseline task.
