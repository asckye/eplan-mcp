# 工具设计：`eplan_circuit_create`

| 项 | 内容 |
|---|---|
| 工具名 | `eplan_circuit_create`（标题 `Draw a circuit block`） |
| 所属分组 / Profile | `connection` / `drawing`、`full` |
| 安全级别 | Write（scratch 内自动允许，其他按策略审批） |
| MCP 注解 | `readOnlyHint` = false　`destructiveHint` = false　`idempotentHint` = false　`openWorldHint` = false |
| 状态 | Implemented (Unreleased) |

决定见 [ADR-0071](../adr/0071-circuit-blocks.md)。

## 1. 问题
画电位分配页（QUATTRO 端子两排、命名中断点、autoconnect 断点、一次生成）要十几次工具调用，模型每次自己算坐标、自己决定顺序，常把断点放在生成之后，导致 24 V 和 0 V 两排被自动连线连在一起（A125）。负责人要求一个工具、一次调用、一次撤销，部件严格必填。

## 2. 决定：输入
| 参数 | 类型 | 必填 | 默认值 | 说明 |
|---|---|---|---|---|
| `project` | string | 是 | — | 已打开项目的名称或路径 |
| `page` | string | 是 | — | 已有 Circuit 页的完整页名 |
| `kind` | `potential_distribution` \| `motor_feeder` | 是 | — | 块类型；`motor_feeder` 现在返回 `CAPABILITY_MISSING` |
| `distribution` | object | `potential_distribution` 时必填 | — | `strip`、`strip_text`、`part`、`upper`/`lower`（`source`、`outputs` 1–35）、`text` |
| `motors` | array | `motor_feeder` 时必填 | — | 从左到右的电机；规划器已实现，执行等 VM 验证 |
| `start_column` | int 1–10 | 否 | 1 | 第一列 |
| `busbar_out`、`with_neutral` | boolean | 否 | true、false | 电机馈电的母线选项 |
| `dry_run` | boolean | 否 | true | 省略或 true 只预览；执行须显式 false |

缺省值按 ADR-0070 的层次取：显式参数 > 柜/项目 > 柜型 > 个人 > 公司 > 官方（`style.distribution.*`、`style.distribution_terminal.*`、`style.*.part` 等）。部件键没有官方默认值，缺了直接拒绝，提示用 `eplan_part_search`。

## 3. 决定：执行
1. 规划（`circuit.create.plan`）：Bridge 读页，用 `CircuitPlanner` 离线算出全部端子、中断点、角、断点和路径文字；第一个端子按 `eplan_device_place` 的规则检查，中断点等按 `eplan_connection_create`（`generate:false`）每 50 个一批检查；目标列被占用时拒绝并列出对象。
2. 执行（`circuit.create.execute`）：指纹不符返回 `PLAN_STALE`。在一个撤销步骤保持打开的端子排事务里放置全部端子、中断点、断点和文字；提交后回读、生成一次（A52/D5），再检查两排之间：任何连线越过断点就整体回滚。
3. 执行后 Host 调用一次 `eplan_page_review`，只返回各级数量和前 5 条问题，从不回滚。

## 4. 输出
`changes`（预览）、`tags`、`placed`（各类对象数量）、`outputs`（出线中断点名称，按顺序）、`review`、`undo`、`audit_id`、`hint`。

## 5. 暂缓（等 VM 事实）
- `motor_feeder` 执行：部件放置时放哪个功能、放置前的极点几何（`FUNCTEMPLATE_SYMBOL` 格式）未验证。
- 电缆定义：分阶段提交（A55），不能和块在同一个撤销步骤里。
