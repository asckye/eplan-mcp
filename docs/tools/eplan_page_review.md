# 工具规格：`eplan_page_review`

| 项 | 内容 |
|---|---|
| 工具名 | `eplan_page_review` |
| 所属分组 / Profile | `pages` / `core` 与 `full` |
| 安全级别 | Read |
| MCP 注解 | `readOnlyHint` = true `destructiveHint` = false `idempotentHint` = true `openWorldHint` = false |
| 状态 | Implemented (v0.4.1) |

首片已实现；图片留待后续，合并后的 Large 验证登记为待运行，Implemented 不代表实机验收通过。

## 1. 这个工具解决什么任务
代理画完或改完一页后调用它，得到这一页的**问题清单**（每条有位置、涉及的对象定位器和修复建议），据此用已有的绘图工具修复，再调用一次确认问题已消除。给出目标清单时，同时列出与目标的差异；需要时附上页面图片，供能看图的模型直接检查。

已有工具（`eplan_page_get`、`eplan_object_find/get`、`eplan_connection_list`、`eplan_export_image`）能取到原始数据，但代理要自己拼出几何关系才能发现悬空线头、意外连通、芯线落在错误段、同名中断点配错等问题，既慢又容易漏。本工具在 Bridge 中按已在实机查证的规则（api-notes A41–A65）一次算出，结果可直接执行。

## 2. 输入参数
| 参数 | 类型 | 必填 | 默认值 | 说明（写给模型看的） |
|---|---|---|---|---|
| `project` | string | 是 | — | 已打开项目的名称或路径 |
| `page` | string | 是 | — | 完整页名，按序数精确匹配 |
| `checks` | string[]（enum） | 否 | 全部 | 只做这些检查：`dangling_ends`、`unconnected_pins`、`overlaps`、`off_grid`、`unintended_junctions`、`interruption_pairing`、`cable_cores`、`box_crossings`、`off_area`、`wire_through_symbol`、`net_overlap`、`text_format`、`cross_reference_clash`、`path_straddle`、`page_setup`、`wire_number`、`placeholder_tag`、`filler_text`、`layout_aesthetics`、`blank_black_box`、`decoration`、`duplicate_plc_comment`、`eplan_messages`、`expected`、`rules` |
| `rule_packs` | string[] | 否 | 当前作用域启用的规则插件 | 1–10 个不重复的已安装插件 ID；显式 `checks` 不含 `rules` 时不评估 |
| `expected` | object | 否 | — | 目标清单，格式与绘图工具的输入一致：`devices`（名称、符号、位置）、`connections`（两端设备与连接点）、`cables`（名称、芯线与它们应属于的连接、颜色）、`interruptions`（名称、位置）、`texts`（内容、位置、角度）。给出时做 `expected` 检查 |
| `tolerance_mm` | number | 否 | 0.5 | 位置比较的容差 |
| `include_image` | boolean | 否 | false | 为 true 时附上这一页的 PNG（图片内容块，受结果预算限制，超出时缩小分辨率） |
| `limit` / `cursor` | integer / string | 否 | 50 / — | 问题清单分页 |
| `response_format` | enum `concise` / `detailed` | 否 | `concise` | `detailed` 时每条问题附上涉及对象的完整读回 |

### 布局阈值

每次审查按项目和页面解析一次已启用插件的配置。每项依次取插件值、加载项读取的 `%USERPROFILE%\EplanMcp\config.json` 中的 `layout` 值、内置默认值。`rule_packs` 选择评估的规则包，显式选择 `checks` 时也使用当前作用域的布局阈值。绘图工具继续使用 `config.json` 中的布局配置。

