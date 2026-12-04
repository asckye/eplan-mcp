# The four machine ledgers (全机账本)

Build all four before drawing the first page, from the engineer's description, the I/O list and the parts you chose. Show them as tables in the conversation and let the engineer correct them. Do not write them into the project or a file unless the engineer asks.

Drawing follows the ledgers. When a page needs something the ledgers do not have, update the ledger first, then draw. `project-review` rebuilds the same four ledgers from the finished project and compares.

## 1. Supply distribution tree (供电分配树)

Where every potential comes from, down to each consumer circuit (§1 step 4, §3 "Control voltage DC 24V" and "Potential distribution page").

| Level | Device | Rating | Feeds | Page |
|---|---|---|---|---|
| Incoming | `-XD1` 1/2/3/N/PE, main switch | 400 V 3P | busbar L1–L3, N, PE | `=GAA/1` |
| Power supply | `-TB1` | 24 V DC | breaker page | `=GAB/1` |
| Breaker | `-FC1` 1P 6A | 24 V | distribution strip `-XD2` | `=GAB/2` |
| Distribution | `-XD2:1..4` (24 V), `-XD2:5..8` (0 V) | — | one consumer per connection point | `=GAB/3` |

Rules: one breaker per 24 V circuit; one distribution page per breaker; 24 V and 0 V four terminals each; unused points stay spare, not crowded onto one page (§3).

## 2. Interruption point pairing table (跨页中断点配对表)

Every interruption point appears exactly twice: one source (outgoing) and one consumer (incoming) (§4, A122).

| Name | Source page, point | Direction at source | Consumer page, point | Direction at consumer |
|---|---|---|---|---|
| `XD2:1a` | `=GAB/3`, `-XD2:1` a | outgoing, BP 0–3 | `=MA1/2`, `+M-SF1` | incoming, BP 4–7 |

Rules:
- Name points after the distribution connection point that supplies them, not after the potential (`XD2:1a`, not `24V`) (§4). Follow the company format when there is one.
- Names are stored without structure in EES projects, so each name must be unique even without its structure (`=GAC-L1` pairs with the busbar `L1`, A122).
- Two consumers need two connection points or a chain from the first consumer; never three points with one name (A122).
- Busbars use only `L1`, `L2`, `L3`, `N`, `PE` (§4).
- Devices outside the project (control room PC, external cabinet) are black boxes in their own location, never an interruption point without a partner (§7).

## 3. Potential, 0 V and PE isolation table (电位/0V/PE 隔离表)

Which potentials meet where, and where they must not (§3, §7, A122, A125).

| Circuit | 24 V from | 0 V from | PE / N from | Facing pins that need `autoconnect_break` |
|---|---|---|---|---|
| Sensors `=MA1` | `XD2:1a` | `XD2:5a` | — | `-XD2` 24 V row over 0 V row, each facing point |

Rules:
- Autoconnect ignores potentials: two aligned open pins are joined, and wires run through an interruption point because both its connection points sit at the same place (A122, A125). Put an `autoconnect_break` (`SPECIAL/ACBP`) between every facing pair of a 24 V/0 V or L/N distribution pair, before the first connection generation (`generate: false`) (§3).
- Each coil gets its own 0 V point (§3 motor page).
- Safety circuits and ordinary signals use separate cables (§7).

## 4. Terminal and cable number register (端子与电缆唯一编号台账)

Terminal strips and cables are numbered once for the whole project, never per function (§4).

| Name | Kind | Function / use | Page |
|---|---|---|---|
| `-XD1` | power terminal strip | incoming | `=GAA/1` |
| `-XD2`…`-XD7` | power terminal strips | distribution | `=GAB/…` |
| `-XD8`… | power terminal strips | consumer circuits | — |
| `-XG1`… | signal terminal strips | sensors | — |
| `-WD1`… / `-WG1`… | power / signal cables | field wiring, tagged `+M` | — |

Rules: `=MA1+UC1-XD1` and `=QM+UC1-XD1` are two devices that both show as `-XD1` on paper and on the cabinet label, so the same short name may appear under one structure only (§4, §9 item 11). One cable has one definition line; a cable that crosses pages is drawn on one page (§7).
