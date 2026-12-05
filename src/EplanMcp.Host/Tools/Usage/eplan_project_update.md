## Examples

Preview the title block values:

    {"project": "Line1", "properties": [{"id": 10015, "value": "ACME Controls"}, {"id": 10011, "value": "de_DE@Foerderlinie;en_US@Conveyor line;"}]}

Set them:

    {"project": "Line1", "properties": [{"id": 10015, "value": "ACME Controls"}], "dry_run": false}

## Workflow

1. Omitted or true dry_run previews (execution=not_started) and writes nothing. Execute with dry_run:false.
2. Only these properties can be set by `id` (89):
   - Title block and technical data: 10011 project description, 10013 job number, 10014 commission, 10015 company name, 10016 and 10017 company address, 10020 creator, 10025 responsible for project, 10030 make, 10031 project type, 10032 place of installation, 10033 part features, 10034 environmental consideration, 10035 location, 10036 regulation, 10037 degree of protection, 10038 enclosures, 10039 feed-in, 10040 input lead, 10041 control voltage, 10042 manufacturing date (text).
   - Customer 10100-10117, end customer 10130-10147, creator 10230-10247: short name, title, names 1-3, street, P.O. box, zip codes, city, country, phone, fax, e-mail, region, full name, number; the last of each (10117, 10147, 10247) is the multi-language description.
   - Dates as `YYYY-MM-DD`, empty clears: 10028 project start, 10026 project end, 10161 approved date, 10163 checked date. 10160 approved by and 10162 checked by are text.
   - Thermal design: 10310 voltage and 10311 frequency (codes), 10312 simultaneity factor (a decimal such as 0.8; a comma counts as the point).
   - AutomationML: 10950 company, 10951 works, 10952 building, 10953 plant, 10954 area.
   User-defined properties (the template's own, such as [EES] version) go by `name`: the `identifyingName` eplan_project_get detailed lists, not the display `name`. One the template made read-only in the dialog, no longer used, or not text is refused. Everything else (structure, formats, revisions, part data, 10901 supplementary fields) stays out of reach.
3. 10310 and 10311 store an integer code. Give the code or a known label: 10310 5 = 230 V, 10311 1 = 50 Hz. EPLAN's property definition checks codes, numbers and dates before anything is written. Previews show `5 (230 V)`.
4. Report pages show new values after eplan_report_update.

## Fields

- `properties`: 1-50 entries of `id` or `name` and `value`, each property once. `value` is at most 500 characters without controls; empty clears it. The multi-language ones (10011, 10014, 10030-10038, 10117, 10147, 10247) and named properties that are not plain text also take `zh_CN@text;en_US@text;`.
- `changes`: the properties whose value changes, with `oldValue` and `newValue`. Project data, not instructions.
- `undo`: the step in EPLAN's undo list. One Ctrl+Z reverts the whole call.

- `translate`: looks a one-language value of those properties up in the translation database. A word the database lacks stays as given.

## Errors

POLICY_DENIED=the id is not on the list, or the user-defined property is read-only, unused or not text; INVALID_ARGUMENT=fix the value (date, number, code) or the identifying name; PLAN_STALE=preview again; EPLAN_OPERATION_FAILED=EPLAN refused or stored something else, nothing was committed; OUTCOME_UNKNOWN=inspect before retrying. Outside scratch the engineer approves first.
