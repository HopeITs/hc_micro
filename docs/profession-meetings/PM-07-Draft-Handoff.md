# PM-07 - Meeting Draft Lifecycle

Implemented and verified locally. PM-06 was committed first as `174e52d`. PM-07 is uncommitted. No production database changes or deployment.

- Draft saves reuse the existing transaction and skip completion checks while retaining authenticated identity and numeric grid validity. Untouched date, profession and attendance fields remain NULL; default challenge labels and empty competition controls do not create answers. Partially entered Other details in questions 1 and 4 can reopen without marking the option selected.
- Save still performs final validation. Finalizing keeps the same meeting ID, hides Draft and allows subsequent finalized edits. The current state is checked under a row lock before replacing details, with the PM-04 database trigger as a second protection against downgrade.
- Meeting search displays draft/finalized status and still allows reopening drafts. Word, interest lists and statistics are not implemented yet; their queries must select finalized meetings only in PM-10, PM-13 and PM-14.
- The existing PM-04 migration is sufficient. No new migration was added.

Debug build and 79 isolated WinForms/MySQL checks passed (9 lifecycle checks plus 70 regression checks). See `PM-07-TestResults.txt`. Verified untouched save/reload, incomplete finalization rejection, same-ID draft updates, unselected text persistence, finalization, stale draft rejection and finalized edits. The native finalized-state screenshot was reviewed. Production login and release acceptance remain outside these checks.

Reproduce with `Verify-PM05.ps1 -BuildDirectory <debug-output> -AdditionalTestSource .\PM06-SurveyTests.cs -ArtifactPrefix PM-07` from this folder. Next task: PM-08, eligible beneficiary lookup filtering.
