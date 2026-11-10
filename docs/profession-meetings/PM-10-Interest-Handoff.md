# PM-10 - Participation Interest List

Open **M & E > Meeting Participation Interests**, the last item after New Profession Meeting. The screen opens as an application tab. Existing item indexes and shortcuts stay unchanged; the new item follows the existing meeting permission and the M & E section state by name. The read-only view filters finalized records from questions 19-22 by participation category, profession, optional dates, and beneficiary name or project. Results group by persisted Person_ID; same-name people remain separate, and records without a reliable identifier are listed and counted separately. Selecting a beneficiary shows the matching meetings, categories, projects and specializations.

Excel exports the displayed result set with separate beneficiary, source participation and applied filter sheets. Text values are exported as text. No schema change or new data-entry workflow.

Debug build succeeded. 107 isolated checks passed, including finalized-only filtering, grouping, Excel round-trip, native results rendering, unchanged M & E indexes, and permission inheritance. The native screenshot was inspected. No live database changes or deployment.

PM-09 checkpoint: `c7c8f23`. Commit PM-10 before starting PM-11 (general minutes notes).
