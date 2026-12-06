# ADR-0071：用一个工具 `eplan_circuit_create` 一次画出电位分配页和电机回路两种回路积木

| 项 | 内容 |
|---|---|
| 状态 | Accepted |
| 日期 | 2026-12-05 |
| 决策人 | 项目负责人 |
| 门的类型 | 双向门（新增工具，不改已有工具；新 `style.*` 键向后兼容） |

## 背景与问题
v1.4.0 的目标是让任何模型（不看图、不读 Skills 的也算）都画得和工程师一样。电位分配页和电机回路是最常画、也最容易画错的两类回路。按 drawing-rules，一页分配端子要放二三十个符号、中断点和 `autoconnect_break`，而且顺序不能错：`autoconnect_break` 必须在第一次生成连接之前放好，否则上下两排端子会被连成短路（A122、A125）。电机回路要按固定的行对齐，从母线一路画到 `+M` 框里的电机。逐个调用 `eplan_device_place`、`eplan_connection_create` 要几十次，中途任何一步出错都会留下半张图。所以需要一个积木工具：一次调用画完一个回路，一步就能撤销，失败就整体回滚。

## 决策驱动因素
- 不同公司的画法和部件各不相同，工具里不能写死任何公司习惯。所有默认值都走插件配置，优先级是：参数 > 柜/项目 > 柜型 > 个人 > 公司 > 官方 EES（ADR-0047、ADR-0070）。
- 安全：写入必须先预览，再审批；整个积木在一个事务里完成，撤销是一步；提交后发现问题按 ADR-0046 处理。
- 部件优先（负责人 2026-11-02）：器件都按部件放。缺部件就拒绝，不能悄悄画成一个不挂部件的符号。
- `drawing` 档位的工具数量有上限（ADR-0070）。

## 备选方案
1. 一个工具 `eplan_circuit_create`，用 `kind` 区分回路类型。
2. 每种回路一个工具（`eplan_distribution_create`、`eplan_motor_feeder_create`）。
3. 不加工具，在 drawing guide 里写成调用步骤，让模型自己逐个调用。

## 决策
选方案 1（负责人 2026-12-05 拍板，4 个问题都按推荐执行）：

1. **一个工具**：`eplan_circuit_create`，对象是 `circuit`、动作是 `create`，和 `eplan_circuit_trace` 是同一个对象（TL-05）。`kind` 取 `potential_distribution` 或 `motor_feeder`。以后再加的回路只扩展 `kind` 的取值。
2. **`drawing` 档位**：上限从 45 放宽到 46，把这个工具放进 `drawing` 档位；`full` 档位里也有它。
3. **部件严格必填**：部件从参数读，或者从插件配置读。缺了就返回 `INVALID_ARGUMENT`，一次列出所有缺的部件，并提示用 `eplan_part_search` 查找；不会降级成纯符号。
4. **控制部分**：DQ 点、线圈和 0V 是 `motor_feeder` 的可选项（`control`），默认不画。

### 输入
| 参数 | 说明 |
|---|---|
| `project`、`page` | 必填，目标是已有的 `Circuit` 页 |
| `kind` | `potential_distribution` 或 `motor_feeder` |
| `start_column` | 积木从第几列开始画，1–10，默认 1。列中心 x = 32 + 40(k−1)（drawing-rules §2） |
| `distribution` | `kind=potential_distribution` 时必填，见下文 |
| `motors` | `kind=motor_feeder` 时必填，1–10 台，见下文 |
| `dry_run`、`fingerprint` | 和其他写工具一样（ADR-0049）：省略时只预览，执行时再用同样参数显式传 `false` |

### 电位分配页（drawing-rules §3）
- **分组**：一个分配端子排（`strip`，如 `-XD2`），上下两排：上排是正极或 L，下排是 0V 或 N。只给上排时只画一排。每排给出进线中断点名 `source` 和出线数 `outputs`（每排 1–39）。
- **端子数**：端子 1 用 `X4_B_1`，有 3 个出线点；其余端子用 `X4_B_2`，各有 4 个出线点。两排端子数相同，按需要多的一排算，再加上 `style.distribution_terminal.spare_per_group` 个预留端子。上排编号 1…n，下排 n+1…2n，和官方一致：24V 用 1–4，0V 用 5–8。
- **位置**：
  - 上排 y 取 `style.distribution.upper_row_y`（默认 264，变体 0）；下排 y 取 `style.distribution.lower_row_y`（默认 84，变体 6）。
  - 端子 1 在起始列中心；端子 2 在它右边 12 mm，之后每个再右移 16 mm。鞍形跳线点（A123/A124：±0.75 mm）左右相对，不压在一起，生成连接时自动连通。所有接线点都落在 4 mm 栅格上。
  - 最右的接线点超出绘图区时，在规划阶段就拒绝。
