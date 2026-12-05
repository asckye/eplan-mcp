# 工具规格：`eplan_project_update`

| 项 | 内容 |
|---|---|
| 工具名 | `eplan_project_update` |
| 所属分组 / Profile | `project` / `full` |
| 安全级别 | Write |
| MCP 注解 | `readOnlyHint` = false　`destructiveHint` = false　`idempotentHint` = true　`openWorldHint` = false |
| 状态 | Implemented (v0.5.1) |

## 1. 这个工具解决什么任务
填封面和标题栏：公司、地址、项目描述、创建者等，以及环境条件、热设计的电压和频率、模板自定义的项目属性。这些字段来自项目属性，决策见 [ADR-0052](../adr/0052-write-title-block-project-properties.md)。

## 2. 输入参数
| 参数 | 类型 | 必填 | 默认值 | 说明（写给模型看的） |
|---|---|---|---|---|
| `project` | string | 是 | — | 项目名，或 `eplan_project_list` 返回的 `path` |
| `properties` | array，1–50 项 | 是 | — | 每项 `{id 或 name, value}`，同一属性只能出现一次 |
| `translate` | boolean | 否 | false | 多语言属性只给一种语言时，按翻译库补其他语言 |
| `dry_run` | boolean | 否 | true | 省略或 true 只预览；执行须显式 false |

`id` 只能是下面 89 项（全量清单见 `ProjectWritableProperties.Kinds` 与 `eplan_tool_usage`），其他项目属性返回 `POLICY_DENIED`。来源是 2026-12-05 对 Project 全部 705 个属性的逐项摸查（ADR-0052 修订记录）：

| ID | 名称 | 类型 |
|---|---|---|
| 10011、10014 | 项目描述、代理 | 多语言 |
| 10013、10015–10017、10020、10025 | 项目编号、公司名称、公司地址 1/2、创建者、项目负责人 | 文本 |
| 10030–10038 | 制作、项目类型、安装地点、部件特征、环境条件、位置、规范、防护等级、外壳 | 多语言 |
| 10039–10042 | 馈电、进线、控制电压、生产日期 | 文本 |
| 10100–10116 | 客户：简称、称谓、名称 1–3、街道、邮箱、邮编、城市、国家、电话、传真、电子邮件、邮箱邮编、地区、全称、客户号 | 文本 |
| 10117 | 客户：描述 | 多语言 |
| 10130–10146、10147 | 最终客户：同上各字段、描述 | 文本、多语言 |
| 10230–10246、10247 | 创建者：同上各字段、描述 | 文本、多语言 |
| 10160、10162 | 批准人、审核人 | 文本 |
| 10026、10028、10161、10163 | 项目结束、项目开始、批准日期、审核日期 | 日期 |
| 10310、10311 | 热设计：电压、频率 | 整数代码 |
| 10312 | 热设计：同时系数 | 小数 |
| 10950–10954 | AutomationML：公司、工厂、建筑、装置、区域 | 文本 |

日期只收严格的 `YYYY-MM-DD`（前后空格忽略），空串清除；读回也按这个格式。10312 收合法小数（点或逗号作小数点，不收指数写法），按不变区域格式存（如 `0.75`）。附加字段 10901（带索引的多语言）本次不开放，工具不加 `index` 参数。

10310、10311 在 EPLAN 里存整数代码（XML：`System.Int64`），对话框显示成文字。`value` 收代码或已知的显示文字（空格、大小写不计）：

| ID | 代码 | 对话框显示 |
|---|---|---|
| 10310 | 5 | 230 V |
| 10311 | 1 | 50 Hz |

官方帮助（`cabinetgui_h_verlustleistungberechnen`）只拿 230 V、50 Hz 作例子，没有公开代码表，API 也没有取选项列表的方法，所以上表只列虚拟机对话框上看到的（api-notes A175）。其他代码直接给数字：规划时由 EPLAN 自己的属性定义（`PropertyDefinition.ValidateValue`）判断收不收（日期和 10312 也一样），不收就是 `INVALID_ARGUMENT`，什么都不写。不在表里的文字也是 `INVALID_ARGUMENT`。预览的 `oldValue`/`newValue` 带上含义（如 `5 (230 V)`），`eplan_project_get` 详细结果里这两项有 `label`。

用户自定义的项目属性（模板带的，如 `[EES] 版本`、`EPLAN PLC 回路`、`ESS.Project.Control_Voltage`）用 `name` 按识别名写：项目里定义了的都能写，不限前缀。识别名取 `eplan_project_get` 详细结果的 `identifyingName`（那里的 `name` 是显示名，写入用不上）。定义类型是文本的按单语言写，多语言的按多语言写（A106）。定义标了界面只读（`GUIReadOnly`）、不再使用（`DoNotUse`）或已过时的，以及类型不是文本或多语言的，返回 `POLICY_DENIED` 并说明原因，什么都不写。项目里没有这个识别名返回 `INVALID_ARGUMENT`。

`value` 最长 500 字符，不含控制字符，空串表示清除。多语言属性也接受 `zh_CN@文字;en_US@text;`。

## 3. 输出
`{project, execution, dryRun, fingerprint, changes, undo, recovered, hint}`。`changes` 只列值会变的属性；值都相同时不写入，`execution` 为 `not_started`。

## 4. 错误
| reason | 情形 | execution |
|---|---|---|
| POLICY_DENIED | id 不在清单上，或 id、name 都没给；自定义属性只读、不再使用或不是文本 | not_started |
| INVALID_ARGUMENT | 值超长、含控制字符、重复 id，文本属性传了多语言写法，代码属性给了未知文字或 EPLAN 不收的代码，日期不是 `YYYY-MM-DD`，10312 不是小数，识别名不可用或项目里没有 | not_started |
| PLAN_STALE | 预览之后属性变了，重新预览 | not_started |
| EPLAN_OPERATION_FAILED | EPLAN 拒绝写入，或读回不一致 | rolled_back |

## 5. 实现要点
走 `WritePipeline`：scratch 内自动写入，scratch 外由工程师审批。Bridge 在一个事务内写入、逐项读回，一次撤销。值的类型取自 EPLAN XML 的 `ProjectPropertyList`。

字段可能含客户名称和地址，只留在项目里；测试和文档不用真实客户数据。

## 6. 测试
Small：清单之外的 id、重复 id、文本属性传多语言、无变化不写入、指纹过期、读回不一致回滚；新加的创建者和环境条件 id；10310/10311 收代码和文字、未知文字和 EPLAN 拒收的代码在写入前报错、读回带 `label`；任意识别名可规划，不可用的识别名报错，EPLAN 拒写的自定义属性为 `POLICY_DENIED`；清单 89 项每项按类型取样值都能规划；日期、小数的合法与非法写法；10901 等封闭属性拒绝。Large：`ProjectUpdateTests` 在 LargeWrite 上写入、读回，一次撤销恢复。
