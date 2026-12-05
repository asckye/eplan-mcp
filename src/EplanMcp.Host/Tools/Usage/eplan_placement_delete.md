## Examples

To delete a device symbol and an interruption point, read `eplan_page_get` with `include_drawings:true` and replace both placeholders below with their returned locators. Shape example (native execution pending):

    {"project":"Line1","page":"=F+A1&EFS1/1","items":[{"project":"Line1","page":"=F+A1&EFS1/1","type":17,"oid":1,"digest":"0000000000000000000000000000000000000000000000000000000000000000"},{"project":"Line1","page":"=F+A1&EFS1/1","type":17,"oid":2,"digest":"0000000000000000000000000000000000000000000000000000000000000000"}]}

For unplaced functions, copy full tags from `eplan_device_get` or `eplan_device_list`. Preview with:

    {"project":"Line1","unplaced":["+A1-XD83"]}

To delete one of several unplaced functions of a device that also has placed ones, select it by exact name, pins and, for identical duplicates, the oid from a preview:

    {"project":"Line1","unplaced_functions":[{"tag":"=K3+B2-8PH1","pins":["X1","P1"],"oid":4711}]}

## Workflow

Use 1–100 distinct locators for Function, Terminal, BusTerminal (network ports on single-line and overview pages), TerminalStrip (terminal strip definitions; deleting a placed one leaves it unplaced, so the strip, its text and parts stay), InterruptionPoint, BoxedDevice, LocationBox, PLC, Cable or SymbolReference (SPECIAL corners and T-nodes), PotentialDefinition (potential points and potential definition points), ConnectionDefinitionPoint, or for Line, Arc, PolyLine, Spline, Rectangle, Text, PathText, Image, MacroBox, Block, HyperLink, QRCode, DimensionItem, DimensionCircle or PlaceHolder. Device connection points (DCP) read as Function. Grouped objects are supported. Deleting a Block (such as a macro's picture) removes it with all its members. Connections, property text and objects with a block parent are refused. Deleting a function also removes its property text. Deleting a device's last placed function deletes the device and its part references. Deleting a cable definition line also removes the connection definition points EPLAN placed on the wires. Removing a macro box keeps its referenced objects. One Ctrl+Z restores a page deletion.

## Fields

`dry_run` omitted/true previews without approval or writes; false executes with approval and backup. `project` and `page` select the target. `items` contains locators; the response lists approved type/oid pairs. The preview names each function and its kind. `fingerprint` binds the plan, `backup` identifies the backup, and `warning` reports any committed cleanup issue. `execution` is `not_started` or `committed`. After function deletion, `hint` says to call `eplan_connection_generate` for the page so connections follow the removed symbols.

Optional `alsoRemoved` lists these points by type, oid, kind and name (nullable). `changed` lists up to 20 other roots with those fields and change ("changed" or "added"). Changes to children count against their root. `warning` gives the count and `changedTotal` gives the total when over 20.

Use `unplaced` for 1–20 distinct full tags and omit `page` and `items`. Exact-name matches must all be unplaced. Use `unplaced_functions` instead for 1–20 single functions `{tag, pins?, oid?}`: each must match exactly one unplaced function, the device may have placed functions, and every other function read under those names must stay unchanged. Without oid, identical duplicates are refused and the error lists each candidate oid with its category and pins. Submit a tag and a tag beginning with its name plus `:` in separate calls. The result lists the target name, type, oid and category. `dependents` counts functions whose names start with a requested tag plus `:`. Execution checks that these functions are unchanged.

## Errors

`PLAN_STALE` means a locator or page changed: read fresh locators. `INVALID_ARGUMENT` identifies an unsupported target or conflicting parameters. For a placed tag, use locators from its page. A missing exact tag returns `DEVICE_NOT_FOUND`. A remaining target or missing unrelated root triggers undo. The error reports rolled_back, or OUTCOME_UNKNOWN when the undo cannot be verified. A committed result must not be replayed. After OUTCOME_UNKNOWN inspect the page before any new write. Native execution is pending live verification.
