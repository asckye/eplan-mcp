# 工具规格：`eplan_circuit_trace`

| 项 | 内容 |
|---|---|
| 工具名 | `eplan_circuit_trace` |
| 所属分组 / Profile | `connection` / `full` |
| 安全级别 | Read |
| MCP 注解 | `readOnlyHint` = true　`destructiveHint` = false　`idempotentHint` = true　`openWorldHint` = false |
| 状态 | Implemented (Unreleased) |

## 1. 这个工具解决什么任务
"PLC 输入 I0.0 经过哪些端子、跨了哪几页、最后接到哪个按钮？""这台电机的主回路从哪个断路器来？"以前要代理按设备一次次调 `eplan_connection_list`，再自己按中断点名字去别的页找对端，步数多、容易漏页。本工具在 Bridge 里一次读完项目连接，沿电路走到底，返回一棵节点树。

## 2. 输入参数
| 参数 | 类型 | 必填 | 默认值 | 说明（写给模型看的） |
|---|---|---|---|---|
| `device` | string | 是 | — | 设备或端子标识（完整或页面显示形式），或 `eplan_plc_get` 列出的 PLC 通道名 |
| `pin` | string | 否 | 全部连接点 | 只从一个连接点出发 |
| `mode` | `signal` / `supply` / `both` | 否 | `signal` | 跨哪类器件内部连接，见第 5 节 |
| `max_hops` | integer，1–100 | 否 | 20 | 离起点最多几跳 |
| `max_nodes` | integer，1–2000 | 否 | 200 | 最多几个节点 |
| `project` | string | 否 | 选中的项目 | 项目名或路径 |

## 3. 输出
```json
{
  "project": "Line1",
  "device": "=A1-KF1:I0.0",
  "mode": "signal",
  "nodes": [
    { "id": "=A1-KF1:I0.0|", "kind": "pin", "device": "=A1-KF1:I0.0", "pin": "", "page": "=A1/2", "hops": 0, "via": null },
    { "id": "=A1-XD1:1|2", "kind": "pin", "device": "=A1-XD1:1", "pin": "2", "page": "=A1/2", "hops": 1, "via": "=A1-KF1:I0.0|" }
  ],
  "edges": [ { "from": "=A1-KF1:I0.0|", "to": "=A1-XD1:1|2", "kind": "wire", "page": "=A1/2" } ],
  "pages": ["=A1/2", "=A1/1"],
  "unresolved": [],
  "truncated": null,
  "hint": null
}
```
- `nodes` 按广度优先排列，每个节点的 `via` 是到达它的上一个节点，合起来是一棵树；`hops` 是离起点的跳数。
- `edges` 的 `kind`：`wire`（导线或电缆芯线，`core` 为芯线标识）、`interruption`（同名中断点之间）、`terminal`（端子两侧）、`device`（触点或主极两端，`inferred` = true）。
- `unresolved`：`orphan_interruption`（全项目没有同名对端的中断点）、`open_wire`（导线有一端空着）。
- `truncated`：`max_hops` / `max_nodes` 是遍历在限值处停下；`size` 是结果超出 token 预算后先删边、再删节点。
- 一行摘要只给数量：`Traced 12 nodes on 3 pages, 1 open end.`

## 4. 错误
| 错误码 | 什么时候发生 | 返回给模型的提示 |
|---|---|---|
| `INVALID_ARGUMENT` | `device` 缺失、`mode` 不在枚举里、`max_hops` / `max_nodes` 越界 | `metadata.violations` 列出全部问题 |
| `DEVICE_NOT_FOUND` | 没有连接端点或设备叫这个名字 | 提示用 `eplan_device_list` 的 `tag_contains`，或 `eplan_plc_get` 查通道名 |
| `AMBIGUOUS_NAME` | 显示标识在多个结构下都有 | 传 `metadata.candidates` 之一 |
| `PROJECT_NOT_OPEN` 及连接与授权类错误 | 同 `eplan_project_list` | 同 `eplan_project_list` |

## 5. 实现要点
- 一次读全项目：`IConnectionReader.ReadConnections(path, null, null)`，端子功能名取自 `ReadFunctions(path, null, "Terminal")`。之后的遍历（`CircuitTrace.Run`）在 Bridge.Core 中纯内存完成，可以 Small 测试。
- 中断点端点：连接的一端是中断点（没有连接点）时，适配层把它记为 `InterruptionPointPlanning.Endpoint(页, 名)`；同名的所有中断点互相连通（不区分页），`eplan_connection_list` 的输出不变。
- 起点解析：先按连接端点名精确匹配（PLC 通道、端子），再按主功能完整标识，最后按显示标识（`DeviceTags.FindByShownTag`）。
- 器件内部连接按连接点名推断（ADR-0069），一律标 `inferred`：
  - 端子：所有连接点互通，三种模式都跨。
  - `supply`：单个数字的主极按 1/2、3/4、5/6 成对；`L1/T1`、`1L1/2T1` 按相号成对。
  - `signal`：两位数的辅助触点按十位分组（13/14、21/22、11/12/14 全通）。
  - 线圈 A1/A2 和其他名字不跨。
- 每条边只记一次（环路不重复），遍历在 `max_hops`、`max_nodes` 处停下并标明。

## 6. 写操作专项
不适用。

## 7. 测试
- Small：`CircuitTraceTests`（跨页中断点、端子、主极只在 supply 跨、三种极名写法、辅助触点只在 signal 跨、转换触点、线圈不跨、孤立中断点与空端、环路、`max_hops`、`max_nodes`、无 `pin` 起点与芯线）；`CircuitTraceOperationTests`（显示标识、PLC 通道起点、参数错误、找不到设备）。
- Medium：Host 契约快照、描述预算、用法文档。
- Large：`EES_stacking_iec` 副本上从一个 PLC 输入通道追踪，核对跨页数和终点（待实机验证，见 large-pending）。
