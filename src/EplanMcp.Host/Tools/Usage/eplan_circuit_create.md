## Examples

Preview a 24 V / 0 V distribution strip fed from XD1:1a and XD1:5a with five consumers each (changes nothing):

    {"project": "Line1", "page": "=GAB+UC1/2", "kind": "potential_distribution", "start_column": 1,
     "distribution": {"strip": "-XD2", "strip_text": "24 V DC", "part": "PXC.3031254",
       "upper": {"source": "XD1:1a", "outputs": 5}, "lower": {"source": "XD1:5a", "outputs": 5},
       "text": {"en_US": "Distribution 24 V DC"}}}

Draw it: the same call with "dry_run": false.

## Workflow

1. Create an empty Circuit page with eplan_page_create, or pick free columns with start_column: the block refuses when anything lies where it draws, and lists those objects.
2. Look up the terminal part with eplan_part_search, or let a plugin give style.distribution_terminal.part. A block never draws a device without its part.
3. source is the incoming point's name, the same as the outgoing point that feeds the row; outputs is how many consumers the row feeds (1-35; one terminal per column, so at most 9 terminals from column 1).
4. Preview, check changes, then call again with dry_run false. One Ctrl+Z takes the whole block back.
5. outputs lists the outgoing points (XD2:1a, XD2:1b, ...): feed each consumer with an incoming point of that name.

## Fields

- Layout from drawing-rules section 3: terminal 1 X4_B_1, others X4_B_2, upper row 264 (variant 0) above the lower row 84 (variant 6); plugins may change them (style.distribution.*, style.distribution_terminal.*). style.distribution_terminal.spare_per_group adds spare terminals.
- Strip text and incoming points in start_column, fed from the left (corner, BP variant 4); then one terminal per column, labels vertical. An autoconnect break sits at every facing pin before the one generation; a line between the rows afterwards takes the block back.
- motors: motor_feeder returns CAPABILITY_MISSING until its symbol facts are verified on EPLAN (ADR-0071).
- review (after drawing): counts per severity and the first issues of one eplan_page_review; it never undoes the block.

## Errors

INVALID_ARGUMENT lists every problem at once (missing parts, taken strip, columns beyond 10, objects in the way). PLAN_STALE: preview again. rolled_back: nothing remains.
