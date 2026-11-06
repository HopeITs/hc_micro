# PM-03 - Interest Lists and Answer Statistics

Status: complete. Product-owner decisions recorded. This document specifies behavior; no application implementation or runtime verification is claimed.

## Approved scope

- Interest categories are the four existing questions 19-22: content preparation, beginner vocational training, business-management training, and bazaar/exhibition participation. No new named-course catalog.
- Draft meetings are excluded from interest lists and all statistics.
- Show each beneficiary once in the selected interest results, even if recorded in multiple meetings. Preserve access to the associated meetings and categories; deduplication must not destroy source participation records.
- Statistics filters: date range, profession and question. Interest view retains the category selection and person/project search described in PM-10.
- Count each matching meeting once in combined results even if several selected professions match it. Responses are shared meeting responses, not independent responses attributed to each career.
- Qualitative answers are shown as text without manufactured percentages.
- Provide Excel export for reporting results, alongside the in-application view. Apply the same active filters, finalized-only rule and calculations to both outputs. Include the participant-interest results in the existing PM-10 search-view delivery with filtered Excel export.
- No answers: display an empty state such as No responses, not a fabricated zero-percent distribution. An individual option may legitimately be 0% when other options have responses.

## Calculation contract

### Numeric option answers

For the selected question and finalized matching meetings, sum each option's recorded count. Denominator is the sum of all included option counts for that question, not attendance and not an average of per-meeting percentages.

`option percentage = 100 * aggregated option count / sum of aggregated option counts`

Example: counts 10, 5, 5 produce 50%, 25%, 25%, regardless of attendance.

### Multiple-choice checkbox answers

Use share of selections rather than percentage of respondents or meetings. Each selected option contributes one selection per matching meeting. Sum selections per option and divide by all selections for that question across the matching finalized meetings.

`option percentage = 100 * option selection count / total selection count`

Example: three meetings select A+B, A, and B+C. Counts are A=2, B=2, C=1; total selections=5; percentages are 40%, 40%, 20%. Do not use three meetings as the denominator, which would produce a combined total above 100%.

UI and export must label these as share of selections, not share of beneficiaries. The existing aggregate model cannot establish unique individual respondents for these questions. Display counts and denominator context alongside percentages.

### Precision and zero denominators

Calculate using unrounded aggregate values. Proposed technical display choice: two decimal places and largest-remainder allocation in 0.01 percentage-point units for nonempty complete distributions, so the displayed options sum to exactly 100.00%. Use stable option sort order to break ties. Keep original counts authoritative and never change them to adjust percentages. Example: three equal counts display 33.34%, 33.33%, 33.33%. This is a presentation algorithm, not a new business denominator.

If denominator is zero, show No responses with no percentage chart/distribution; never divide by zero. Do not include absent or unselected options as positive responses. A zero option can display 0.00% when the denominator is positive.

## Beneficiary uniqueness contract

- Prefer persisted Person_ID for identity; repeated participation by that identity results in one beneficiary row, not one row per meeting or project.
- Preserve linked project/category/meeting context without multiplying the beneficiary count.
- Do not merge different people merely because displayed names match. Records lacking a reliable identity must not be silently coalesced by name; PM-10 must inspect actual legacy identity availability and surface unresolved identity limitations before claiming unique-person counts.
- Repeating the same source meeting through a multi-career join must not duplicate selections, numeric counts, names or text answers.

## Worked acceptance examples

| Check | Inputs/action | Expected result |
| --- | --- | --- |
| AC-03-01 | Numeric counts 10, 5, 5 with attendance 8 | 50%, 25%, 25%; attendance does not affect calculation. |
| AC-03-02 | Meeting 1 counts 9,1; meeting 2 counts 1,1 | Aggregated 10,2 gives 83.33%,16.67%, not the average of meeting percentages. |
| AC-03-03 | Checkbox selections A+B; A; B+C | Counts 2,2,1; shares 40%,40%,20%; total 100%. |
| AC-03-04 | Equal positive counts for three options | Stable displayed allocation totals 100.00%; underlying counts unchanged. |
| AC-03-05 | No matching answers, all zero counts, or drafts only | No responses; no division by zero or misleading percentage chart. |
| AC-03-06 | One meeting matches two selected careers | Its answers contribute once in the combined result. |
| AC-03-07 | Same Person_ID appears in three meetings in the selected interest category | One beneficiary result with source context retained. |
| AC-03-08 | Different Person_ID values share a displayed name | Remain separate beneficiaries. |
| AC-03-09 | Export filtered results containing finalized and draft source meetings | Excel matches visible finalized-only counts, shares and unique beneficiaries; filter context is retained. |
| AC-03-10 | Text-only question selected | Display/export source text; do not assign invented numeric percentages. |

These are planned tests, not completed application tests.

## Downstream handoff

- PM-10: four-category interest view, finalized-only queries, beneficiary deduplication and source context, existing search filters, filtered Excel export. Preserve original registration workflow.
- PM-14: approved aggregate formulas, checkbox selection-share denominator, stable bounded rounding, date/profession/question filters, qualitative output, finalized-only queries and Excel export. Avoid duplicate joins.
- PM-15: implement and verify AC-03-01 through AC-03-10 on controlled fixtures, including user review of labels and exported results.
- PM-04: retain answer/option identities and person links so these calculations and deduplication remain possible. Do not invent individual response data.

PM-03 decision task is complete. Next task: PM-04, additive schema and historical-data migration preparation. Production migration and deployment remain outside this approval.