- **中断点**：
  - 每个用到的出线点接一个流出中断点。上排的放在接线点下方 8 mm（BP 变体 3，线在上），下排的放在接线点上方 8 mm（BP 变体 1，线在下），标签竖排。
  - 名字按落点命名：端子排名去掉 `-` 和结构，加端子号和字母，如 `XD2:1a`（drawing-rules §4）。
  - 没用到的接线点不画线。
- **24V 进线**（负责人硬要求）：
  - 上排 y > 248 时，竖排标签会伸出上框、压到列号栏，所以从左边横向流入：流入中断点（BP 变体 4）放在端子 1 左边 12 mm、高出接线点 4 mm 处，横线到拐角，再向下接进线点。
  - 上排 y ≤ 248 时，在进线点正上方 8 mm 竖向流入（BP 变体 7）。
  - 下排都从下方 8 mm 竖向流入（BP 变体 5）。
- **短路防护**（负责人硬要求）：两排之间，每个上下相对的接线点所在的 x（不管用没用到）都在两排中点放一个 `SPECIAL/ACBP`。这些 ACBP 和端子、中断点、拐角全部放好之后，才第一次生成连接。执行器在事务里先核对 ACBP 的个数和位置，再生成连接；生成后两排之间不能有任何连接，否则整体回滚。

### 电机回路（drawing-rules §2/§3）
- **主回路占一列**，按行从上到下：
  - 母线 L1/L2/L3/(N)/PE 在 284/280/276/272/268，带 T 节点 `TLRU` 变体 0；
  - 保护器件 248。`style.motor_feeder.protection` 取 `motor_protection_switch` 时是电机保护开关；取 `breaker_overload` 时是断路器，外加 184 的热继电器；
  - 接触器主触点 212；
  - 端子 120，端子排定义在列中心左边 16 mm；
  - 电缆定义 96；
  - `+M` 位置框上沿 108，框住电缆下段和电机；
  - 电机 64；
  - 路径功能文本在 (列中心, 24)。
- **PE**：从母线 PE 经 T 节点竖直下到 PE 端子，再走电缆的 GNYE 芯到电机。竖线的 x 取接触器最右引脚再右移 8 mm（落在栅格上），不穿过任何符号。
- **母线两端**：左端是流入中断点 `L1`…`PE`，右端是流出中断点（`busbar_out:false` 时不画流出）。母线只画到本积木用到的列。
- **控制部分**（`control`，默认不画；负责人硬要求）：
  - 控制部分不能和主回路同列：主回路的电缆和线圈都在 y=96，同列必然冲突。
  - 线圈左侧的技术文字约 55 mm 宽（drawing-rules §7），比一列宽，所以启用控制时每台电机占 3 列：主回路列、给线圈文字留的空列、控制列。单页最多 3 台；不启用时最多 10 台。
  - 控制列：DQ 点（`style.plc_point.symbol`/`variant`，240）→ 线圈（96）。线圈 A2 先向下到 0V 行 84，再向左拐 12 mm，接横向流入的 0V 中断点（BP 变体 4，标签在左，名字由 `control.zero_volt` 给出，如 `XD2:5a`）。整条线都在 y=68 的触点映像上方。
- **位号**：
  - 不给时，按 `style.letter_codes` 的字母码自动编号：IEC 81346-2 用 `FC` 保护、`QA` 接触器、`MA` 电机、`XD` 端子排、`WD` 电缆（drawing-rules §4），序号取全项目下一个未用的号。
  - `style.device_tag.page_prefix` 为 true 时，器件带页号，端子排和电缆不带。
  - 电机和电缆放在现场位置 `style.field_location`（默认 `M`）。
  - 其他字母码体系没有内置默认值，必须在参数里给位号，否则拒绝。