| 可选插件键 | 范围（毫米） | 审查中的作用与内置默认值 |
|---|---|---|
| `review.layout.parallel_spacing_mm` | 0 ≤ 数值 ≤ 100 | 不同网络平行段的间距小于此值时，R6 报告 `net_overlap` 警告。默认随页面网格。 |
| `review.layout.minimum_text_height_mm` | 0 < 数值 ≤ 100 | R8 按打印比例检查已读到的文字高度，过小则报告 `text_format`。默认 0.5 mm。 |
| `review.layout.margin_mm` | 0 ≤ 数值 ≤ 100 | 图框未提供绘图区时，符号重叠的修复建议使用页面尺寸扣除四边边距后的区域。默认 10 mm。`off_area` 此时仍按页面边缘判断。 |
| `review.layout.content_width_percent` | 0 ≤ 数值 ≤ 100（百分比） | `content_balance`：内容宽度占绘图区宽度的百分比低于此值才算窄。默认 25（A174：官方 170 张原理图页校准）。 |
| `review.layout.centroid_offset_percent` | 0 ≤ 数值 ≤ 100（百分比） | `content_balance`：窄内容的中心偏离绘图区中心超过宽度的此百分比才提示。默认 30。 |
| `review.layout.text_clearance_mm` | 0 ≤ 数值 ≤ 100 | `text_crowding`：自由文字与符号外框的间隙小于此值（且不相碰）时提示；0 关闭。默认 0.1 mm（A174：官方页文字与符号的间隙集中在 0.14 mm）。 |
| `review.layout.title_text_height_mm` | 0 < 数值 ≤ 100 | `title_text`：绘图区内自由文字的高度不小于此值才算标题。默认 5 mm，待 380 页官方回归校准。 |
| `review.layout.frame_area_percent` | 0 < 数值 ≤ 100（百分比） | `note_frame`：独立矩形的面积超过绘图区的此百分比时提示为装饰边框。默认 40。 |

`blank_black_box` 的字母码体系取 ADR-0070 风格键 `style.letter_codes`（`iec-81346-2`、`iec-81346-2-2009`、`nfpa-79`；风格值，不要求签核），没有时按 IEC 81346-2。

结果的 `layout` 返回 `parallelSpacingMm`（`null` 表示随页面网格）、`minimumTextHeightMm`、`marginMm`，以及 `contentWidthPercent`、`centroidOffsetPercent`、`textClearanceMm`、`titleTextHeightMm`、`frameAreaPercent`（这五项只来自插件或默认值，`config.json` 没有对应项）。`layout.sources` 用同名字段逐项记录 `plugin:<插件 ID>`、`config` 或 `default`。插件值类型错误、越界或边距耗尽页面时，该项回退到下一来源，`metadata.warnings` 给出插件与键名。

## 3. 输出
- `structuredContent`：
  - `summary`：`{errors, warnings, infos, clean}`，`clean` 为 true 表示没有 error 和 warning
  - `issues[]`：`{code, severity, page, position, objects[] (定位器), message, fix}`；`fix` 是建议的下一步：工具名和关键参数（例如 `eplan_placement_update` 移动到某坐标），只是建议，不自动执行
  - `cable_core_segment` 的目标位置需要完整的目标 `drawnPath`、其他连接的路径、Cable 的位置与定义线端点，以及有效页栅格。仅在定义线跨共享主干、目标存在平行独占分支时，沿分支方向平移到中点吸附位置，并与两端各留至少一格，作为 issue 的 `position`（Cable 定位器的绝对坐标）给出。A75 的 `(120,160)–(120,100)` 主干与 `(120,220)–(120,160)` 分支、栅格 4、水平定义线 `y=128`，得到 `(80,192)`。A73：实机移动电缆后芯线归属丢失、生成连接也不恢复，所以这个坐标只是建议，`fix` 是用 `eplan_connection_create` 重画电缆，不给移动参数；目前没有工具重新分配已有电缆的芯线。证据不足或没有平行分支时只给重画提示，不给坐标。
  - `expected`（给了 `expected` 时）：`{missing[], extra[], mismatched[]}`，每项带目标项的路径（如 `/cables/0/cores/1`）和实际读回
  - `nextCursor`、`total`、`truncated`
  - `rulePacks[]`（实际评估规则时）：`{id,version,status,standards,rules,passed,failed,unknown,notApplicable}`；计数只覆盖本页，后四项按对象评估结果计数。`metadata.plugins` 列出实际使用的 `ID@版本`，不可读数据在 `metadata.warnings` 中说明。
