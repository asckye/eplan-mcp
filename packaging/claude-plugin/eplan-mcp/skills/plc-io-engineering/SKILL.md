---
name: plc-io-engineering
description: Use when the engineer wants PLC hardware and I/O drawn or checked in EPLAN from an I/O list, a spreadsheet or an AML/PBF hardware export, with EplanMcp (racks, overview pages, addressing, I/O points on function pages). 触发词：PLC 画图、I/O 表、IO 清单、AML 导入、ET 200SP 机架、总览页、PLC 编址、PLC 点注释。
---

# PLC I/O engineering with EplanMcp

> 中文：从 I/O 表或 AML/PBF 文件画 PLC：先总览、再机架图片、再功能页的点；编址要审批；最后逐通道核对。

Answer in the engineer's language. Sources: [drawing rules](https://github.com/asckye/eplan-mcp/blob/main/docs/eplan/drawing-rules.md) §6 (cited as §n), [API notes](https://github.com/asckye/eplan-mcp/blob/main/docs/eplan/api-notes.md) A122, A123, A133, and [data relationships](https://github.com/asckye/eplan-mcp/blob/main/docs/eplan/data-relationships.md) R4.

The order is fixed: **overview first, then the rack picture, then the points on the function pages** (§1 step 5, §6). Reversing it makes the merge rules refuse, and generating an overview for cards that already have pictures clears the pictures (A122).

## 1. Read the I/O list into a card table

From the engineer's list, build one row per card and one row per point, and show both before drawing:

| Card tag | Part | Overview page | Picture variant | BaseUnit |
|---|---|---|---|---|

| Card | Channel | Address (after addressing) | Function text zh/en | Function page, column | Device driven / read |
|---|---|---|---|---|---|

Check each part with `eplan_part_search` (it must exist and carry a macro); read the overview macro with `eplan_macro_get` (`representation: "Overview"`) for its placeholder value sets. Card and point tags go under the PLC structure, for example `=K1+UC1-KE3` (§6).

## 2. Create the hardware: pick one route

- **ET 200SP rack: `eplan_plc_rack`.** One transaction, one preview, one approval, one undo: every card's Overview on its own empty Overview page, renamed with its parts, then its picture beside the others on the empty rack page. Create the empty pages first with `eplan_page_create`. Picture variants: DI/DQ light 5, dark 6, F-DI 6, CPU 1, CM PtP 3/4; light or dark must match the BaseUnit (§6, A122). Read `eplan_tool_usage` for the `cards` fields before the first call.
- **AML or PBF hardware file: `eplan_import_plc`.** The file goes into the `imports` folder of the data root first. `.aml` uses `PlcDcAMLExchangerGeneral`, `.pbf` uses `PlcDcXMLExchangerUniversal`. Only into a project that does not contain these devices yet: if a new object's full name already exists, the import rolls back. It asks the engineer for approval even in scratch (unless approvals are switched off) and makes a project backup first.
- **Imported devices without pages: `eplan_plc_generate`.** Generates new schematic pages for PLC devices already in the project (new pages only). Never use it on cards whose rack pictures are already drawn (§6 item 5).
- **Other families (for example S7-1200 G2):** insert the Overview macro by macro path with `eplan_macro_insert`, rename with `eplan_device_update`, attach parts one by one; not with `part=` on the macro insert, which attaches the part to every main function (§6, A122, A133).

## 3. Address right after the overview

`eplan_plc_readdress` lets EPLAN assign the addresses from start addresses. It asks the engineer for approval even in scratch (unless approvals are switched off) and makes a backup first: say so before calling it. S7-1200 G2 needs `sorting: "channel"` (§6, A133). Points placed later join the addressed channels.

## 4. Place the points on the function pages

`eplan_device_place` with `plc_connection_point`, one point per column, the PLC point symbol from the company profile (`PLC_CBOX`, fail-safe `PLC_S_CBOX`). Always pass:
- `plc_address`: the address the overview channel already has, read with `eplan_plc_get`; otherwise the address line stays empty (§6 item 4);
- `plc_text`: the function text in both languages, for example `zh_CN@...;en_US@...;`, different for every point.

Do not write symbolic addresses by hand; EPLAN derives them from the final device (§5).

## 5. Verify

- `eplan_plc_get` for every card: each used channel has an address, the symbolic address names the final device, no point sits under a page structure such as `=QM+UC1-KE5:3` (rename the stray device with `eplan_device_update`, §6 item 6).
- Compare the card table and the point table with the result and report every difference.
- `eplan_page_review` on the rack page and the function pages; a 0.25 mm overlap between neighbouring rack pictures is a known false report (§6 item 2).

Write tools preview by default; repeat with `dry_run: false` after reading the preview. Never repeat a call whose `execution` is `unknown`.
