# PM-04 - Additive Database Upgrade

Status: implemented and verified on dedicated loopback MySQL 8.4.3 with synthetic data. No live migration, application code change, FTP operation or deployment was performed. Branch: profession-meetings-improvements.

## Inputs and scope

Rules: PM-02-Product-Decisions.md and PM-03-Reporting-Decisions.md. Baseline: PM-01-Implementation-Baseline.md and the Damascus export from 2026-11-02. The online baseline was inspected read-only in PM-01. Other branch databases and MariaDB are not verified by this rehearsal.

Files: PM04-Upgrade.sql is the upgrade; Verify-PM04.ps1 reproduces isolated tests; PM-04-Verification-Results.json records results. The old ProfessionMeetings_Schema.sql is not an upgrade and must not be applied in place of this script.

## Database contract

| Change | Consumer and meaning |
| --- | --- |
| profession_meeting.Record_State | ENUM Draft/Finalized; old rows and legacy insert defaults are Finalized. New draft writes must explicitly set Draft. |
| Nullable Career_ID, MeetingDate and header counts | Permit untouched drafts. Missing data may remain NULL; audit identity and Created_At are still technical requirements. Existing values remain unchanged. |
| profession_meeting_career | Authoritative set of selected careers, unique Meeting_ID/Career_ID; reverse index for career filters; meeting delete cascades links. |
| Minutes_Notes | Nullable general minutes text, independent of the five section notes. |
| profession_meeting_attachment | Meeting-owned original name, unique ASCII server name, doc/docx/pdf extension, uploader and timestamp. No file bytes or credentials in the database. |
| New question-1 options | Sort 4: Academic Specialization, no details; sort 5: Other, details required by final-save UI. Existing option IDs and sort orders remain intact. |
| State triggers | Reject invalid states and any Finalized-to-Draft update, including indirect or stale attempts. Application validation still owns final-save completeness. |
| profession_meeting_migration | Records completion of the one-time legacy career backfill and option data step. Reruns must also finish trigger installation; the marker alone is not release evidence. |

Question option Arabic labels are stored in the SQL script as Unicode; run with utf8mb4 client encoding. Existing table collations are not converted. Season_Count and existing answer/participant/minute data are untouched. The script does not add unrelated fields merely to match a drifting repository CREATE script.

## Multi-career and draft handoff

PM-05 must load/save the junction as the authoritative career collection in the same application transaction as the header and answers. Maintain legacy Career_ID as a deterministic compatibility projection (lowest selected career ID; NULL for none), never as a second independent selection source. Set legacy SubCategory_ID only when all selected careers have the same subcategory; otherwise set it NULL. Selector filtering must not erase cross-category selections. The junction is not a per-career copy of answers.

PM-07 must distinguish unanswered from explicit zero where meaningful: an untouched draft must not manufacture answer rows or rank values. The schema allows missing header values and existing nullable answer fields. Keep default control values from silently becoming reported responses without user input. Audit identity/time are populated internally. Save/Draft must use the current persisted state to enforce the approved lifecycle; the database trigger is defense in depth, not a replacement for a clear UI response.

PM-12 writes attachment metadata only after the approved transfer outcome; retain stable names across retries. Meeting answer replacement must not delete attachment metadata. Database cascade deletes metadata only, not files; physical file cleanup/retention is not implemented or implicitly authorized here. Real local/online upload/download checks remain assigned to PM-12.

## Preflight and retry behavior

The SQL requires an explicitly selected database plus a matching session confirmation variable. It checks core baseline tables, Season_Count, incompatible required audit/List_Type variants, existing state/new-table shapes, question-1 existence and conflicting option identities. It raises an error rather than silently overwrite conflicting options. This is a targeted baseline preflight, not a general schema-repair utility. Review actual target DDL and permissions before any eventual rollout.

DDL implicitly commits in MySQL. Failed DDL can leave partial additive changes, so the upgrade is designed for controlled reruns after diagnosing the failure, not a claim of all-or-nothing DDL rollback. Data backfill/seeds/version insertion run transactionally. Legacy career backfill runs once: rerunning after later edits must not resurrect removed career links or convert drafts to finalized records. New tables and seeds are not duplicated on rerun. Only migration-owned procedures/triggers are replaced.

## Reproduce locally

Prerequisites: PowerShell 7, MySQL 8.4 executables, the original Damascus export, and permission to run a dedicated local process. Do not supply a live MySQL data directory. Example from this folder:

```powershell
.\Verify-PM04.ps1 -MysqlBin 'C:\laragon\bin\mysql\mysql-8.4.3-winx64\bin' -Dump 'C:\Users\asus\Downloads\hcsyria_micro_d (2).sql'
```

The runner refuses an occupied test port, initializes a separate temporary data directory when needed, binds only to 127.0.0.1:33364, uses no application credentials, builds the exported profession-table schema with synthetic parent entities, seeds synthetic old-format meetings and shuts down its own server in finally. No tables or databases are dropped. Synthetic databases are retained for inspection in the sandbox; no production/personal records are imported. Do not run another test server against the same sandbox directory concurrently.

## Verification and recovery

The recorded checks cover target confirmation, conflicting seeds before table upgrade, old state/backfill, preservation of answer/option/participant/minute/season values, unchanged old option IDs, empty drafts, cross-category links and uniqueness, irreversible finalization, invalid state rejection without strict mode, attachment ownership/uniqueness, rerun preservation, no resurrection of removed legacy links, unknown-career rejection, cascade ownership, and baseline backup restoration.

The recovery rehearsal takes an actual mysqldump of the synthetic old database and restores it to a separate synthetic database, verifying old values and absence of new state fields. It does not prove production backup availability or justify overwriting post-release data.

Future release gate: verified target backup and restoration capability; meeting writes stopped across all clients; review target schema, triggers and privileges; apply upgrade and deploy compatible application together only when PM-05/PM-07 and later acceptance are ready. Old clients do not understand nullable draft fields or canonical multi-career links and must not keep writing. After rollout, compare pre/post counts and values and verify both triggers, seeds and junction links, not only the migration marker.

If recovery is necessary before reopening writes, restore the verified backup together with the matching old application under operator control. After new writes exist, stop and plan reconciliation; do not drop the new tables/columns or restore an old backup silently. No destructive rollback script is supplied.

PM-04 acceptance is limited to migration preparation and isolated database verification. Form behavior, Designer/build checks, real server transfers and end-user statistics remain downstream. Next task: PM-05, multi-profession UI and persistence integration.