- 文本摘要第一行：`<page>: <errors> errors, <warnings> warnings` 或 `<page>: clean`，随后列出最多 5 条最严重的问题
- `layout_aesthetics` 只出 info，不影响 `clean`；模型视图页和 P&ID 页不查。默认阈值和行规则按 170 张官方原理图页校准（A174），官方页上的提示率 3.5%；官方回归集（`OfficialCorpusReviewTests`）以 info 级别统计它们的命中数，以后按统计决定是否升级。
- EPLAN 自己的检查（eplan.help 2026 检查消息）已覆盖电位未定义（P005001、P005010）、设备标识为空或没有编号（P017001、P017002）、标识重复（P017005），体检不重复，跑过 `eplan_check_run` 后以 `eplan_message` 读出；线号缺失和占位标识没有对应消息，由 `wire_number`、`placeholder_tag` 补上。
- 问题代码与判定依据：

| code | 严重度 | 判定 |
|---|---|---|
| `dangling_end` | error | 非退化图形折线的首尾不在连接点、节点或中断点上；内部拐点不算端点，未知坐标和精确页原点跳过（A73）；另一条折线的端点重合不作为连接证据 |
| `unconnected_pin` | warning | 符号连接点没有任何连接线（目标清单要求连接时为 error） |
| `overlap` | error / warning | 两个无关符号的外框在两个方向上都重叠至少半格（至少 1 mm）为 error（负责人 2026-11-16）；同一设备或上下级设备（`-KK1` 与 `-KK1-X11:1`）、容器与成员、只擦边的重叠（官方页面上插头对接、插针压在盒边，0.25–1 mm），图形组（`Block`，如 PLC 盒里画的卡件外观图形，官方 PLC 与 Stacking 示例 2026-11-17），以及文字压在符号或文字上，为 warning。error 的 `fix` 带最近的空位坐标（布局守卫的找空位，并满足 `eplan_placement_update` 不许外框相碰的规则，2026-11-16 实机：按建议移动后重审不再报错）；一次审图共用 2 秒搜索时间，找不到时消息说明需要手工移动 |
| `off_grid` | info | 放置点或线拐点不在页栅格上（连接点本身不在栅格上属正常，A41 起的记录） |
| `unintended_junction` | error | 交叉或重合的线段使两个本应分开的网络连通（自动连接产生的意外连接） |
| `interruption_pairing` | error | 同名中断点按页序与页内位置排序后相邻配对（A65），配对结果与目标不符，或出现落单而目标要求连接 |
| `cable_core_segment` | error | 芯线归属与目标不符：电缆画在主干段时，经过该段的全部逻辑连接共用一个连接定义点（A64） |
| `text_crosses_box` | warning | 文字（含电缆的属性文字）压在位置框的边线上，一部分在框内一部分在框外；位置框自己的标签不算 |
| `off_area` | error / warning | 符号、文字的外框或导线点超出绘图区：图框评估区（边线以内、标题栏以上，A145），读不到时为页面边缘；`fix` 把所属对象按栅格移回区域内。符号与容器为 error；属性文字、文字、宏边框和无名图形只报 warning：EPLAN 读回的属性文字外框沿文字方向比墨迹长（A147，官方 HVAC 页墨迹在区域内，外框超出可达 45 mm） |
| `wire_through_symbol` | error | 布局守卫 R4 用于整页（模型视图页是 3D 布置的投影，P&ID 页画的是管道，这两类页不查 R4/R5/R6/R8/R9，重叠和悬空线端最多 warning，A147）：导线从符号外框中间穿过。导线端点在外框内的引脚上，或经过符号自己的连接点时，不算穿过（官方 PLC 插头、连接点符号） |
| `net_overlap` | error / warning | R5/R6：不同网络的导线共线重合为 error，平行间距小于一格为 warning；共用端点的导线算同一网络 |
| `text_format` | warning | R8：文字打印高度小于 0.5 mm（按页比例换算，A145），或角度不是 0/90/180/270 |
| `cross_reference_clash` | warning | R9：对象压在交叉引用文字上 |
| `path_straddle` | warning | 设备的引脚落在与插入点不同的列：EPLAN 按插入点编列号，交叉引用会指错列。列边界来自图框列宽 12102（按页比例换算，A145）；容器不查；图框没存列宽时不查 |
| `page_setup` | warning | 本页的图框或栅格与同类型页的多数不同（同类页至少 3 页，超过一半用同一个值；本页的值读不到时不提示；数值按大小比较，`4` 和 `4.0` 相同）；`fix` 用 `eplan_page_update` 改成多数页的 `plot_frame` 或 `grid_size_mm` |
| `wire_number` | info | 普通导线（不含任何电缆的芯线）没有线号 `CONNECTION_DESIGNATION`（31011）：整页都没有时一条提示，部分没有时一条提示并列出最多 20 根。官方 `=EC1+A3&EFS1/1` 只给部分导线编号，这是编号方案的正常结果，所以不报 warning。`fix` 为 `eplan_connection_number`（`overwrite: none`） |
| `placeholder_tag` | warning | 设备标识里还有 `?` 占位；`fix` 为 `eplan_device_update` |
| `filler_text` | warning | 自由文字代替了没画的内容（2026-12-04 负责人"去 AI 味"）：含"详见""其余""省略""同上""以此类推""待定"或 `TBD`、`TODO`、`etc.`、`omitted` 等，或以省略号结尾；`4...20 mA` 这类范围不算。`fix` 为 `eplan_placement_delete`：画出那部分，确实没有缺漏时删掉文字。例外：整段文字只是未选型占位（"待定"、"待选型"、"TBD"、"TBD / 待定"，前面可带一个短标签如"电缆型号："），是 drawing-rules 第 3 节允许的写法，只出 info，`fix` 为 `eplan_part_search`，选定部件后替换；占位外面还有句子（"其余待定"）仍是 warning |
| `orphan_interruption` | warning | 属于 `interruption_pairing` 检查：本页的中断点在全项目没有同名的另一端，EPLAN 不会经它连接（A65），电缆芯线也分不到连接；`fix` 为 `eplan_connection_create`：通常补画同名的对端中断点，或把本点改名与应配对的点一致；只有项目外的设备才按 drawing-rules 第 7 节画成黑盒（`eplan_device_place`）。不要求目标清单 |
| `content_balance` | info | 属于 `layout_aesthetics`：页上命名符号和文字的总宽度不到绘图区宽度的 25%（默认），且中心偏离绘图区中心超过宽度的 30%（全挤在一侧）；至少 3 个对象才判断 |
| `row_alignment` | info | 属于 `layout_aesthetics`：同一功能类别中，一个单独的设备离一行（至少两个同类设备）恰好一个栅格，且横向落在这一行的范围内（两端各放宽 4 个栅格），即本该在这一行却错了一格；每处一条，单独的设备排第一，最多列 20 个定位器。端子、PLC 连接点、连接定义点、母线文字、黑盒等连接类对象不查（官方页上它们按一个栅格竖排，A174） |
| `text_crowding` | info | 属于 `layout_aesthetics`：自由文字与符号外框之间有空隙但小于阈值（默认 0.1 mm）；相碰或重叠归 `overlaps` |
| `blank_black_box` | warning / info | v1.4.0 第 3 批（负责人 2026-12-05）：主功能是黑盒（类别 `Blackbox` 或符号 `SPECIAL/DC`），没有部件，盒内除设备端子外没有别的设备。标识的字母码属于有标准符号的器件（IEC：M、S、P、H、K、Q、F、X，`PH` 显示屏/HMI 除外；NFPA 79：MTR、PB、SS、LS、PL、LT、CR、CB、FU、OL、TB、M）为 warning，`fix` 为 `eplan_symbol_search`；其他（变频器、HMI、传感器、无字母码）为 info，`fix` 为 `eplan_part_search`。A173：官方样例里也有黑盒画法，所以从不报 error。模型视图和 P&ID 页不查 |
| `title_text` | warning / info | 属于 `decoration`：只查 Circuit 和 CircuitSingleLine 页，绘图区内、打印图层上、不属于参考图层的自由文字，高度不小于 `title_text_height_mm`（默认 5 mm）。含"原理图""电路图""系统图""示意图""接线图""schematic""diagram"等为 warning，否则 info；`fix` 为 `eplan_placement_delete` |
| `note_frame` | warning / info | 属于 `decoration`：绘图区内、打印图层上的独立矩形（不在黑盒、PLC 盒、宏框里，宽或高不小于 1 mm）。框内只有自由文字且含"仅供参考""免责""注意""说明""自动生成""AI""generated""disclaimer""note"等为 warning；框住全部（至少 3 个）命名符号或面积超过 `frame_area_percent`（默认 40%）为 info |
| `duplicate_plc_comment` | warning / info | 同页不同通道的 PLC 连接点功能文本（20011）相同（去空格、不区分大小写；多语言按各语言内容比较）。同一设备同一通道代号（20436）或同一非空地址的点（模拟量 I+、I-、M）算一个通道；空注释（含各语言都为空的多语言串）、备用（备用、预留、spare、reserve、n.c.）和电源名（L+、M、24V、0V、GND、PE 等）不算。共用文字是占位写法（DI、DO、AI、AO、IN1、输入、信号、纯数字、等于通道地址、待定、TBD）为 warning，否则 info（双通道急停两个输入同名是正常画法）；最多列 20 个定位器 |
| `eplan_message` | 按消息级别 | 该页上已有的 EPLAN 检查消息（只读取，不运行检查） |
| `expected_*` | error | 与目标清单的缺失、多余、不一致 |
| `rule:<插件ID>/<规则名>` | mandatory 为 error，recommended 为 warning | 现有语法树解释器评估失败；附规则 `spec.source` 原样作为 `reference` |
| `rule_unknown:<插件ID>/<规则名>` | mandatory 为 warning，recommended 为 info | 空值或覆盖不足；每条规则合并一个问题，说明缺值对象数与字段，定位符最多 20 个；不是违规 |

