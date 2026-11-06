# PM-02 - Draft Lifecycle and Multi-Profession Rules

Status: complete. D-01 through D-06 were explicitly approved by the product owner. PM-01 is complete following explicit approval to transfer real server-transfer checks to PM-12. No application changes are part of PM-02.

## Confirmed requirements

- One meeting may have several professions and retains one shared survey and set of minutes.
- Question 1 gains Academic Specialization and Other; only Other exposes a free-text field.
- Separate Save and Draft actions; incomplete answers may be saved as draft.
- Finalized records remain editable; drafts are excluded from statistics and Word output.
- Question answer totals may be below or above attendance without an attendance-derived restriction.
- Specialization supports previous-value suggestions and new free text.
- New beneficiary selections are limited to projects currently Funded or Finished.
- General minutes notes are one field; Word/PDF attachments reuse current storage routing.

## Approved decisions

| ID | Question | Approved rule |
| --- | --- | --- |
| D-01 | May draft omit profession, location and attendance counts? | Nothing entered by the operator is mandatory for a draft. Allow an untouched form to be saved as draft. Generate record identity and audit metadata internally; do not require user entry of those values or fabricate survey responses. |
| D-02 | May Draft convert a finalized record back to draft? | No. Finalized records remain editable through Save but can never return to draft. Hide Draft when editing a finalized record and enforce the same rule in persistence. |
| D-03 | May selected professions span multiple subcategories? | Yes; treat subcategory as a selector filter, not a single authoritative category for all chosen careers. |
| D-04 | What completeness rules apply to Save? | Preserve existing required header, answer/detail and minute validations, except question answer-total constraints and the attendee-list equality rule removed by D-05. Save requires at least one profession instead of exactly one. |
| D-05 | Must the minutes attendee-list count equal the header attendance count? | No. Remove this restriction entirely; fewer or more names than the header attendance count are allowed. Preserve independent validity checks, not attendance-derived limits. |
| D-06 | What happens to saved beneficiaries whose projects later become ineligible, and old records without a state? | Keep saved entries visible, prevent new ineligible selections, and never silently delete history. Migrate existing meetings as finalized. |

## State transitions

| Current state | Action | Result | Validation |
| --- | --- | --- | --- |
| New | Draft | Persist draft, including an untouched form | No mandatory user-entered fields or completeness checks; retain technical data integrity. |
| Draft | Draft | Update same draft | Same permissive policy; do not create duplicate records. |
| New | Save | Persist finalized record | Existing completion rules with D-04/D-05 exceptions. |
| Draft | Save | Finalize same record | Existing completion rules with D-04/D-05 exceptions. |
| Finalized | Save | Update finalized record | Same final-save rules; finalized state is preserved. |
| Finalized | Draft | Reject; keep finalized | Button hidden; persistence also rejects stale or indirect attempts. |

Drafts are excluded from statistics and cannot generate Word output. These exclusions must be enforced in query/export logic, not only in visible controls. Interest-list draft behavior belongs to PM-03 and is not inferred here.

## Validation and compatibility contract

- No profession, location, count, response, participant or minute content is mandatory for Draft. Do not turn missing responses into invented zero answers just to satisfy final-save validation. Review numeric-control defaults and missing/zero storage explicitly in PM-04/PM-07.
- Technical requirements still apply: authenticated identity, valid record ownership, well-formed persisted values and referential integrity. Invalid technical state is not permission to fabricate IDs or save corrupt data.
- Save retains required header/answer/detail/minute checks. Existing invited/attendance header consistency remains; removing question totals does not authorize removing unrelated header rules.
- No question answer total is compared with attendance. The attendee-row count is also not compared with attendance. Nonnegative numeric validity and schema-supported ranges remain.
- Selected professions may cross subcategories. Switching a selector filter must not remove selected careers or participant rows. A single legacy SubCategory_ID must not silently misrepresent a multi-category meeting; PM-04 must choose a compatible storage treatment consistent with this rule.
- Old meetings migrate as finalized. Existing saved beneficiary entries remain visible and preserved even if current project status becomes ineligible. Prevent new ineligible choices; never silently delete historical entries during edit/save.

## Acceptance checks for downstream implementation

1. Save an untouched form as draft and reopen it without any required-field warning or invented responses.
2. Finalize a valid draft using the same record ID; reopen it, observe no Draft action, and confirm an indirect downgrade attempt cannot alter the finalized state.
3. Edit a finalized record and save it without changing its state.
4. Select careers from different subcategories, change selector filters and reopen the meeting; all selections and shared answers remain intact.
5. Finalize valid responses and attendee lists with counts below or above attendance; neither mismatch blocks saving. Unrelated required fields still block finalization when missing.
6. Open a migrated old meeting as finalized; retain previously saved ineligible beneficiaries on edit/save while preventing new ineligible selections.

These are planned acceptance checks, not tests already run. Concurrency review in PM-07 must also prevent a stale draft save from downgrading a record finalized elsewhere.

## Downstream contract

PM-04 consumes approved draft minimum fields, historical state and multi-category ownership. PM-05 consumes multi-profession behavior. PM-06 consumes exact validation scope. PM-07 consumes lifecycle transitions. PM-08 consumes historical eligibility treatment. PM-03 reporting decisions remain separate.

Acceptance: D-01 through D-06 have explicit approved answers and the state/validation matrix is recorded. PM-02 planning deliverable is complete; implementation and runtime verification remain downstream tasks. Next task: PM-03, interest-list and reporting decisions.
