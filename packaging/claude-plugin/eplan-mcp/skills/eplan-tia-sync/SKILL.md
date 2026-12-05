---
name: eplan-tia-sync
description: Use when the engineer wants the PLC hardware and I/O of an EPLAN project compared with a TIA Portal project — rack slots, order numbers, I/O addresses, tag symbols and comments — with EplanMcp on the EPLAN side and the TIA Portal MCP server on the TIA side, and a list of differences with fixes for either side. 触发词：EPLAN 和 TIA 对比、硬件一致性、I/O 地址核对、变量表对照、AML 对比、TIA 同步、电气和程序对不上。
---

# EPLAN ↔ TIA Portal hardware and I/O comparison

> 中文：两边各读一遍（EPLAN：`eplan_plc_get` + `eplan_export_plc` 的 AML；TIA：设备树、I/O 地址、变量表、设备 AML），按机架槽位、订货号、地址、符号、注释逐项比对，给出差异清单和两侧的修改建议；任何修改都要工程师先批准，再由各自的工具执行。

Answer in the engineer's language. This skill only reads and compares. It changes nothing in either project: every fix it proposes is a separate call the engineer approves, made with that side's own tool.

You need two MCP servers: **EplanMcp** (tools `eplan_*`) and the **TIA Portal MCP server** (tools such as `ListDevices`). If the TIA tools are missing, say so and stop after the EPLAN side; do not guess TIA data from file names or memory.

## 1. Agree the scope

Ask, or take from the request:
- the EPLAN project (`eplan_project_list`) and its PLC configuration project name;
- the TIA project already open in TIA Portal, and which station (for example `PLC_1`) belongs to which EPLAN PLC (for example `=K1+UC1-KF1`);
- what to compare: hardware only, or hardware plus I/O points and tags.

## 2. Read the EPLAN side

1. List the PLC boxes with `eplan_device_list` (`category: "PLCBox"`), then `eplan_plc_get` for each: tag, part numbers, `station`, `rack`, `slot`, `cpu`, and its channels with `address` (e.g. `%IX2.0`), `symbolicAddress`, `dataType` and `text`. Page through `nextCursor`. One connection point can have an input and an output channel object, or a main and an auxiliary one: tell them apart by `address` and `main`, they are not duplicates.
2. `eplan_export_plc` with `format: "aml"`: the AutomationML file of the same configuration, with the rack and slot structure as TIA reads it. If the configuration name is unknown, the INVALID_ARGUMENT error lists the candidates. If `projectChanged` comes back true, tell the engineer before going on.

## 3. Read the TIA side

1. `ListDevices`: station and device names.
2. `GetDeviceItemTree` with the station path (for example `PLC_1`), `maxDepth` 4 or more: rack, slots, modules, order numbers (`OrderNumber:6ES7 ...`) and firmware.
3. `GetDeviceItemIoAddresses` for each signal module path from the tree (for example `PLC_1/DI 8x24VDC_1`): `ioType`, `startAddress` (byte offset: `%I2.0` is 2) and `length`.
4. `ListPlcTags` with the PLC name and the tag table path(s): tag name, data type and logical address.
5. Optional: `ExportDeviceAml` for the station into a new folder, to compare network data (IP address, PROFINET name) that the tree does not show.

## 4. Compare

Match modules by **rack and slot**, then channels by **address**; never match by display order. Build one table:

| # | Item | Rack/slot | EPLAN | TIA | Kind | Proposed fix |
|---|---|---|---|---|---|---|

Kinds, in this order:
1. **Module missing** on one side (a slot filled only in EPLAN or only in TIA).
2. **Order number or firmware differs** (compare the MLFB without spaces, e.g. `6ES7521-1BL00-0AB0`; firmware only when both sides state it).
3. **Address differs** for the same channel: EPLAN `%IX2.3` is byte 2, bit 3, which must lie inside the TIA module's range (`startAddress` 2 with `length` covering it). Compare the module's start byte first; a shifted module shifts every channel, so report it once.
4. **Symbol differs**: EPLAN `symbolicAddress` against the TIA tag at the same address; a TIA tag with no EPLAN channel, or the reverse.
5. **Comment differs**: EPLAN function text against the TIA tag comment (compare after trimming; report language differences, do not translate).

Say how many items matched, then list only the differences. Keep the raw values; do not normalise names beyond removing spaces from order numbers.

## 5. Propose fixes, then wait

For each difference, say which side should change and with which tool, but do not call it yet:
- EPLAN side: `eplan_device_update` (part, function text), `eplan_plc_readdress` (addresses; asks for approval and makes a backup), `eplan_property_set` (symbolic names), `eplan_import_plc` (new hardware from a TIA AML into a project that does not have it yet).
- TIA side: that server's own write tools (for example tag or address changes); follow its preview and approval rules.

Ask the engineer which fixes to apply. Apply only those, one side at a time, and read both sides again afterwards to show the difference is gone.

## Do not

- Do not change either project before the engineer approves the list.
- Do not import a TIA AML into an EPLAN project that already has those devices: `eplan_import_plc` rolls back when names collide.
- Do not treat a missing value as a difference: "not set in EPLAN" is its own row kind, not a mismatch.