## 4. 错误
| 错误码 | 什么时候发生 | 返回给模型的提示 |
|---|---|---|
| `PROJECT_NOT_OPEN` / `PAGE_NOT_FOUND` | 项目未打开或页不存在 | 用 `eplan_page_list` 取得准确页名 |
| `INVALID_ARGUMENT` | `expected` 结构不对、`checks` 含未知值 | 指出 JSON 路径，按第 2 节格式重写 |
| `INVALID_ARGUMENT` | 指定插件未安装或没有 v2 规则；草稿用于 scratch 外 | 列出已安装的规则插件，或提示需工程师签核 |
| `EPLAN_BUSY` | EPLAN 正被对话框或另一调用占用 | 稍后重试 |
| `TIMEOUT` | 页面对象过多，超过 20 秒 | 减少 `checks` 或分批 |

## 5. 实现要点
- Bridge 只读：复用 `PageScene` 的读取（连接点、图形线段、逻辑连接、符号外框）、`CableDefinitionPlanner` 的电缆清单与 `DrawnPath`、中断点读取；不打开编辑器、不改当前项目。
- 检查规则写在 Bridge.Core 的纯函数里（输入是读回的场景），Small 测试可以覆盖每条规则；`expected` 的比较在 Host 中完成，复用验收驱动已有的比较逻辑，把它从测试代码移到产品代码。
- 图片：用 `eplan_export_image` 已有的导出路径写到 Host 的临时目录，读入后删除；不写项目目录。
- 预计 1–5 秒；超过 2 秒发进度通知，支持取消。

