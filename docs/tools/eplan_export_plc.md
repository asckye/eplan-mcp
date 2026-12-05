# 工具规格：`eplan_export_plc`

| 项 | 内容 |
|---|---|
| 工具名 | `eplan_export_plc` |
| 所属分组 / Profile | `export` / `full` |
| 安全级别 | Read（写文件，ADR-0012） |
| MCP 注解 | `readOnlyHint` = false　`destructiveHint` = false　`idempotentHint` = false　`openWorldHint` = false |
| 状态 | Implemented (Unreleased) |

## 1. 这个工具解决什么任务
"把 PLC 配置导出成 AML，给 TIA Portal 用""EPLAN 和 TIA 的硬件配置对一对"。代理把一个 PLC 配置项目导出为 AutomationML（`.aml`）或 PBF（`.pbf`），得到文件所在的目录、大小和 SHA-256。`eplan-tia-sync` Skill 用它取 EPLAN 一侧的数据。

以前只能经 `eplan_action_run`（需要 `actionRun` 开关、通用参数对象）调用同一个已验证条目 `plcservice/BUSDATAEXPORT`（ADR-0021 第 72 项，S26）。本工具是它的专用入口：参数只有格式和配置项目名，导出级流程、指纹核对和审计完全沿用 `eplan_action_run` 的导出路径。

## 2. 输入参数
| 参数 | 类型 | 必填 | 默认值 | 说明（写给模型看的） |
|---|---|---|---|---|
| `configuration` | string | 是 | — | PLC 配置项目名（EPLAN PLC 导航器里显示的名称）；写错时错误里列出项目中的全部配置项目 |
| `format` | `aml` / `pbf` | 否 | `aml` | `aml` 用转换器 `PlcDcAMLExchangerGeneral`，`pbf` 用 `PlcDcXMLExchangerUniversal` |
| `file_name` | string | 否 | `plc-data` | 只是文件名，规则同 `eplan_export_pdf`；扩展名按格式补上 |
| `project` | string | 否 | EPLAN 中选中的项目 | 项目名，或 `eplan_project_list` 返回的 `path` |

固定参数沿用白名单：`TYPE=BUSDATAEXPORT`、`OVERWRITE=0`、`LANGUAGE=de_DE`、`PROJECTNAME` 由 Host 填；`FORMAT` 和其他 `EXPORT*` 开关不开放。

## 3. 输出
```json
{
  "project": "Line1",
  "configuration": "PLC1",
  "format": "aml",
  "directory": "C:\\Users\\<user>\\EplanMcp\\exports\\Line1\\20261205T083000Z-k3f9q2\\",
  "file": { "path": "plc-data.aml", "bytes": 182344, "sha256": "…" },
  "projectChanged": false,
  "eplanMessages": [],
  "hint": "Import the file in TIA Portal (AML) or another engineering tool; the project was not changed."
}
```
- `projectChanged`：导出前后项目指纹（页数、功能、连接、电缆、端子、PLC 盒、部件引用数，`.edb` 文件大小和修改时间）不同。与 `eplan_action_run` 相同，此时本 Host 进程内禁用该条目，直到重启；`hint` 提示告诉工程师。
- 一行摘要：`Exported PLC data as AML; see 'directory'.`

## 4. 错误
| 错误码 | 什么时候发生 | 返回给模型的提示 |
|---|---|---|
| `INVALID_ARGUMENT` | 参数缺失或不合法；配置项目名不在目标项目中 | `metadata.violations`；配置项目名错误时 `metadata.candidates` 列出项目中的配置项目（最多 20 个） |
| `POLICY_DENIED` | 条目在本进程中已因指纹变化被禁用，或 EPLAN 主版本未验证 | 请工程师复核后重启 Host |
| `AUDIT_UNAVAILABLE` | 审计写不进去 | 已删除导出目录；请工程师检查审计目录 |
| `EPLAN_OPERATION_FAILED` | EPLAN 没有写出文件或文件为空 | 不保留任何文件 |
| `PROJECT_NOT_OPEN` 及连接与授权类错误 | 同 `eplan_project_list` | 同 `eplan_project_list` |

## 5. 实现要点
- Host：`PlcExportTools` 把参数组成白名单条目的参数对象，交给 `ActionRunCatalog.Check`（与 `eplan_action_run` 同一套校验），再走 `ActionExportBridge` + `ExportRunner`：预检 → Host 新建空目录 → Bridge 确认目录为空 → 静默执行 → 指纹核对 → 文件核对与 SHA-256。不需要 `actionRun` 开关，不走写审批。
- Bridge：`EplanActionRunner` 用 `PlcService.GetPLCConfigurationProjects` 核对配置项目名，不在时错误带 `candidates`。
- 审计：每次调用记一条 `action_run` 类型记录，`tool` 为 `eplan_export_plc`。

## 6. 写操作专项
不改项目；只在 Host 新建的导出目录写一个文件。S26 观察到 AML 导出后目标项目文件指纹变化、原因未核实，所以保留指纹核对和禁用机制，结果用 `projectChanged` 明示。

## 7. 测试
- Medium：契约快照、描述预算、用法文档；参数校验。
- Large / 实机：`EES_plc_tags_tia` 副本上导出 AML 和 PBF 各一次，核对文件非空、`projectChanged` 与 S26 一致，错误的配置项目名返回候选（待实机验证，见 large-pending）。
