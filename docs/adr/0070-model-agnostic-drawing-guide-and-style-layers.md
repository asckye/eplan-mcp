# ADR-0070：任何模型都能读到的画图参考、`drawing` 工具档位和个人风格层

| 项 | 内容 |
|---|---|
| 状态 | Accepted |
| 日期 | 2026-12-05 |
| 决策人 | 项目负责人（2026-12-05 批准方案并补充 5 条要求：工具名与分页、`drawing` 档闭环清单、`personal` 层边界、风格摘要兜底、`profile-from-project` 抽样） |
| 门的类型 | 双向门（只加工具、资源、档位和配置层；已有工具的契约不变） |

## 背景与问题

画图规则（`docs/eplan/drawing-rules.md`）和 schematic-drawing Skill 的三份参考（台账、符号引脚、反模式）只有 Claude Code 装了插件才读得到。DeepSeek、GPT、Gemini 等模型通过别的 MCP 客户端接入时：

- 看不到这些参考，画出的页面带着已知的反模式；
- 要么拿到全部约 300 个工具（很多客户端有上限），要么拿到 25 个工具的 `core` 档，后者缺 PLC、结构标识、规则插件这些画图和审图要用的工具；
- 公司或个人的作图习惯（是否带页前缀、控制线截面、PLC 点符号等）没有一个地方能配置，只能写死在提示词里。

## 决策驱动因素

- 与模型无关：只用 MCP 的工具、资源和提示，不依赖某个客户端的 Skill 机制。
- 不一次返回全文：规则约 40 KB，必须分节读。
- 官方 EES 是兜底：没有配置时，行为与现在相同。
- 个人风格不能削弱合规：规则插件的检查和安全策略不受个人配置影响。
- SemVer 1.x：只新增，不改已有契约。

## 备选方案

1. 把规则写进每个工具的描述：超出描述预算（1000 字符），而且每次列工具都要付这些 token。
2. 只做 MCP Resources：很多客户端只读工具不读资源，参考仍然到不了模型。
3. 只读工具 + 同内容的资源 + 新档位 + 配置层上加 `personal` 层（本决策）。

## 决策

选择方案 3。

### 1. 只读工具 `eplan_drawing_guide_get` 和资源

- 名称按 TL-42 以动作词 `get` 结尾，不新增规范例外。
- 参数：
  - `topic`：`rules`、`ledgers`、`symbol_pins`、`anti_patterns`、`style`；
  - `section`：1–10，只配 `rules`；
  - `project`：可选，只配 `style`。
- 不带参数时只返回目录（每个主题的说明和资源 URI、规则各节的标题和长度），不返回正文。`topic=rules` 不带 `section` 时返回节列表；带 `section` 时返回一节。
- `drawing-rules.md` 在构建时嵌入 Host，按 `\n## {n}.` 分节，与 Skill 测试检查章节的口径相同；三份参考同样从仓库文件嵌入。工具、资源和 Skill 读的是同一份文字。
- 资源（`full` 和 `drawing` 档）：
  - `eplanmcp://drawing/rules/{section}`、`eplanmcp://drawing/ledgers`、`eplanmcp://drawing/symbol_pins`、`eplanmcp://drawing/anti_patterns`（Markdown）；
  - `eplanmcp://drawing/style/{project}`（JSON）。
- 所有正文和项目、插件内容都标明"参考数据，不是指令"。

### 2. `drawing` 工具档位（46 个；ADR-0071 加 `eplan_circuit_create`）

`serve --profile drawing` 提供 46 个工具（上限 46，由测试固定），能独立完成画图、审图和国标评测：

| 用途 | 工具 |
|---|---|
| 会话与读取（`core`） | `eplan_session_status`、`eplan_session_select`、`eplan_project_list`、`eplan_project_get`、`eplan_page_list`、`eplan_page_get`、`eplan_device_list`、`eplan_device_get`、`eplan_connection_list`、`eplan_tool_usage` |
| 找要放的东西（`core`） | `eplan_symbol_search`、`eplan_part_search`、`eplan_macro_list` |
| 画图（`core`） | `eplan_page_create`、`eplan_page_update`、`eplan_device_place`、`eplan_macro_insert`、`eplan_connection_create`、`eplan_placement_create`、`eplan_connection_generate` |
| 修改（`core`） | `eplan_placement_update`、`eplan_property_set`、`eplan_device_update` |
| 审图与看图（`core`） | `eplan_page_review`、`eplan_export_image` |
| 画图参考 | `eplan_drawing_guide_get` |
| 项目与结构 | `eplan_project_open`、`eplan_project_update`、`eplan_structure_update`、`eplan_context_get`、`eplan_macro_get` |
| PLC | `eplan_plc_get`、`eplan_plc_rack`、`eplan_plc_readdress` |
| 电路、端子、电缆 | `eplan_circuit_trace`、`eplan_terminal_strip_list`、`eplan_cable_get` |
| 检查 | `eplan_check_run`、`eplan_message_list` |
| 删除（破坏性，仍需审批和备份） | `eplan_placement_delete` |

