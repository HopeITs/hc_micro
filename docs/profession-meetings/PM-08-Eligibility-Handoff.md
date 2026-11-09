# PM-08 - Eligible Beneficiary Selection

The attendance table and questions 19-22 share the project lookup. It accepts only projects with a current Funded or Finished state, within the selected professions. An EXISTS predicate avoids duplicate projects from repeated state rows. Both batch and on-demand beneficiary queries apply the same rule and deduplicate results.

Previously saved links can reopen with their stored name and project, even if the project is outside the current lookup. Save checks eligibility before replacing details and permits an ineligible association only if it already exists for the same meeting and question (or attendance list). It rejects new ineligible associations, including stale selections made before a state change.

Debug build and 85 isolated checks passed: six eligibility checks and 79 regressions. See PM-08-TestResults.txt. No schema upgrade, deployment or live database change. PM-07 was committed first as `f6fa65e`; PM-08 is uncommitted.

Next task: PM-09, specialization autocomplete with free text.