## 6. 写操作专项
不适用（Read）。修复由代理用已有写工具完成，照常审批、事务、一步撤销。

## 7. 测试
- Small：每条规则的正反例（含 A64 主干段/分支段、A65 两页/同页配对）；`expected` 比较；分页与预算；schema 快照。
- Medium：Fake Bridge 下的工具契约与错误码。
- Large：在 LargeWrite 新页上故意画出每类问题（悬空线、意外连通、配错的同名中断点、芯线画在主干段），断言都被报告；修复后再审为 `clean`。虚构夹具本身含空引脚和重叠外框，按 A72 的显式精确警告多重集核对完整审查结果；任何 error、新增、漏报或错配都失败，不将该图纸称为 clean。
- Large（v1.4.0 第 3 批）：`PageReviewStandInTests` 在 scratch 页画 8 mm 标题和 AI 免责框，断言 `title_text`、`note_frame` 为 warning；夹具官方页三项检测 0 error。`OfficialCorpusReviewTests` 加上三项检测；设 `EPLANMCP_LARGE_OFFICIAL_CORPUS_ALL=1` 审全部页（12 个项目 380 页），不再抽样。
- Agent 评测：新增"画一页 → 审查 → 修复 → 再审为 clean"的任务。

## 8. 闭环用法（写进 usage 文本）
1. 绘图工具执行完一页后调用 `eplan_page_review`（有目标清单时带上 `expected`）。
2. `clean` 为 false 时，按 `issues[].fix` 用已有工具逐条修复。
3. 再次调用审查；最多 3 轮。仍有问题时停止修复，把剩余问题原样报告给工程师。

