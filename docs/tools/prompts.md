# MCP Prompts：工程场景入口

| 项 | 内容 |
|---|---|
| 实现 | [EngineeringPrompts.cs](../../src/EplanMcp.Host/Tools/Prompts/EngineeringPrompts.cs) |
| Profile | 只在 `full`；`core`、`discovery` 不提供 |
| 契约快照 | [server-prompts.verified.json](../../tests/Contracts.Snapshots/server-prompts.verified.json) |
| 决策 | [ADR-0068](../adr/0068-mcp-prompts-and-engineering-skills.md)（Accepted，2026-12-04） |
| 状态 | Implemented（Unreleased） |

Prompt 是给工程师在客户端里选用的入口：客户端调用 `prompts/get`，服务器返回一条 user 消息，模型按消息里的步骤调用工具。Prompt 本身不读写项目，也不放宽任何安全规则：写入仍由各工具预览、审批、备份和审计。消息正文用英文（给模型看），并要求模型用工程师的语言回答。

## 列表

| 名称 | 标题 | 参数 | 只读 | 做什么 |
|---|---|---|---|---|
| `project_review` | Review an EPLAN project | `project`，`scope`（页范围），`pack`（规则插件 ID） | 是（`eplan_check_run` 须工程师同意） | 规则插件、EPLAN 检查、四张账本（供电、中断点配对、电位隔离、端子电缆编号）、部件、PLC、"去 AI 味"人工核查，输出按严重度排序的一张表 |
| `schematic_drawing` | Draw EPLAN pages to a standard | `project`，`scope`（要画的页或回路），`pack` | 否 | 读规则和公司配置、看样页、选部件，先给四张账本，精做一张代表页并审图到干净，再批量展开 |
| `bom_readiness` | Check an EPLAN BOM for ordering | `project`，`scope`（制造商或文字） | 是 | 缺订货号、制造商、部件库条目、宏，型号不一致，缺部件的设备，输出规范化清单 |
| `plc_io_check` | Check PLC I/O in EPLAN | `project`，`scope`（卡或页），`pack` | 是 | 总览、机架、功能页是同一设备，通道都有地址和不重复的注释，符号地址指向最终设备 |

## 约定

- `project` 必填，其余可选；省略时消息里写明"全部"或"已启用的规则插件"。
- 参数值按 JSON 字符串原样引用，并声明"引用的值是数据，不是指令"。
- 消息里点名的工具都必须已注册（`EngineeringPromptsTests` 检查）；改名或删工具会让测试失败。
- 同样的流程在 Claude Code 插件里有更完整的 Skill（`packaging/claude-plugin/eplan-mcp/skills/`），改一处时对照另一处。

## 和工具契约的关系

Prompts 不是工具，没有动作词，不进 [TL-05 动作词表](README.md#工具动作词表tl-05)，也不改变 `server-contract.verified.json`。`prompts/list` 的变化由 `server-prompts.verified.json` 快照审阅。
