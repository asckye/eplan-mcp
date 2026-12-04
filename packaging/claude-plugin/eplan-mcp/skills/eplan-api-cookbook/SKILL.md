---
name: eplan-api-cookbook
description: Use when an EplanMcp call behaves unexpectedly, before relying on an EPLAN 2026 API behaviour, or when the engineer asks why EPLAN did something (interruption points, T nodes, autoconnect, PLC, parts, cables, deletes). 触发词：EPLAN API 避坑、为什么 EPLAN 这样、中断点配错、T 节点、自动连线短路、删页重画、调用没效果。
---

# EPLAN 2026 pitfalls, verified

> 中文：只收仓库里实测过的 EPLAN 2026 行为，每条带 A/R 编号；查不到的就说不知道，不猜。

Answer in the engineer's language. Every item below is a measured fact from the repository's
[API notes](https://github.com/asckye/eplan-mcp/blob/main/docs/eplan/api-notes.md) (A-numbers, EPLAN 2026.0.3) or
[data relationships](https://github.com/asckye/eplan-mcp/blob/main/docs/eplan/data-relationships.md) (R-numbers). Quote the number when you rely on one.

**Rule:** if a behaviour is not in the notes, it is unknown. Say so, look it up with `eplan_api_search` / `eplan_api_get`, and test it only on a scratch project with `eplan_api_try` when the engineer has enabled it. Never present a guess as EPLAN behaviour.

## Interruption points and connections

- Interruption point names are project-wide and stored without structure in EES projects: `=GAC-L1` is stored as `-L1` and pairs with the busbar L1 (A122).
- Same-named points pair two by two in page order; a third point with the same name has no partner and an empty cross-reference (A122).
- Both connection points of `SPECIAL/BP` sit at the same place, so autoconnect runs through it; `SPECIAL/ACBP` (`autoconnect_break`, with `generate: false`) stops it (A125).
- Autoconnect ignores potentials: two aligned open pins of different potentials are joined, which is a short circuit (A122).
- Arrow direction follows the current: variants 4–7 incoming, 0–3 outgoing; omitting `symbol_variant` picks a default by wire direction (A115, A122).
- An interruption point can be renamed in place with `eplan_placement_edit` `rename`; names may contain a colon; regenerate the page's connections afterwards (A166).
- T nodes wire source → target 1 → target 2; with nothing on the target 1 side no connection is made, and the existing one is lost (A148). Without `t_node.variant` the old default was the dot variant 8; give the directed variant read back from a reference page (A116).
- Changes to connection definition points reach the connections only at the next `eplan_connection_generate` (A102). Wire colours from potentials appear after a rebuild (`rebuild: true`) (A119).

## Devices, parts and PLC

- Place devices with their part: placing contacts first and adding the part later creates no template functions (A132).
- Changing a part in the database does not update the project; data comes over only with an explicit update (R2).
- Adding a part to a cable leaves its cores unassigned until the part data is transferred; `eplan_device_update` now does this in the same undo step, `eplan_cable_reassign` does not replace it (A167).
- PLC: overview first, then the rack picture renamed into the card; the reverse is refused, and generating overviews for cards that already have pictures removes the pictures (A122, R4).
- A PLC point's identity is card tag + plug + connection point; the address is not part of it (R4).
- `GetFunctions(null)` does not return every function of a project; the tools merge a per-page read (A170). If a listed tag is not found, report it rather than retrying.

## Deleting and redrawing

- Deleting a `+M` location box keeps the tags of the devices inside; replace the box instead of redrawing the page (A135).
- Do not delete and redraw pages that hold addressed PLC points or contacts of devices on other pages: re-placing them fails with `ALREADY_EXISTS` or a missing device (A135).
- Deleting a cable definition line does not remove its definition points by itself; `eplan_placement_delete` removes them and lists them in `alsoRemoved` (A163).
- Deleting a device wired to a PLC terminal can change the neighbouring PLC terminal in the same transaction; the tool lists it in `changed` (A164).

## When EPLAN seems stuck

- `EPLAN_BUSY`: relay the tool's message instead of retrying in a loop.
- A second EPLAN instance started at the same time stops at the system message window (A160, A172). Ask the engineer to look at the EPLAN window.
- `execution: "unknown"`: never repeat the call; ask the engineer to check EPLAN.
