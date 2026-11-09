# PM-09 - Specialization Suggestions

Equipment, attendance and questions 19-22 now suggest saved specializations while editing their specialization cells. Suggestions come from project specializations and prior equipment, attendance and participant rows; there is no new lookup table. Values are trimmed and deduplicated. Suggest mode does not append or replace the operator's text, and unrelated columns reset the reused editor's autocomplete settings.

The form caches suggestions until the next successful save, then reloads them on the next specialization edit. Existing beneficiary autofill and free-text persistence are unchanged. If the suggestion query fails, editing remains available.

Debug build and 95 isolated checks passed, including 10 specialization checks for sources, deduplication, Arabic input, targeted columns, editor reuse and saved-value refresh. Keyboard interaction with the native suggestion popup was not manually exercised. No schema upgrade or live database changes.

PM-08 was committed first as `5a87926`. Commit completed PM-09 before starting PM-10, per the user's checkpoint rule.