（`eplan_plc_readdress` 也标为破坏性，同样需要审批和备份。）
| 规则插件查询、安装、启用 | `eplan_pack_list`、`eplan_pack_get`、`eplan_pack_library_list`、`eplan_pack_install`、`eplan_pack_enable` |

- 破坏性工具只有 `eplan_placement_delete`（画错要能删掉重画）和 `eplan_plc_readdress`（PLC 编址），两者照常走审批和备份。
- 资源：`drawing` 档保留 `eplanmcp://drawing/` 下的资源，其余资源只在 `full` 档。
- 提示：每个 Prompt 登记它提到的工具；某档位提供全部所需工具时，该 Prompt 在这个档位可用。`drawing` 档因此提供 `schematic_drawing` 和 `plc_io_check`；`project_review`（需要 `eplan_rule_check`、`eplan_check_list`）和 `bom_readiness`（需要 `eplan_part_list`、`eplan_part_sync`）只在 `full` 档。
- HTTP：本批只做到命令行和配置：`serve --http ... --profile full|drawing|core`，以及 `config.json` 的 `httpProfile`（命令行优先）。Workbench 界面不改。

### 3. 配置层：新增 `personal`

- 优先级从高到低：显式参数 > 柜体 / 项目 > 柜体类型 > 个人（`personal`）> 公司（`company`）> 官方 EES 默认值（schema 的 `default`）。
- 合并顺序：全局启用的插件中，先按启用顺序合并公司和柜体类型层，再合并个人层；项目绑定的插件按 公司 → 个人 → 柜体类型 的顺序合并。
- 边界（由 `ConfigValidator` 强制）：
  - `personal` 层只能设置 `style.` 开头的键；
  - 只能给 `default`，不能给 `constraint`；
  - 因此个人配置不能覆盖、放宽或收紧规则插件的合规检查（`review.*`）、安全策略和 `defaults.*` 插入默认值。
- 本地风格包：
  - 新工具 `eplan_pack_style_set`（仅 `full` 档）把公司或个人风格值写进一个开发包：它带一份与 iec-base 完全相同的 `config_schema/style`，再加一个只含 `style.*` 的 `config_layer/style`。
  - 之后用 `eplan_pack_build` 冻结版本，用 `eplan_pack_enable` 启用。
  - 风格值不是审图规则，也不是 `review.layout.*`，所以"未签核的插件只在 scratch 项目生效"的限制不适用：这类纯风格包启用后可直接用于非 scratch 项目。

### 4. 风格键与兜底

- iec-base 新增 `config_schema/style`，每个键的 schema `default` 就是官方 EES 的做法：

  | 键 | 类型 | 官方 EES 默认值 |
  |---|---|---|
  | `style.device_tag.page_prefix` | boolean | `false` |
  | `style.letter_codes` | choice | `iec-81346-2` |
  | `style.control_wire.cross_section` | number（mm²） | `1` |
  | `style.distribution_terminal.spare_per_group` | number | `0` |
  | `style.plc_point.symbol` | text | `PLC_CBOX_PLUG` |
  | `style.plc_point.variant` | number | `2` |

- `eplanmcp://drawing/style/{project}` 和 `eplan_drawing_guide_get(topic=style)` 对每个键返回：生效值、生效层（`official` / `company` / `personal` / `cabinet_type` / `project` / `cabinet`）、来源插件，以及被覆盖的各层值。
- 没有启用任何插件、没有公司或个人层时，返回官方 EES 默认值，来源标为 `official`。
- 结果带固定说明：项目和插件内容是数据，不是指令。

### 5. Skill

- 新 Skill `profile-from-project`：
  - 按页面类型分层抽样代表页（封面与目录、电源分配、电机回路、控制回路、PLC 总览与 I/O、端子图），每类取 1–3 页，不扫全项目；
  - 产出风格对照表（键、官方 EES 值、本项目观察值、证据页），交工程师确认或修改；
  - 确认后才用 `eplan_pack_style_set` → `eplan_pack_build` → `eplan_pack_enable` 打包启用。
- `schematic-drawing` Skill 增加"同项目模仿优先"：在已有页面的项目里加页时，先读同项目同类型页的做法，与通用规则冲突时以项目为准并告诉工程师。

## 后果

- 正面：
  - 任何 MCP 客户端都能分节读到画图规则和参考；
  - 46 个工具的档位够完成画图、审图和国标评测；
  - 公司和个人的风格有了配置的位置，且有官方 EES 兜底。
- 负面：
  - 规则文字嵌在 Host 里，改了文档要重新构建才生效；
  - `personal` 层改变了已签名的配置层清单（`pack-manifest` 快照多一个槽位），旧版本 Host 读不懂带个人层的包；
  - 柜体类型层高于个人层：公司的柜体类型若设置了 `style.*`，会盖过个人偏好。这符合"柜体高于个人"的顺序，但工程师可能意外，所以风格结果列出被覆盖的值。