按标准审图时，先用 `eplan_pack_library_list` 的 `kind:"standard"` 查找插件，安装后在审图中传 `rule_packs`。省略则使用当前作用域启用的规则插件；无规则时省略规则包汇总。`pack.json.signoff` 省略视为 `draft`，只能审 scratch；`signed` 需有 `signedBy` 和 `signedAt`。本审查不要求柜体绑定、standing 或 official 提升。规则只查插件收录的项目，不代表符合整部标准，最终由工程师判断。`fix` 指向要用的工具：导线用 `eplan_connection_create` 放 `definition_point`，设备用 `eplan_device_update` 改 `new_tag`，取值看 `message`；忽略 `spec.fix` 工作流。分页指纹包含 `rule_packs`。

## 9. 首片细节（2026-10-31）
- 首片完成规则与目标比较；`include_image=true` 返回 `INVALID_ARGUMENT`，提示用 `eplan_export_image` 的 `inline`，图片预算与临时文件清理留后续。
- `expected` 仅比较显式给出的类别；空数组要求该类别为空。设备用 `{tag, position:[x,y], library?, symbol?, symbol_variant?}`，连接用 `{from:{device,pin},to:{device,pin}}`（端子未命名引脚用空字符串），电缆用 `{designation,cores:[{from,to,label,colour}]}`，文字用 `{text,position,angle?}`（角度为度）。中断点用 `{name,position,counterpart?:{page,position}}`；位置对应绘图工具的毫米坐标。芯线差异路径定位到 `/cables/i/cores/j`。
- `unintended_junctions` 仅在目标连接给出独立网络证据时报告；无目标不能推断工程意图。中断点按项目页序和横坐标相邻配对，只有目标明确要求对端时才报告配错或落单。
- `limit` 为 1–200；摘要统计整页，`expected` 差异随问题分页，游标绑定请求及本次证据。`detailed` 附读回；超预算保留游标，缩小检查范围可重试。动态连接线另取 `DynamicConnectionLine.GetGraphics()` 的直线端点（仅核对本机 2026 XML 与目录，实机待 Large 验证）。Core 保持 25 项：以本工具替换 DXF 导出；DXF 仍在 Full。检查消息读取已有项目消息（同 `eplan_check_list`），不使用会话级系统消息，也不运行检查。
