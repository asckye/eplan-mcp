# 架构决策记录（ADR）

记录难以回退、或者会长期影响项目的决策。格式见 [template.md](template.md)（基于 MADR），规则见[规范 18.3](https://github.com/asckye/engineering-standards/blob/v3.0/skills/general-engineering-standard/references/18-process-review-git.md#review-rfc)和[本项目的采用说明](../standards/README.md)。

- 编号从不复用。决策被推翻时，新写一份 ADR，并把旧的标为 `Superseded by ADR-XXXX`。
- 以 `Proposed` 状态随 brief 起草和评审，由项目负责人确认后改为 `Accepted`，经 `eng/scripts/local-gate.ps1` 本地关卡直接推送 main（冷却期已于 2026-10-20 取消）。Accepted 后修订按模板追加日期、原因及确认依据。

| 编号 | 标题 | 状态 | 门的类型 |
|---|---|---|---|
| [0001](0001-record-architecture-decisions.md) | 用 ADR 记录架构决策 | Accepted | 双向门 |
| [0002](0002-host-bridge-process-model.md) | 采用"进程外 Host + EPLAN 进程内 Bridge"的进程模型 | Accepted | 单向门 |
| [0003](0003-ipc-named-pipe-json-rpc.md) | Host 与 Bridge 之间使用命名管道上的 JSON-RPC 2.0 | Accepted（实例发现与握手密钥部分被 0008 取代） | 双向门（协议有版本号） |
| [0004](0004-runtimes-and-target-frameworks.md) | 运行时：Host 用 .NET 10，Bridge 用 net481，契约用 netstandard2.0 | Accepted | 单向门 |
| [0005](0005-safety-model.md) | 安全模型：分级、策略引擎、审批、事务、审计 | Accepted | 单向门 |
| [0006](0006-tool-surface-design.md) | 工具面：面向任务、资源命名、显式注解、结构化输出、Profile | Accepted | 单向门（工具契约发布后难以更改） |
| [0007](0007-licensing-and-distribution.md) | 授权与分发：0.x 阶段发布未签名插件，构建预留 EADN 签名开关 | Accepted | 双向门 |
| [0008](0008-data-locations-and-instance-discovery.md) | 数据目录移出 %LOCALAPPDATA%，实例发现改用命名管道枚举 | Accepted | 双向门（1.0 前） |
| [0009](0009-supported-eplan-versions.md) | 支持 EPLAN 2024–2027，用一份 net481 插件构建；2022、2023 暂不支持 | Accepted | 双向门 |
| [0010](0010-write-outcomes.md) | 写操作结果使用封闭的执行状态，中断后向 Bridge 查询结果 | Accepted | 单向门（写工具发布后） |
| [0011](0011-approval-out-of-band.md) | 审批只经工程师独立操作的窗口（EPLAN 对话框、Workbench），不用 MCP elicitation | Accepted | 双向门（1.0 发布前） |
| [0012](0012-export-tier.md) | 导出工具按 Read 级处理，注解 `readOnlyHint: false`，文件只写进 Host 新建的导出目录 | Accepted | 双向门（1.0 发布前） |
| [0013](0013-destructive-backup.md) | Destructive 操作前用 `CopyProject` 的快照方式自动备份，备份失败就不执行 | Accepted | 单向门（Destructive 工具发布后） |
| [0014](0014-workbench-approval-channel.md) | Workbench 作为单独的进程，在每个用户、每个数据根目录一个的命名管道上接收 Host 的审批 | Accepted | 双向门（1.0 发布前） |
| [0015](0015-workbench-ui-stack.md) | Workbench 用 WinUI 3（Windows App SDK，未打包、自包含）实现 Fluent 2 界面 | Superseded by [0017](0017-workbench-wpf-tia-theme.md) | 双向门（第一版 Workbench 发布前） |
| [0016](0016-per-user-installer.md) | 只提供 ZIP，程序解压到短且固定的目录，数据与程序分开，插件只经 `eplanmcp install-addin` 注册 | Accepted | 单向门（第一个安装包发布后） |
| [0017](0017-workbench-wpf-tia-theme.md) | Workbench 改用 WPF（.NET 10），复用 TIA Workbench 的 Ant Design v5 主题，字体用 Maple Mono CN | Accepted | 双向门（第一版 Workbench 发布前） |
| [0018](0018-vm-http-transport.md) | EPLAN 在虚拟机、AI 客户端在宿主机时，虚拟机中的 Host 以 HTTP 提供 MCP，用共享密钥认证，防火墙只放行宿主机 | Accepted | 双向门（1.0 发布前） |
| [0019](0019-master-data-writes.md) | 部件库、翻译库的写入按 Destructive 处理：每次审批，先备份主数据，只支持文件型数据库 | Accepted | 单向门（写系统主数据的工具发布后） |
| [0020](0020-no-self-hosted-runner.md) | 不使用自托管 runner：实机测试在开发机上手动运行，插件在开发机上按标签构建后交给发布工作流 | Accepted（打包方式见 [0051](0051-build-release-packages-locally.md)） | 双向门 |
| [0021](0021-action-run-whitelist.md) | 用受控的 `eplan_action_run` 覆盖长尾的 EPLAN action：只执行随产品发布、经实机验证的白名单条目，按条目的级别走任务工具的流水线；默认关闭，只在 `full` 中 | Accepted | 单向门（白名单条目发布后） |
| [0022](0022-domain-toolsets.md) | 按领域把工具分成工具集，Profile 由工具集组成；支持工具列表变更通知的客户端可以按需加载工具集，其他客户端用固定的工具集 | Superseded by [0057](0057-discovery-profile-dispatch.md)（未实现） | 双向门（1.0 发布前） |
| [0023](0023-plan-approval-and-backup.md) | 组合计划一次审批（带差异预览）、开始前备份一次、每步一个事务，计划级结果增加 `partially_committed` | Accepted | 单向门（计划工具发布后） |
| [0024](0024-pack-trust-and-container.md) | 工程包按不可信输入处理：只含数据，安装前校验容器，安装后不可变，放在数据根目录；企业资源只按配置文件中的根目录和哈希引用 | Accepted | 单向门（第一批 `.eplanpack` 交换出去后） |
| [0025](0025-code-plugin-worker.md) | 算法插件在单独的工作进程中运行，纯数据进、计划草稿出，按 Code 级默认关闭，列入允许列表后每次运行不再单独审批；`AssemblyLoadContext` 只用于加载依赖 | Accepted | 单向门（插件契约发布后） |
| [0026](0026-eplan-events-and-push.md) | Bridge 订阅经验证的 EPLAN 事件，在单独的订阅连接上把带序号的失效通知推给 Host；通知只用于缓存失效，从不作为写入的依据 | Accepted | 双向门（协议有能力声明） |
| [0027](0027-workbench-plan-review.md) | Workbench 的计划审阅与计划结果通知扩展为版本化协议（M6 第 2 阶段不依赖） | Proposed（暂缓；v2 外壳已发布，代码整理后再定） | 单向门（改变 Workbench IPC 合同） |
| [0028](0028-plan-record-format.md) | 计划以版本化的不可变定义加原子替换的状态记录落盘（`state\plans\`），规范 SHA-256，可执行 24 小时、保留 30 天 | Accepted | 单向门（新增落盘格式） |
| [0029](0029-phase3-engineering-records.md) | 采用版本化的配置、模块、规则与工程计划证据格式 | Accepted | 单向门（新增落盘格式） |
| [0030](0030-action-catalog-tiers.md) | EPLAN action 分三级：已验证条目照旧，全部 action 只读可查，未验证 action 只在 scratch 中逐次审批后执行，并批量自动验证 | Accepted | 单向门（未验证执行发布后） |
| [0031](0031-private-extension-modules.md) | 私有扩展模块在单独的工作进程中运行，经清单与哈希注册，只能经现有操作和审批流水线写入，默认关闭 | Accepted | 单向门（扩展契约发布后） |
| [0032](0032-generic-api-layer.md) | EPLAN API 以通用层加专用工具补齐：对象类型通用读、白名单写，全部操作层与 action 只读目录加分级执行，批量实机验证 | Accepted | 单向门（通用读写与分级执行契约发布后） |
| [0033](0033-api-try-object-handles.md) | `eplan_api_try` 引入短期对象句柄，覆盖只能由返回值得到的对象 | Accepted（2026-11-01） | 双向门 |
| [0034](0034-workbench-visual-apple-principles.md) | Workbench 视觉改用 v2 设计，技术栈沿用 ADR-0017 | Accepted | 双向门 |
| [0035](0035-destructive-approval-default-reject.md) | 破坏性操作审批默认拒绝，批准需输入确认 | Accepted | 双向门 |
| [0036](0036-settings-and-schemes.md) | 为设置与方案调用建立全局作用域审批及备份恢复边界 | Accepted | 单向门 |
| [0037](0037-interactive-and-session-state.md) | 为交互与会话状态调用建立隔离、恢复和模态取消边界 | Accepted | 单向门 |
| [0038](0038-banned-symbol-adapters.md) | 以逐符号写适配器审阅禁用 API，保留禁止表默认约束 | Accepted | 单向门 |
| [0039](0039-internal-api-boundary.md) | 对 internal 签名先审阅公开契约，禁止反射和裸指针绕过 | Accepted | 单向门 |
| [0040](0040-deprecated-api-boundary.md) | 对 deprecated 重载采用非弃用路径优先与逐签名例外 | Accepted | 单向门 |
| [0041](0041-not-applicable-signatures.md) | 对 not_applicable 签名区分协议适配与架构边界 | Accepted | 单向门 |
| [0042](0042-external-path-grants.md) | 对导入导出根目录外资源采用人工路径授权与受控副本 | Accepted | 单向门 |
| [0043](0043-licensing-operations.md) | 对授权 API 采用只读优先、隔离占用与凭据禁止边界 | Accepted | 单向门 |
| [0044](0044-network-operations.md) | 对网络调用采用隔离端点、数据清单与不可撤回审批 | Accepted | 单向门 |
| [0045](0045-printing-operations.md) | 对打印调用采用虚拟队列优先与物理输出逐次确认 | Accepted | 单向门 |
| [0046](0046-readback-deviation-warnings.md) | 对绘图写入后的非安全读回偏差采用提交加警告，不再整体撤销 | Accepted | 单向门 |
| [0047](0047-plugin-libraries.md) | 采用按种类组织的工程包作为插件，从内置库和登记的本地或共享目录库安装，按全局、项目、柜体作用域启用 | Accepted | 单向门 |
| [0048](0048-local-gate-is-the-merge-gate.md) | 采用本地关卡作为权威合并门，直接推送 main，CI 非阻塞 | Accepted | 双向门 |
| [0049](0049-write-tools-preview-by-default.md) | 写入工具默认只预览，执行须显式 `dry_run: false`（MCP-23） | Accepted | 单向门 |
| [0050](0050-bridge-frames-reject-unknown-members.md) | Bridge 管道消息拒绝未知字段和重复字段（SEC-14） | Accepted | 单向门 |
| [0051](0051-build-release-packages-locally.md) | 发布包在开发机上打包，不经发布工作流 | Accepted | 双向门 |
| [0052](0052-write-title-block-project-properties.md) | 用 `eplan_project_update` 写标题栏用到的项目属性 | Accepted | 双向门 |
| [0053](0053-mcp-standard-exceptions.md) | 采用 MCP 服务规范 0.2，登记 MUST 例外和待改项 | Accepted | 双向门 |
| [0054](0054-api-try-master-data-handles.md) | 通用入口的主数据句柄：读不限库，写只在当前配置为 scratch 文件副本时开放 | Accepted | 单向门 |
| [0055](0055-api-try-field-handle-roots.md) | 通用入口把公开实例字段也当作句柄来源，只读不写 | Accepted | 双向门 |
| [0056](0056-api-try-keyed-chain-steps.md) | 通用入口的句柄链接受按键取值的一步，工具类按名单作为根 | Accepted | 双向门 |
| [0057](0057-discovery-profile-dispatch.md) | discovery Profile 用按安全级别分开的两个分发工具调用其余工具 | Accepted | 双向门 |
| [0058](0058-eplan-lifecycle-tools.md) | Host 可以启动、关闭和重启本机的 EPLAN，关闭只在打开的项目都在 scratch 时自动进行 | Accepted | 双向门 |
| [0059](0059-operation-layer-remaining-categories.md) | 操作层余下三类按档开放：带部件的项目对象、部件库副本和系统主数据、锁定与冻结 | Accepted | 双向门 |
| [0060](0060-per-version-bridge-builds.md) | 每个支持的 EPLAN 版本各构建一份插件（修订 ADR-0009 的“一份构建”） | Accepted | 双向门 |
| [0061](0061-auto-allow-ordinary-writes.md) | 工程师可以关闭普通写入的审批：`writesOutsideScratch` 增加 `allow`（修订 ADR-0005） | Accepted | 单向门 |
| [0062](0062-vm-http-without-shared-key.md) | 虚拟机 HTTP 不再用共享密钥，由只放行宿主机的防火墙规则加 Host 头和 Origin 校验把关（修订 ADR-0018） | Accepted | 单向门 |
| [0063](0063-eplan-window-watch.md) | Host 看守 EPLAN 的窗口：名单内的无害窗口自动关闭，其余如实报告 | Accepted（2026-11-21） | 单向门 |
| [0064](0064-approval-target-fields.md) | 审批问题带上结构化的目标和动作，破坏性确认改为输入目标标识（落实 ADR-0035 第 2 条） | Accepted（2026-11-21） | 双向门 |
| [0065](0065-workbench-as-host-client.md) | Workbench 作为 Host 的一个客户端，读取项目数据并执行工程师发起的操作 | Accepted（2026-11-21） | 双向门 |
| [0066](0066-manual-update-check.md) | Workbench 只在工程师点击时检查更新，只读版本号，不下载 | Accepted（2026-11-21） | 双向门 |
| [0067](0067-vm-connection-mcp-address-only.md) | 虚拟机连接只需 MCP 地址：防火墙放行本地子网，服务不绑定 EPLAN 进程 | Accepted（2026-11-21） | 单向门（安全面） |
| [0068](0068-mcp-prompts-and-engineering-skills.md) | 用 MCP Prompts 和随插件分发的 Skills 提供工程场景入口（审图、按标准画图、BOM 体检、PLC I/O 核对） | Accepted | 双向门 |
| [0069](0069-circuit-trace-semantics.md) | 电路追踪 `eplan_circuit_trace` 的遍历语义（按连接点名推断触点和主极，标 inferred） | Accepted |
| [0070](0070-model-agnostic-drawing-guide-and-style-layers.md) | 任何模型都能读到的画图参考（`eplan_drawing_guide_get` 与 `eplanmcp://drawing` 资源）、45 个工具的 `drawing` 档位、只管风格的 `personal` 配置层 | Accepted（2026-12-05） | 双向门 |
| [0071](0071-circuit-blocks.md) | 用一个工具 `eplan_circuit_create` 一次画出电位分配页和电机回路（单事务、部件必填、默认值全走插件配置） | Accepted（2026-12-05） | 双向门 |
