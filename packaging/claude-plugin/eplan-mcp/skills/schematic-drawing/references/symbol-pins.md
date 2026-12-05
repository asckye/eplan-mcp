# Symbol pins and variants: verified quick reference (符号针脚/变体速查)

Only facts measured on EPLAN 2026 and recorded in the repository are listed; every row names its source (§n of the drawing rules, A-numbers of the API notes). Anything not listed here: read it with `eplan_symbol_search` (pins as mm offsets, variants 0–7 = A–H) or `eplan_macro_get`, and never guess.

| Symbol | Fact | Source |
|---|---|---|
| Interruption point `SPECIAL/BP` | Variants 4–7: wire at the arrow tip = incoming (4 wire right, 5 wire up, 6 wire left, 7 wire down) | §4, A122 |
| Interruption point `SPECIAL/BP` | Variants 0–3: wire at the arrow tail = outgoing (0 wire left, 1 wire down, 2 wire right, 3 wire up) | §4, A122 |
| Interruption point `SPECIAL/BP` | Always pass `symbol_variant`. On consumer pages every potential, 0 V and N included, is incoming; distribution and supply pages are outgoing; a busbar comes in on the left and leaves on the right | §4, A115 |
| Interruption point `SPECIAL/BP` | Both connection points sit at the same place, so autoconnect runs straight through it | A125 |
| T node | Use the directed variants, not variant 8 (the dot). `TLRU` branches down and `TLRO` up from a horizontal line, 0 = feed from the left, 1 = feed from the right; `TOUR` branches right and `TOUL` left from a vertical line, 2 = feed from above, 3 = feed from below | §7, A116 |
| T node | EPLAN wires source → target 1 → target 2; target 1 is the branch to the consumer, target 2 (slanted) continues the main line. If nothing is connected on the target 1 side yet, no connection is made at all, so draw the branch first or pass `variant` | §7, A148 |
| Relay changeover contact `W3` | 11 is common (supply), 14 normally open (load), 12 normally closed (left open when unused). Supply from above: variant 6 (blade on top), designations in pin order `12`, `11`, `14`. Variant 0 puts the supply on 14 | §7 |
| Contactor auxiliary contacts | Place them last; a relay placed by part on the same page takes over contacts placed earlier with `join_device`. Check ownership with `eplan_device_get` | §7 |
| Devices by part | Place the device with its part so the template creates its unplaced contacts; placing contacts first and adding the part later creates no template functions | A132 |
| PLC point `PLC_CBOX` | DO point at y 236, variant 2 (pins down); DI point at y 76, variant 0 (pins up); pins at the insertion point | §2, §6 |
| PLC point `PLC_CBOX_PLUG` | Inserted at y 240 / 72, pins offset 4 mm (official EES_stacking_iec) | §6 |
| Fail-safe PLC point | Use `PLC_S_CBOX` (yellow mark, same geometry as `PLC_CBOX`) | §6 |
| Distribution terminal QUATTRO | Terminal 1 of each row `X4_B_1` (one in, three out), others `X4_B_2` (four out). 24 V row at y 264 variant 0 (outputs down), 0 V row at y 84 variant 6 (outputs up) | §3, A123, A124 |
| Main switch, reversed incoming | Use the flipped variant (for example `QL3` variant 6, 1/3/5 still left to right); not the rotated variant 2, which puts L1 on the right | §3 |
| ET 200SP rack pictures | DI/DQ light 5, dark 6 (AUX terminals 7/8); F-DI 6; CPU 1; CM PtP light 3, dark 4. Light or dark must match the BaseUnit | §6, A122 |
| S7-1200 G2 | Overview variant 0; rack picture CPU 1214C multi-line variant 8, SM 1221 / SM 1222 variant 3; address with `sorting: "channel"`; give `plc_plug_designation` X10/X11 | §6, A133 |
| G120C | Multi-line variant 0 is the power part, variant 1 the control terminals; STO on DI4 terminal 16 and DI5 terminal 17, DI COM2 terminal 34 to 0 V | §3, A133 |
| Coil technical text | About 55 mm wide on the left of the coil: keep one free column to its left, never two coils in neighbouring columns | §7 |
| Terminal `X2_2` | Official pages use variant 0 and variant 2 about equally (IEC 291 / 278 placements); pick by the wire direction, not by habit | A173 |
| PLC point `PLC_CBOX_PLUG` | Official pages use variant 2 (118) more than variant 0 (96); `PLC_CBOX_LEFT` (left-hand outlet) uses variants 0 and 6 | A173 |
| Overload relay `FA1` | Main function pins `1`, `2` | A173 |
| LED signal lamp `HLED` | Pins `X1`, `X2` | A173 |
| Rotary switch `SSROL` | Pins `13`, `14` | A173 |
| Brake `YB` variant 4 | Pins `x1`, `x2`, plus a PE device end terminal | A173 |
| Changeover contact `W2` | Official pages use variants 0, 2 and 6 | A173 |
