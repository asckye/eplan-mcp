# 工具规格：`eplan_pack_style_set`

| 项 | 内容 |
|---|---|
| 工具名 | `eplan_pack_style_set` |
| 所属分组 / Profile | `pack` / `full` |
| 安全级别 | Write（只写 EplanMcp 自己的数据） |
| MCP 注解 | `readOnlyHint` = false　`destructiveHint` = false　`idempotentHint` = true　`openWorldHint` = false |
| 状态 | Implemented (Unreleased) |

## 1. 这个工具解决什么任务
"把我们公司的画法存下来""以后按我的习惯画"。`profile-from-project` Skill 从老项目抽样得出风格对照表，工程师确认后，用本工具把公司或个人的风格值写进一个开发包，再用 `eplan_pack_build` 冻结版本、`eplan_pack_enable` 启用（ADR-0070）。

## 2. 输入参数
| 参数 | 类型 | 必填 | 默认值 | 说明（写给模型看的） |
|---|---|---|---|---|
| `pack` | string | 是 | — | 开发包 id，不存在时创建 |
| `layer` | `company` / `personal` | 是 | — | 写进哪一层 |
| `settings` | object | 是 | — | `style.*` 键到值，1–50 个；键见 `eplan_drawing_guide_get` 的 `topic=style` |
| `name` | string | 否 | 包 id | 新包的名称 |

## 3. 输出
```json
{ "pack": "acme.style", "layer": "company", "settings": 2, "created": true, "changed": true, "digest": "sha256:...", "hint": "Build it with eplan_pack_build ..." }
```
- 每次调用替换包里原来的风格层（`config_layer/style`），并写入与 iec-base 完全相同的 `config_schema/style`，合并时两者不冲突。
- 同样的内容再调用一次：`changed` = false。

## 4. 错误
| 错误码 | 什么时候发生 | 返回给模型的提示 |
|---|---|---|
| `INVALID_ARGUMENT` | 包 id 不合法；`layer` 不在枚举里；`settings` 不是 1–50 个键的对象，或含非风格键 | `metadata.violations` 列出全部问题和可用的键 |
| `PACK_INVALID` | 值不符合 schema（类型、范围、枚举），或开发包本身检查不过 | `metadata.problems` 给出位置 |
| `TIMEOUT`（可重试） | 另一个 EplanMcp 正在改这个包 | 稍后再调用 |

## 5. 实现要点
- `DevPackStore.SetStyleAsync` 在包锁内写两个知识文档，并把 `configuration.company` 或 `configuration.personal` 设为 `{ "id": "style", "resources": ["knowledge/config_layer/style.json"] }`；换层时清掉另一层的 `style` 槽位。
- `personal` 层由 `ConfigValidator` 限制为只给 `style.*` 键的 `default`，不能给 `constraint`；它不能覆盖或放宽规则插件的检查和安全策略。
- 风格值既不是审图规则，也不是 `review.layout.*`，所以"未签核插件只在 scratch 项目生效"的限制不适用：构建并启用后对所有项目生效。
- 写审计日志（started / committed / failed），不碰 EPLAN。

## 6. 测试
Small：参数校验、个人层只接受风格键、建包后 `PluginResolver` 看到个人层覆盖公司层、非 scratch 项目也生效。无需 Large。
