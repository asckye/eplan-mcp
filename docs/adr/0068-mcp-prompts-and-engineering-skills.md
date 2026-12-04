# ADR-0068：用 MCP Prompts 和随插件分发的 Skills 提供工程场景入口

| 项 | 内容 |
|---|---|
| 状态 | Accepted |
| 日期 | 2026-12-04 |
| 决策人 | 项目负责人（2026-12-04 采纳） |
| 门的类型 | 双向门（只增不改：去掉 Prompts 或 Skills 不影响任何工具） |

## 背景与问题

审图、按标准画图、BOM 体检、PLC I/O 核对这些工作，每次都要模型自己从 133 个工具里拼出步骤，结果不稳定；作图规则（[drawing-rules](../eplan/drawing-rules.md)）只有在仓库里工作的代理才会读到。负责人 2026-12-04 要求把这些流程做成工程场景入口，并把"去 AI 味"制图机制（四张全机账本、先精做一张代表页、针脚变体速查、禁令）放进去。

MCP 有 Prompts 这个标准能力，所有客户端都能列出和调用；Claude Code 插件还能带 Skills，按描述自动加载、可以分文件按需读取。两者覆盖的客户端和形式不同。

## 决策驱动因素

- SemVer 1.x：不能改动已有工具的名称、参数、结果和注解，`server-contract.verified.json` 必须零差异。
- 安全模型（ADR-0005、0049）不变：入口只是文字，所有写入仍由各自的工具预览、审批、备份、审计。
- 事实只来自仓库里有出处的文档，不编造 EPLAN 行为。
- 工具描述的语言政策：给模型看的文字用英文。

## 备选方案

1. 只做 Skills：只有装了 Claude Code 插件的客户端受益。
2. 只做 Prompts：每个客户端都能用，但内容必须短，不能分文件按需读取，也不能自动触发。
3. 两者都做，分工：Skills 放完整流程和参考资料（账本、针脚速查、禁令），Prompts 放可传参数的精简流程，二者引用同一批仓库文档。
4. 做成新的工作流工具：会增加工具契约面，流程一改就要改契约。

## 决策

选择方案 3。

- **Prompts**：`project_review`、`schematic_drawing`、`bom_readiness`、`plc_io_check` 四个，参数 `project`（必填）、`scope`、`pack`（可选，`bom_readiness` 没有 `pack`）。每个返回一条 user 消息，英文，参数值按 JSON 字符串引用并声明为数据。
- **只在 full 档位提供**，与 Pack Resources 同一规则、同一处代码（`McpServerSetup`）：Prompts 里点名的工具多数只在 full 档位直接可用。core 和 discovery 档位清空 Prompts。
- **快照**：`prompts/list` 单独一份快照 `tests/Contracts.Snapshots/server-prompts.verified.json`，和工具契约一样每次改动都要审阅；服务说明不变，所以工具契约快照不受影响。
- **Skills**：插件新增 `schematic-drawing`、`project-review`、`plc-io-engineering`、`bom-readiness`、`eplan-api-cookbook`。打包和 `client-config` 原本就整目录复制插件，不改打包。测试检查每个 Skill 的名称、点名的工具、链接，以及引用的 drawing-rules 节号、api-notes A 编号、data-relationships R 编号都存在。
- **其他客户端**：根目录 `skills.sh.json` 把 `npx skills add asckye/eplan-mcp` 指到同一个 skills 目录，不复制、不做软链。

## 后果

- **好的**：所有 MCP 客户端都有四个工程入口；Claude Code 用户自动得到完整流程。工具契约零变化。
- **坏的或要付出的代价**：Prompts 和 Skills 的流程是两份文字，改一处要同时看另一处；Prompts 文字变化要审阅快照。Prompts 只在 full 档位。
- **后续行动**：第 2 批把反偷懒和版面检查做进 `eplan_page_review` 后，更新 Skills 和 Prompts 里"人工核查"的部分；MCP Registry 的 `server.json` 目前只是草稿（见 `packaging/mcp-registry/README.md`）。

## 修订记录

| 日期 | 修订内容与原因 | 确认依据 / 取代 ADR |
|---|---|---|
| 2026-12-04 | 提出 | — |
| 2026-12-04 | 接受 | 项目负责人 2026-12-04：采纳 ADR-0068 |