- **部件**：
  - 每台电机的保护器件、接触器、电机、电缆部件必须在参数里给；`breaker_overload` 时还要热继电器部件。
  - 端子部件取参数，没给时取 `style.power_terminal.part` 和 `style.pe_terminal.part`。
  - 给了 `style.power_wire.cross_section_mm2` 时，在主回路的线上放连接定义点；没给时不放。

### 冲突保护（负责人硬要求）
规划时先读目标页，看积木要占的范围里有没有已有对象：电机回路是所占的整列，从 16 到 290；分配页是两排端子连同中断点和进线所在的矩形。有就返回 `INVALID_ARGUMENT`，列出冲突对象的定位符，最多 20 个。图框和页面自带的不打印参考元素不算冲突。

### 规划与执行
- **规划器**：纯计算，不调用 EPLAN，可以离线测试。它把积木换算成已有工具的条目：器件用 `eplan_device_place` 的写法，节点、中断点、ACBP 和电缆定义用 `eplan_connection_create` 的写法，路径功能文本用 `eplan_placement_create` 的写法。电机回路分两段：
  - A 段：按行和列放的器件、位置框、母线中断点、控制列，只用到坐标；
  - B 段：端子、T 节点、PE 竖线和电缆定义，要用 A 段器件放下后读回的引脚 x。
  
  预览时，引脚 x 取部件功能模板的符号几何。
- **执行**：照 `eplan_plc_rack` 的单事务做法，`SafetyPoint → UndoStep`（撤销名 `AI: eplan_circuit_create`）：
  1. 放 A 段；
  2. 读回引脚 x，算 B 段，并和预览比对：引脚偏差超过半格就整体回滚，返回 `PLAN_STALE`；
  3. 放 B 段，然后放全部 ACBP；
  4. 生成本页连接一次；
  5. 挂部件，转部件数据（A93）；
  6. 读回核对；
  7. 提交。
  
  执行前核对审批绑定的指纹。提交后读回有偏差，按 ADR-0046 处理：只有出页才回滚，其余写进 warning。
- **写后自动审图**：提交后对本页跑一次 `eplan_page_review`，只在结果里附上摘要（各级别的计数和前几条问题）。审图不会触发回滚，`info` 更不会。

### 不做
星三角、正反转、变频器回路、安全回路、保护开关辅助触点到 DI、3D。

## 后果
- **好的**：模型一次调用就能画出符合 drawing-rules 的分配页和电机回路，整个积木一步撤销。公司差异都放在插件配置里，不改代码。
- **坏的或要付出的代价**：
  - `drawing` 档位多 1 个工具（46 个）。
  - 预览时引脚几何来自符号库，执行时以读回为准，两者对不上就整体回滚。
  - 启用控制时一页最多 3 台电机。
  - 跳线点不重合时能否自动连通，要实机验证。
- **后续行动**：
  - iec-base 升到 1.2.0，新增 `style.distribution.upper_row_y`、`style.distribution.lower_row_y`、`style.distribution_terminal.part`、`style.distribution_terminal.first_symbol`、`style.distribution_terminal.symbol`、`style.power_terminal.part`、`style.pe_terminal.part`、`style.power_wire.cross_section_mm2`、`style.motor_feeder.protection`、`style.field_location`。部件键没有默认值；其他键的默认值取官方 EES，来源记在 `origin` 里。
  - 第 1 步：本 ADR、新键、离线规划器和 Small 测试。
  - 第 2 步：执行器、Host 工具、用法说明、工具规格、契约快照和覆盖率。
  - 实机验证：在 scratch 页画两种积木，审图 0 error、0 warning；两排之间没有连接；撤销后页面复原；结构和官方 =GAB/1、电机页对照一致。实机验证排到下一次虚拟机换版。

## 修订记录

| 日期 | 修订内容与原因 | 确认依据 / 取代 ADR |
|---|---|---|
| 2026-12-05 | 首版，负责人批准方案和 4 个决定，补充 3 条布局硬要求 | 负责人 2026-12-05 |
| 2026-12-05 | 第 2 步：`potential_distribution` 端到端实现；`motor_feeder` 执行和电缆定义暂缓，等 VM 验证部件放置的功能与极点几何、电缆定义的提交方式；`drawing` 档上限 46 | 负责人 2026-12-05“现在就推” |
