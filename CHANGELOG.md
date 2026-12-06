# Changelog

本文件记录所有面向用户的变更，格式遵循 [Keep a Changelog 1.1.0](https://keepachangelog.com/zh-CN/1.1.0/)，版本号遵循 [Semantic Versioning 2.0.0](https://semver.org/lang/zh-CN/)。
对本项目而言，"公共 API" 指 MCP 工具契约（名称、参数、返回结构、安全注解）和配置文件格式，破坏性变更的定义见 [规范开发流程条款](https://github.com/asckye/engineering-standards/blob/v3.0/skills/general-engineering-standard/references/15-build-release.md#build-release)。

## [Unreleased]

### 新增

- 新只读工具 `eplan_circuit_trace`（只在 `full` 档位）：从设备、端子或 PLC 通道出发，沿导线、电缆芯线、端子和同名中断点跨页追踪电路，返回节点树、边、经过的页和开放端点。`signal` 模式另跨辅助触点，`supply` 跨主极，按连接点名推断并标 `inferred`。新动作词 `trace`；语义见 ADR-0069。
- 新导出工具 `eplan_export_plc`（只在 `full` 档位）：把 PLC 配置项目导出为 AutomationML（`.aml`，给 TIA Portal）或 PBF，写进服务器新建的导出目录，不覆盖文件、不需要审批。用的是 `eplan_action_run` 已验证的 `plcservice/BUSDATAEXPORT`，但不需要打开 `actionRun` 开关；配置项目名写错时错误列出全部候选（`eplan_action_run` 同样受益）。
- Claude Code 插件新增 Skill `eplan-tia-sync`：EPLAN 一侧用 `eplan_plc_get` 和 `eplan_export_plc` 的 AML，TIA Portal 一侧用 TIA MCP 服务器的设备树、I/O 地址、变量表和设备 AML，按机架槽位、订货号、地址、符号和注释逐项比对，给出差异清单和两侧的修改建议；只读，修改须工程师批准后由各自的工具执行。
- `eplan_page_review` 的 `layout_aesthetics` 按 12 个官方 EES 项目的 170 张原理图页校准（api-notes A174）：默认阈值改为内容宽度 25%、文字间隙 0.1 mm（偏离仍为 30%）；`row_alignment` 只提示"单个设备离一行（至少两个同类设备）恰好一个栅格"，端子、PLC 连接点等连接类对象不再查。官方页上的提示率从约 40% 降到 3.5%，仍是 0 个 error。`schematic-drawing` Skill 的针脚速查补上官方页统计出的变体和针脚（A173），并在本机有 `%USERPROFILE%\EplanMcp\benchmarks\` 时先看对应的官方样页图片。
- 任何 MCP 客户端都能读到画图参考（ADR-0070）：新只读工具 `eplan_drawing_guide_get`（不带参数只给目录；`rules` 按节返回，`ledgers`、`symbol_pins`、`anti_patterns` 给整份参考，`style` 给项目解析后的作图风格和每个值来自哪一层），同样内容的资源 `eplanmcp://drawing/...`。
- 新工具档位 `serve --profile drawing`：`core` 加画图参考、PLC、结构标识、检查和规则插件查询/安装/启用，共 45 个工具，带画图资源和 `schematic_drawing`、`plc_io_check` 两个 Prompt；虚拟机 HTTP 端点用 `--profile` 或 `config.json` 的 `httpProfile` 选档位。Prompts 改为在任何提供其全部工具的档位可用，规则引用改为 `eplan_drawing_guide_get`。
- 作图风格配置：iec-base 升为 1.1.0，`config_schema/defaults` 新增 6 个 `style.*` 键，默认值即官方 EES 的做法；配置层新增 `personal`（个人，排在公司之后、柜体类型之前），只能给 `style.*` 键的默认值，不能改规则检查和安全策略。新工具 `eplan_pack_style_set`（只在 `full` 档位）把公司或个人风格写进开发包，经 `eplan_pack_build` 和 `eplan_pack_enable` 启用后对所有项目生效。
- Claude Code 插件新增 Skill `profile-from-project`：按页面类型分层抽样代表页，产出风格对照表，工程师确认后打包成风格插件；`schematic-drawing` 改为先读项目风格、先模仿同项目同类页。
- `eplan_page_review` 新增三项"去 AI 味"检测（只出 warning 或 info，不影响 error 计数）：`blank_black_box`（没有部件、盒内只有设备端子的黑盒；标识字母码属于电机、开关、指示灯、继电器、断路器、熔断器、端子等有标准符号的器件为 warning，`PH` 显示屏和其他设备为 info；字母码体系取 `style.letter_codes`）、`decoration`（原理图页绘图区里的大标题 `title_text` 和免责/装饰框 `note_frame`，只看打印图层，阈值插件键 `review.layout.title_text_height_mm`、`review.layout.frame_area_percent`）、`duplicate_plc_comment`（同页不同通道的 PLC 点注释相同；同一通道或地址的点、备用、电源名和空注释不算；占位写法为 warning，其他为 info）
- 作图风格配置：iec-base 升为 1.2.0，新增 10 个 `style.*` 键，供下一步的回路积木 `eplan_circuit_create`（ADR-0071）使用：分配端子两排的 y、QUATTRO 首端子和其余端子的符号、分配端子/动力端子/PE 端子部件、动力线截面、电机保护方式（电机保护开关，或断路器加热继电器）和现场位置。部件键没有默认值（缺部件时积木会拒绝，不会画成不挂部件的符号），其余默认值取官方 EES 的做法。
- 新写入工具 `eplan_circuit_create`（`drawing` 和 `full` 档位，`drawing` 档上限因此升为 46）：一次调用、一个撤销步骤画出电位分配块（QUATTRO 两排端子，照负责人认可的 =GAB 页每列一个端子、跳线画成连线；命名的出线中断点，标签竖排；两排都从左侧进线，避开图框、全部 autoconnect 断点先于唯一一次生成）；部件必填，缺省值来自插件；目标列被占用时预览就拒绝；生成后若有连线越过两排之间的断点就整体回滚；画完自动审图一次，只汇总、不回滚。`motor_feeder` 规划器已就绪，执行要等 VM 上验证部件放置的符号事实，现在返回 `CAPABILITY_MISSING`（ADR-0071）。

### 变更

- Workbench 用正式的应用图标（16–256 px 多尺寸 `.ico`）：程序文件、任务栏、Alt+Tab、标题栏和托盘都是同一个图标。托盘图标按系统小图标尺寸取对应的帧；有待审批的问题时角标在右下角，带浅色描边，16–20 px 只画圆点（数字看不清还会盖住图标），24 px 起显示数字，提示文字照旧写明数量。
- 评测：按国家标准画图的题目改用内置规则插件（模型自己用 `eplan_pack_install` 安装，运行时不再需要 `--install-pack`），新增 NOM-001-SEDE 题。

### 修复

- 经虚拟机 HTTP 端点调用时，`eplan_object_find`、`eplan_object_get` 和 `eplan_property_get` 的续读游标总是报"无效"：无状态 HTTP 为每个请求新建会话，按会话生成的签名密钥每次都不同。HTTP 端点现在用一个 Host 级密钥签名，游标仍绑定查询并在十分钟后过期。`eplan_object_find` 截断时摘要会提示用 `nextCursor` 续读（drawing-rules 记录的"约 36 条截断且不能续读"即此问题）。
- `eplan_connection_create` 在 `generate: true` 时把页面上已有的 `autoconnect_break`（`SPECIAL/ACBP`）当作断点：不再预测连到它或穿过它的自动连线，也不再把它两侧的引脚算作连通。以前在两排端子之间已放了断点的页上，于出线端放中断点会预测出两排之间的竖线，EPLAN 实际不画，于是整次写入回滚（2026-12-05 报告）。预测与实际不一致仍然回滚。

## [1.2.0] - 2026-12-04

### 新增

- 4 个 MCP Prompts（只在 `full` 档位）：`project_review` 审图、`schematic_drawing` 按标准画图、`bom_readiness` BOM 体检、`plc_io_check` PLC I/O 核对，参数为项目名、范围和规则插件。工具契约不变，见 [docs/tools/prompts.md](docs/tools/prompts.md) 和 ADR-0068（2026-12-04 接受）。
- Claude Code 插件新增 5 个工程 Skill：`schematic-drawing`（先给四张全机账本、精做一张代表页并审图到干净再批量展开，附针脚变体速查和"去 AI 味"禁令）、`project-review`、`plc-io-engineering`、`bom-readiness`、`eplan-api-cookbook`（只收 api-notes 和 data-relationships 里有出处的事实）；每个 Skill 带中文触发词和中文摘要。其他代理可用 `npx skills add asckye/eplan-mcp` 安装同一批 Skill。
- `eplan_page_review` 新增"去 AI 味"检查（项目负责人 2026-12-04）：`filler_text`（"其余详见""省略""TBD"、省略号结尾等代替画图的文字，warning；整段只是"待定"/"TBD"的未选型占位按 drawing-rules 第 3 节允许，只出 info）；`interruption_pairing` 增加 `orphan_interruption`（全项目没有同名对端的中断点，warning，建议补对端或改名，项目外设备才画黑盒）；新检查 `layout_aesthetics` 只出 info：`content_balance`（内容挤在绘图区一侧的窄条里）、`row_alignment`（同类设备错开一个栅格）、`text_crowding`（自由文字贴着符号）。阈值可由规则插件的 `review.layout.content_width_percent`、`centroid_offset_percent`、`text_clearance_mm` 设定。`checks` 枚举只增加两个值；没有新的 error，官方回归集要求不变。
- `eplan_placement_edit` 新操作 `set_main_function`：设定或取消功能的主功能，以前只能用每次审批的 `eplan_api_try`。`eplan_report_configure` 新参数 `single_line_cross_references`：多线页是否显示指向单线页的交叉引用。两者都是普通写入。
- 内置规则插件新增三套已签核（2026-11-10）的导线颜色规则：`gb-t-5226-1`（GB/T 5226.1-2019，6 条）、`nfpa-79`（NFPA 79:2024，8 条）、`nom-001-sede`（NOM-001-SEDE-2012，4 条，墨西哥项目与 `nfpa-79` 一起用）。以前放在单独的插件库里，要另外添加；签核记录见 `docs/process/rule-pack-signoff-gb-nfpa.md`。另加公司作图配置的空白模板 `docs/templates/company-drawing-profile.example.md` 和 EES 官方约定的整理（`docs/eplan/ees-conventions.md`、`official-projects-survey.md`）。

### 变更

- “普通写入人工审批”开关改为“写入人工审批”：关闭后所有写入都不再询问，Destructive、部件库和未验证的写入（`eplan_api_try`）也一样（项目负责人 2026-12-03 决定，ADR-0061 修订）。以前打开开关后，常用的 `eplan_placement_edit`、renumber、`eplan_project_open` 等仍然逐次审批。备份、`deny` 和策略拒绝照常生效，解除写入暂停仍要确认。
- 批准 Destructive 写入不再要求输入页号、个数或项目名，按一次动作按钮即可；拒绝仍是主要按钮，回车仍是拒绝（ADR-0035 修订）。
- Workbench 会发现没有加载 EplanMcp 插件的 EPLAN（项目负责人 2026-12-04 决定）。它从 EPLAN 的命令行读出启动的是哪个变体：这个变体没有注册时立即提示，已注册但插件 3 分钟后仍没有加载时也提示。提示在环境检查页的横幅里，同时有 toast，窗口不在前台时改为托盘通知。点击“EPLAN 关闭后自动注册”，然后像平时一样关闭 EPLAN，Workbench 就只为这个变体注册。实际启动的变体一定有许可，所以不用猜要注册哪些变体。
- 没有勾选变体时，“一键注册插件”不再注册全部已安装的变体，改为注册有记录的变体和正在使用的变体；都没有时只注册 Electric P8（没有它时为 Pro Panel）。首次打开环境检查页时预先勾选这些变体。
- `addin-variants --format json` 的 schema 升到 2：增加 `registered` 和 `running`（每个运行的 EPLAN 的进程号、变体，以及插件是否已加载）。

### 修复

- 虚拟机实测（2026-12-04）发现的三处问题：
  - `eplan_placement_update`：直接放在端子连接点上的中断点和端子一起移动，以前默认设置下移不动（各自吸附到栅格后偏移不同，二者原有的重叠又被判为 R2），只能关掉吸附再改成只警告；现在全组只吸附一次，原有重叠不再算冲突。
  - `eplan_connection_create` 建电缆：`eplan_object_find` 给出的连线标识以前被当成过期（PLAN_STALE），只认 `eplan_connection_list` 的；现在两者都按连线对象号匹配。
  - `eplan_placement_delete` 删除已放置的端子排定义：以前把定义整个删掉，端子排连同说明文字和部件从导航器消失，端子留在页上；现在只从页上拿掉，定义变为未放置。
- 内置规则插件的工程师签核在构建时被丢掉：`iec-60204-1`、`iec-81346` 装上后显示为草稿，审 scratch 以外的项目会被拒绝。现在构建保留 `pack.json` 的 `signoff`。
- `install-addin` 遇到某个变体启动的 EPLAN 没有加载插件、留着没有关时，不再尝试后面的变体。这些变体标为“已跳过”（`left_open_before`），并写明是前面哪个变体留下了哪个 EPLAN。以前它们都报“EPLAN 正在运行，请先关闭所有 EPLAN”，而这个 EPLAN 是命令自己打开的。2026-12-04 在虚拟机上发现：没有许可的 CPM 停在授权窗口上，后面四个变体全部被拒绝。
- `eplan_device_update` 给电缆加或替换部件时，同一步里接着传部件数据，导线随即分配到部件的芯线上。以前要再单独调用一次 `update_from_parts`，漏掉时检查报“该设备使用的功能多于部件提供的功能”（实测项目 B WG3–WG7）。

## [1.1.0] - 2026-11-21

### 变更

- 虚拟机连接只需 MCP 地址（ADR-0067，负责人 2026-11-21 决定）：Workbench 的虚拟机面板去掉“宿主机 IPv4”和“EPLAN 实例”，只选虚拟机 IPv4 和端口，显示可复制的 `http://<虚拟机 IPv4>:<端口>/mcp`。防火墙规则改为放行**本地子网**（仍只放行当前 `eplanmcp.exe` 的这个端口、只在域和专用网络上生效），**同一子网里的其他电脑也能连上**，只在信任的私有网络中使用。`serve --http` 不带 `--process` 时不再要求恰好一个 EPLAN 在运行，也不绑定实例：AI 可以启动、选择、关闭和重启 EPLAN，和本机连接一样；带 `--process` 时照旧固定对应那个实例。命令行 `vm-firewall` 的 `--host-address` 变为可选，旧版本按宿主机 IPv4 建的规则也能直接移除。审批、scratch 规则和审计不变。

### 修复

- Workbench 环境检查页注册或撤销插件后，用 toast 说明结果：成功时说为几个变体注册了插件，未完成时给出第一个原因，例如“未完成：EPLAN 正在运行……请先关闭所有 EPLAN”。此前结果只出现在下方列表里。每个变体的结果行改为先写原因、再写“提示：”：之前“已拒绝 这个版本在支持范围内但尚未实测 EPLAN 正在运行……”读起来像是因为版本未实测而被拒绝（2026-11-21 在 EPLAN 2025 虚拟机上发现）。

## [1.0.0] - 2026-11-21

### 破坏性变化

- 删除 `vm-key` 命令，以及 `client-config --vm` 和 `vm-test` 的 `--key-stdin` 参数。v0.9.0 起虚拟机连接不再使用共享密钥（ADR-0062），它们已经不起作用；现在写上会被当作错误的命令行。`client-config` 的 JSON 输出不再有 `invalid_vm_key` 这个问题代码。旧版本留下的 `vm-key.dpapi` 文件不再被读取，可以删除。

### 新增

- Workbench 项目页显示真实的项目数据（ADR-0065）：Workbench 在后台启动自己的 `eplanmcp serve`，以“EplanMcp Workbench”的名义只调用只读工具（会话状态、项目、页、设备、连接、结构、核查），不经过 AI 客户端。左侧项目结构树按结构标识分组、组内按页类型分文件夹，页带类型代号（EFS、ETL 等），可按页名或页描述筛选；选中一页后有三个页签：“图面 / 网表”以文字列出该页的设备和每根连接（起止的设备与连接点、截面、颜色），“页内设备”列出该页的设备，“核查与规范”列出 EPLAN 上一次核查中关于该页及其设备的消息，错误在前，页签上显示错误与警告的数目；选中“设备与部件清单”列出该组的设备。打开页面和按 F5 或“刷新”时才读取，不自动轮询；EPLAN 未连接、没有打开项目或读取出错时整页说明原因。超过 800 页的项目只读前 800 页并注明。Workbench 新增依赖 ModelContextProtocol（与 Host 同版本）。
- Host 与 Workbench 之间的审批协议升到第 2 版（ADR-0064、ADR-0065），只加可选字段，仍接受第 1 版。工程师在 Workbench 上点按钮发起的普通写入，由 Workbench 代为批准，不再弹出审批，但只在同时满足以下条件时：问题来自 Workbench 自己启动的 Host 子进程、是普通写入的审批（不是破坏性写入，也不是解除写入暂停）、工具名和参数哈希与这次点击发出、尚未结束的调用一致；每次点击只能用一次，任何一条不满足都照常询问。这类审批在审计记录里多一个 `initiatedBy: engineer.workbench`，审批历史显示“工程师在 Workbench 发起”。参数哈希的计算移到 Host 与 Workbench 共用的协议库，算法不变。
- Workbench 项目页加入工程师自己的操作（ADR-0065 第 3 步）：“更新报表…”（更新全部报表）和“项目核查”（选中页时为“核查本页”）先预览，列出变更清单请工程师确认，点“执行”后才写入，按上一条由 Workbench 代为批准，审计记为工程师发起；核查完成后重新读取该页的核查消息。“导出 PDF/DXF…”导出选中的页或整个项目，导出不改项目、不需要审批（ADR-0012）。结果显示在页签下方的一行里。“保存…”不可用并说明原因：EPLAN 在每次写入提交时已经存盘。窄窗口下选中页时隐藏页名，让页签和按钮放得下。Workbench 现在引用 `EplanMcp.Contracts`（参数对象与 Host 相同，Host 测试经真实工具核对哈希一致）。
- 破坏性操作的确认改为针对具体目标（ADR-0064）：Host 从写入计划里给出目标和动作，删除一页或一个结构标识时确认值是它的完整标识，删除放置和重编号时确认值是受影响的个数，其余破坏性工具仍输入项目名称；标识超过 64 个字符或含不可见字符时也退回个数或项目名称。按钮写的是 Workbench 自己词表里的动作（如“删除页…”“重编号设备…”），不认识的动作退回“执行 <工具名>…”。审计的审批记录多了 `target` 和 `action` 两个可选字段，不记工程师输入的内容。
- EPLAN 窗口看守补齐（ADR-0063）：插件安装和 `eplan_session_start` 等待插件加载时，会关闭挡住加载的系统消息窗口，`eplan_session_start` 的结果新增 `closedWindows`；启动超时而没有对话框挡着时，请求关闭这个 EPLAN（不强制），避免它挡住下一次启动，有其他对话框挡着时错误里写明是哪个窗口并留给工程师；任何调用返回 `EPLAN_BUSY` 时，Host 看一次 EPLAN 的窗口，关掉系统消息窗口或写明挡着的窗口，调用本身不自动重试。每关一个窗口在审计里记一条 `eplan_window_closed`，Workbench 审计页显示为“关闭 EPLAN 窗口”。`config.json` 新增 `eplanWindowWatch`，默认 `close`，设为 `report` 时只报告不关闭。
- Workbench 设置页加入“检查更新”（ADR-0066）：只在点击时访问 GitHub 发布列表，只取版本号和发布页链接，请求不带本机、用户或项目信息；有新版本时提供“打开发布页”，不下载、不安装；断网或被拦截时说明原因，其他功能不受影响。

### 变更

- Workbench 按负责人 2026-11-20 更新的 4.0 设计稿调整外壳和配色：浅色、深色和青碧主色的颜色按新稿；字体改回 Windows 自带的 Segoe UI Variable 和 Cascadia Mono，不再附带 Inter 和 JetBrains Mono（v0.9.0 带过）；标题栏 38 px、搜索框居中，左栏开关移到右侧；状态栏左侧的会话按钮显示最近一次请求的 EPLAN、项目、客户端和进程号，点开可看审批管道状态并转到环境检查，不接收审批时仍用文字说明问题改由哪里询问；审计按钮显示记录条数；待审数量只在活动栏显示；toast 移到底部居中。浅色主题的警告文字和红色文字比设计稿深一级，使对比度达到 4.5:1。
- Workbench 审批页按 4.0 设计稿重排：右上角“待处理 / 已处理历史”切换；左侧队列只放待处理的问题，每行显示类别、剩余时间、工具和变更数；详情的第一行是客户端、请求号和工具，倒计时改为标题旁的标签；变更清单改为带行号的差异（以“+ ”“- ”开头的行着色，文字仍可选中、只读）；破坏性操作在上方列出目标项目、备份目录和安全分级；已处理的问题改为表格，点一行查看详情，审计列转到审计页；没有待处理问题时整页说明，并说明自动放行时哪些写入仍会排队。审批的判定、按钮和按键规则不变。
- Workbench 运行日志页按 4.0 设计稿重排：只留“全部 / 警告 / 错误”筛选和“导出诊断包”“清空…”“存储与保留设置 →”三个动作；每条日志一行，等宽显示时间、带符号的级别、来源和内容。“清空…”先确认，只清空界面显示，日志文件不动，之后的新记录照常出现。搜索、复制和打开目录按钮按设计稿去掉（日志目录在设置页打开）。
- Workbench 运行日志按两种格式读出时间、级别和内容（Workbench 的“时间 Information …”和 Bridge 的“日期 时间 [Information] …”），来源显示 Workbench 或 Bridge；此前只要一行里出现“ERR”“FAIL”“WARN”就算作错误或警告，正文提到失败的普通消息会被误标。
- Workbench 审计页按 4.0 设计稿重排：顶部“最新记录 / 更早记录”（最新 100 条与其余）和“校验哈希链”；表格显示序号与时间、带符号的事件、工具与对象、结果、简写的 SHA-256 和来源；选中一行在右侧显示该记录的前一条哈希和本条哈希，并可打开完整记录；读取中、校验中显示进度条，校验结果以绿色或红色横条留在表格上方。设计稿没有的筛选（日期、工具、项目、决定、结果）保留在下方细条里。
- Workbench 环境检查页按 4.0 设计稿重排：顶部是“环境健康检查”、总结标签（全部通过或几项需要处理）、“全部 / 只看失败”和“重新检查”；先列需要处理的检查（红底，EPLAN 插件的检查旁有“一键注册插件”，没有选变体时注册全部），再是插件变体的勾选与注册、卸载，最后是已通过的检查；每项检查带上所属分组的标签。“导出诊断包”只留在日志页。
- Workbench 设置页按 4.0 设计稿重排：左侧 228 px 只有三个分类；右侧顶部写明分类及其范围；安全与审批是一张卡里的三行（普通写入审批开关、60s / 120s / 300s 超时、登录自启），下面列出 `config.json` 里的 scratch 根目录（只显示，不在这里修改）；外观是主题卡片、强调色胶囊和语言切换；存储与关于有版本卡片和“GitHub Releases ↗”（在浏览器中打开发布页）、“生成诊断包 ZIP”、四个目录（新增备份目录）、`config.json` 只读预览和项目主页。设计稿里的“检查更新”等 ADR-0066 接受后再做，日志轮转的两组选项等 Host 支持后再加。
- Workbench MCP 服务页按 4.0 设计稿重排：顶部标签说明本机 STDIO 或 HTTP 是否在运行，右侧“配置 AI 客户端 →”；连接方式两张卡片，选中的带 ✓；虚拟机一侧的地址、端口、宿主机 IPv4、EPLAN 实例和“检查实例”“防火墙放行”排成一行，启动与停止合为一个位置，下面一行代码样式写出 Endpoint 与服务状态，防火墙规则单列；新增 EPLAN 2024–2027 四张版本卡片，按本机安装目录显示已装的年份和变体，最新的一个加强调边框（只显示，在 ADR-0060 完成前插件按 2026 构建），宿主程序路径旁标出能否执行。设计稿里的 Host 进程列表和服务活动日志需要新的数据来源，暂不做。
- Workbench AI 客户端页按 4.0 设计稿重排：顶部写明当前连接方式和“修改”（转到 MCP 服务页），右侧是本机 / 虚拟机切换和“全选已装”“清空”“刷新”；客户端卡片每行三张，显示代号、名称、检测到时的绿点和配置文件路径（家目录写作 ~），选中的带 ✓ 和强调色边框，未检测到的变淡；下方一张卡片写明已选几个、写入前会备份，按钮为“移除配置”和“备份并写入 (n)…”；Claude Code 本地插件市场单独一张卡片。虚拟机的地址与端口只在选虚拟机时出现。
- Workbench 对话框和命令面板按 4.0 设计稿调整：普通确认框是强调色底的“i”、15 px 标题、灰色正文、代码框中的改动和右侧两个按钮；破坏性操作的二次确认是红色“!”、改动代码框、等宽的“取消（默认）”与红色执行按钮，并写明执行按钮不响应回车；命令面板宽 490，搜索行带放大镜和 ESC 键帽。按钮行为、默认按钮和按键规则不变。

## [0.9.0] - 2026-11-20

### 破坏性变化

- 虚拟机连接不再使用共享密钥（ADR-0062）：虚拟机里的 HTTP 服务不再校验 `Authorization`，也不再按来源锁定失败的请求；访问只靠只放行宿主机 IPv4 的 Windows 防火墙规则，加上 Host 头和 Origin 校验。**防火墙规则成了唯一的访问控制**，规则不在或被改动时不要启动服务。升级时两端要用同一版本，并在宿主机的 Workbench 里对各客户端重新“预览并写入”一次，把 `eplan-vm` 条目换成不带密钥的；旧的配置备份里仍有旧密钥。`vm-test` 和 `client-config --vm` 不再需要 `--key-stdin`；`vm-key` 命令和 `--key-stdin` 参数暂时保留但不起作用，之后删除。新增不带凭据的 `/health`，只返回服务名和版本。不支持自定义请求头的客户端现在也可以连接。

### 新增

- 工程师可以关闭真实项目上普通写入的审批（ADR-0061）：`config.json` 的 `writesOutsideScratch` 新增 `allow`，在 Workbench 的“偏好与安全”页、状态栏和审批页切换。关闭后 scratch 以外的普通写入不再询问；破坏性操作、系统主数据写入、未验证的写入（`eplan_api_try`、`eplan_action_try`）和解除写入暂停仍然每次询问。默认值不变（`approve`）。Host 每次写入时读这个值，切换对正在运行的会话立即生效，重新打开审批后下一次写入就会询问；配置文件读不了或无效时一律按“需要审批”处理。配置为 `deny` 时界面如实显示“禁止”，开关不可用。`doctor` 报告当前取值；审计里策略放行的写入 `policy` 为 `Allow` 且没有批准记录。**关闭审批期间没有人逐个看 AI 的改动，不要与虚拟机连接同时使用。**
- Workbench 审批破坏性操作改为两步（ADR-0035）：“拒绝（默认）”是主按钮，按 Enter 即拒绝；批准要先点“执行 <工具名>…”，再在确认面板里输入项目名称，输对之前不能执行，问题超时面板自动关闭。解除写入暂停时“保持暂停”是主按钮。普通写入的两个按钮仍然对等。
- Workbench 关闭普通写入的审批前先问一次并说明哪些写入仍然每次询问（状态栏、审批页、设置页三处）；重新打开不问。
- Workbench 的一次性消息改为右下角的 toast（按设计稿）：审批结果、审批策略切换、新的审批问题（在别的页面时）、客户端配置结果、诊断包、复制、打不开文件夹等提示和出错都弹出 toast，2.6 秒后自动消失，出错 8 秒；读屏软件会朗读。输入框旁的校验错误、写入暂停、虚拟机服务状态和空状态仍留在原处。
- Workbench 按新的界面设计稿改版：随软件附带 Inter 和 JetBrains Mono 字体（SIL OFL 1.1，ADR-0034 第 3 条修订），正文字号改为 12.5；审批页的待审队列和已处理同时显示，操作区改为一行；检查、日志、审计页改用设计稿的卡片、标签和等宽字体。
- Workbench 外壳按新的界面设计调整：标题栏、导航栏、状态栏的尺寸、图标和颜色。
- Workbench 改版：页面改为项目工作区、协作与审批、MCP 服务、AI 客户端、环境检查、审计记录、运行日志、偏好与安全八页；设置由抽屉改为独立的一页；新增命令面板（Ctrl+K）和第二种强调色。客户端配置在“AI 客户端”页，虚拟机连接在“MCP 服务”页。
- 开发工具：`EplanMcp.Catalog diff` 比较两个版本的 API 目录并标出插件用到的成员；仓库里新增 EPLAN 2025.0.3.23616 的 API 目录和与 2026 的对比结果（外部贡献，ADR-0060 后续行动第 1 步，api-notes B20）。
- `eplan_api_try`（默认关闭）开放部件库对象的删除（ADR-0059 部件库一档的第一段，25 组）：部件上的各类位置（`MDPart.Remove…Position`）、部件库里的附件清单、附件布置、连接点信息、钻孔图、客户、制造商及它们的位置（`MDPartsDatabase.Remove…` 等）。和已开放的 `Add…` 一样按主数据写入处理：EPLAN 当前配置的部件库必须是 scratch 根目录下的文件副本，每次都要审批，先备份；没有撤销步骤。系统符号库的删除、`ImportParts`、对话框和注册类成员仍不开放。

### 修复

- `install-addin`、`eplan_session_close` 和 `eplan_session_restart` 不再被 EPLAN 的系统消息窗口卡住（[#664](https://github.com/asckye/eplan-mcp/issues/664)，外部贡献）：请求 EPLAN 关闭之前，先关掉启动时弹出的系统消息窗口（按窗口布局识别，不看标题；只关这一种窗口，其他窗口一律不动，也从不强制结束 EPLAN），其中的消息保留在 EPLAN 的系统日志 `EplLog.eldb` 里。被别的窗口挡住时，`install-addin` 报告新的 `eplan_not_closed` 并写明是哪个窗口，不再误报 `path_mismatch`；两个会话工具的结果新增 `closedWindows`，超时时说明挡住的窗口（api-notes A172）。
- 按名称查找功能的两处不再漏看：把未放置的功能分配给已放置功能（`eplan_device_update` 分配部件、`eplan_device_place` 的 `join_device`、`eplan_plc_rack`）时，EPLAN 按名称过滤会漏掉一部分已放置的功能，它们因此得不到分配；放置 PLC 点时找所属卡件和总览里的对应点也受同样影响，漏掉对应点时新点会用符号默认的输入定义。现在与完整读取合并，或在找不到时改按页读取（A170）。
- 查重、改名和重编号不再漏看一部分设备：EPLAN 不带条件读取功能时会漏掉一部分已放置的功能（A170），此前这几处都用这种读法。受影响的是 `eplan_device_update` 改名前的“新标识是否已被占用”、`eplan_device_place` 和 `eplan_plc_rack` 新建时的查重、改名时“目标是否已有主功能”的判断、整个项目的 `eplan_device_renumber`、新建端子排时的同名检查、`eplan_connection_create` 电缆定义的名称清单，以及设备放置后的数量核对。漏看时改名或新建可能落到一个已存在的标识上，EPLAN 会把两个设备合并而不提示。现在都改用完整的读取（每次多约 0.1 秒）。
- `eplan_project_get` 的设备计数与 `eplan_device_list` 一致了：此前它只用 EPLAN 不带条件的读取，会漏掉一部分功能（示例项目上报 504 个，列表是 507 个）。现在同样合并逐页读取，并按设备标识计数（A170）。

## [0.8.0] - 2026-11-19

### 新增

- `eplan_placement_delete` 可以删除电缆定义线（`Cable`），不必为改一根电缆整页重画；随它消失的连接定义点列在结果的 `alsoRemoved` 里。
- `eplan_device_update` 可以替换部件：新参数 `replace_part` 给功能上现有的部件号，与 `part`（可带 `variant`、`count`）一起用。新部件占原来的位置，后面的部件引用按原顺序保留；不传 `count` 时沿用原数量。结果新增 `replacedPart`。把部件数据写到功能上仍是另一次调用（`update_from_parts`）。
- `eplan_device_update` 给电缆加或替换部件时，结果的 `hint` 写明还要对这根电缆单独调用一次 `update_from_parts`：部件挂上后芯线是未分配的，检查会报“功能多于部件提供的功能”，`eplan_cable_reassign` 不能代替这一步。
- `eplan_placement_edit` 新增操作 `rename`：按定位符给中断点改名（参数 `name`），名称可以带 `:`，如 `-XD4:2c`；短名按页面结构展开，规则与 `eplan_connection_create` 创建中断点时相同。预览列出旧名、新名，以及项目里还有多少个中断点叫旧名、新名（`peersOld`、`peersNew`）。`eplan_device_update` 的 `new_tag` 遇到 `:` 时指向这个操作。
- `eplan_page_review` 的布局阈值可以由规则插件提供：`review.layout.parallel_spacing_mm`（平行线间距）、`review.layout.minimum_text_height_mm`（最小字高）、`review.layout.margin_mm`（页边距），按插件的作用域（全局、项目、柜、页）取值；没有插件值时用 `config.json` 的 `layout`，再没有用内置默认值。结果新增 `layout`，列出实际用的值和各自的来源。类型不对、超出范围或让整页没有可画区域的值不采用并给警告，评审不会因此失败。画图工具的布局检查仍读 `config.json`。
- `eplan_placement_delete` 可以删除未放置的功能：新参数 `unplaced` 给 1–20 个设备标识（此时不传 `page` 和 `items`），用来清掉图上没有画、只留在导航器里的端子排定义和未放置器件。仍是破坏性操作：默认只预览，执行要审批并先备份。标识下有已放置的对象时拒绝；标识下属的端子等功能不会被连带删除（A162）。
- `eplan_property_set` 可以改端子排的说明文字：按端子排的设备标识写其定义的功能文本（属性 20011），已放置和未放置的定义都可以。以前按标识写会被拒绝（`POLICY_DENIED`，运行时类型不在范围内）。定义的其余属性仍不开放。

### 破坏性变化

- 续页字段统一：`eplan_object_find`、`eplan_object_get`、`eplan_page_review`、`eplan_property_get`、`eplan_property_schema`、`eplan_selection_get`、`eplan_selection_set` 的结果里，下一页的游标由 `cursor` 改名为 `nextCursor`，与其余列表工具一致。传入参数仍叫 `cursor`。旧名不保留。
- `eplan_plan_apply` 默认只预览：不传 `dry_run` 不再执行，要执行必须传 `"dry_run": false`，与其余写工具一致。
- `eplan_plc_rack` 的 `project` 必填：以前 schema 写成可选，实际不传就失败；现在 Host 直接返回 `INVALID_ARGUMENT`。

### 变更

- 读页面更快：`eplan_page_review` 读属性文字多的原理图页（示例项目 `=EC1+A3&EFS1/1`，3870 个对象）由 15 秒左右降到约 6 秒。显示为空的属性文字不再计算外框（外框记为空，它们的对象摘要随之改变），引脚和图形连接一遍读完。每次评审在插件日志里写一行分段耗时。
- `serve --profile core` 的 25 个工具改为围绕“按描述画一页、审图、修正”选取：加入 `eplan_device_place`、`eplan_connection_create`、`eplan_placement_create`、`eplan_placement_update`、`eplan_property_set`、`eplan_symbol_search`、`eplan_part_search`；`eplan_part_list`、`eplan_message_list`、`eplan_check_list`、`eplan_check_run`、`eplan_macro_get`、`eplan_report_update`、`eplan_export_pdf` 只在默认的 `full` 里。原来的 core 是早期的“读取加宏”组合，放不了符号、画不了线。删除类工具属于 Destructive，仍只在 `full`。服务器说明不再让 core 客户端调用它看不到的 `eplan_page_open`。
- 20 个工具的说明改写或补了“这种情况用哪个工具”：`eplan_report_create`、`eplan_page_create` 原来的说明没有说工具做什么；画图类（`eplan_device_place`、`eplan_macro_insert`、`eplan_placement_create`、`eplan_annotation_create`、`eplan_connection_create`）和编辑类（`eplan_placement_update`、`eplan_placement_edit`、`eplan_placement_delete`、`eplan_graphic_edit`）互相指路；`eplan_plan_apply` 写明省略 `dry_run` 会直接执行。参数和返回结构没有变化。
- 133 个工具的输入参数都有了说明：237 个参数在 schema 里补了一句说明（单位、范围、默认值、取值来源）；参数很多的 9 个工具按规范把说明放在 `eplan_tool_usage` 的用法文本里，用法文本缺的参数名已补上。新增检查：每个输入参数要么有说明，要么在该工具的用法文本里出现。
- 启用 `eplan_action_run` 时，`eplan_tool_usage` 的 `topic` 参数不再丢失说明。
- MCP SDK（`ModelContextProtocol`、`ModelContextProtocol.AspNetCore`）从 2.2.0 升到 2.4.0，随之把 `Microsoft.Extensions.Hosting`、`Microsoft.Extensions.Logging.Abstractions` 升到 10.0.14。工具契约没有变化；EPLAN 插件的依赖没有变化。

### 修复

- 列表里有的设备现在都查得到：`eplan_device_list` 列出的标识，`eplan_device_get`、按设备的 `eplan_connection_list`、`eplan_cable_get`、`eplan_plc_get` 此前可能报 `DEVICE_NOT_FOUND`。原因是 EPLAN 不带条件读取功能时会漏掉一部分（示例项目里 112 个），按名称过滤也找不到它们；不带页和类别的 `eplan_device_list` 因此也不全，查重用的名称清单同样受影响。现在把不带条件的读取和逐页读取合并（[asckye/eplan-mcp#664](https://github.com/asckye/eplan-mcp/issues/664)，A170）。
- EPLAN 2025 上读页面图形不再失败：`eplan_page_get` 带图形、`eplan_connection_create` 等所有要读页面的工具此前在 2025.0.3 上报 `INTERNAL`（`MissingMethodException`，`PathMap.SubstitutePath` 的两参数重载是 2026 才有的）。现在缺这个重载时改用一参数的。2025 仍未经我们实测，这一条等报告人确认（[asckye/eplan-mcp#664](https://github.com/asckye/eplan-mcp/issues/664)）。 读属性文字外框用的 `PropertyPlacement.GetBoundingBox(Boolean)` 同样是 2026 才有的，缺少时改用无参数的；2025 上属性文字的外框可能不是页面坐标，评审里按外框做的文字判断在 2025 上可能不准（B18，来自报告人用 2025 程序集的编译结果）。
- `eplan_placement_delete` 删除器件后不再因为 EPLAN 顺带更新了旁边的对象而报失败：目标已删除、没有无关对象消失时返回 `committed`，被 EPLAN 更新或新增的对象列在 `changed`（最多 20 个，超出时给 `changedTotal`）并给警告。目标没删掉或无关对象消失时仍然失败并撤销，错误信息现在列出是哪些对象。
- `eplan_connection_create`、`eplan_graphic_edit`、`eplan_placement_delete`、`eplan_placement_edit`、`eplan_placement_update`、`eplan_potential_update` 的写入也固定到计划时的项目：审批之后同名的另一个项目被打开时，执行报告 `PLAN_STALE`，什么都不改。此前只有其余写入工具有这项保护。
- 项目重命名失败后把旧项目放回去也失败时，不再声称“旧项目已打开、副本已删除”：改为报告结果未知（`OUTCOME_UNKNOWN`），写入挂起到工程师检查为止。
- 工程师确认解除写入挂起后，如果挂起文件删不掉，普通写入不再继续执行并记“已解除”，而是和 `eplan_plan_apply` 一样保持挂起（`WRITES_SUSPENDED`）。
- `eplan_page_review` 的 `page_setup`：栅格 `4` 和 `4.0` 不再算作不同；本页的图框或栅格读不到时不再提示；只有超过一半的同类页用同一个值时才建议改过去。
- `eplan_page_review`：线路有读不到坐标的点时跳过这一段，不再整页失败；`path_straddle` 不再把位置读不到的连接点算作另一列。
- 图框成员读不全时，页面读取结果带一条警告，说明放置对象里可能混有图框图形。
- Workbench 退出时确认框显示不出来，不再直接退出并关掉等待中的审批。
- `eplan_connection_create` 在已有连接线上放 T 节点、支路还没有接到设备时，不再丢掉原有连接并回滚：EPLAN 按来源 → 目标 1 → 目标 2 接线，目标 1 一侧没有设备就一条连接都不生成；这种情况下工具改用干线在前的变体。给了 `variant` 时不变。相关失败信息现在列出 EPLAN 当时实际有的连接。
- scratch 判断把项目的链接文件 `<名称>.elk` 和数据目录 `<名称>.edb` 也算进去：其中任一个是指向 scratch 之外的联接点或链接时，项目按“不在 scratch”处理，写入要审批。以前只解析不带扩展名的项目路径，这种项目会被当成 scratch 项目。
- `eplan_api_try` 的删除类调用在执行前真正备份项目；以前审批文字说会备份，实际没有备份。
- EPLAN 审批对话框里的项目文字去掉行分隔符（U+2028、U+2029）和方向标记，项目文字不能在审批内容里另起一行。
- 写入执行固定到计划时的项目路径：审批之后同名的另一个项目被打开时，写入不会落到它上面，而是报告项目未打开。原始 JSON 参数的 6 个绘图工具和计划步骤执行还没有覆盖。

## [0.7.0] - 2026-11-17

### 新增

- 新增 `eplan_plc_rack`（full，写入）：按数据画 PLC 机架，每块卡件按部件找到窗口宏，插入总览表示和多线外观图，改名后把外观图并到卡件上，挂部件；整个机架一个事务、一次审批、一个撤销步骤，任一卡件没有挂上全部部件时整体回滚。规格见 `docs/tools/eplan_plc_rack.md`（版本 1：页面须已存在，供电中断点和卡件标签在版本 2）。已在 A 槽实机跑过两块 ET 200SP（A142）。
- 新增 `eplan_session_close` 和 `eplan_session_restart`（full，写入，ADR-0058）：像点关闭按钮一样关闭当前连接的 EPLAN，不强制结束；有写入或审批在进行、计划任务未完成、写入被挂起，或打开了 scratch 根目录以外的项目时拒绝。`restart` 关闭后按原变体重启，并报告前后的插件版本。打开着项目时关闭、以及重启路径尚未实机验证。
- `eplan_page_review` 新增检查：
  - `off_area`：符号、容器或导线点超出图框的可用区域（图框评估网格，在边线以内、标题栏以上，A145），报 error，`fix` 把对象按栅格移回区域内。属性文字、文字、宏边框和无名图形越界只报 warning：EPLAN 读回的属性文字外框沿文字方向比墨迹长（A147）。
  - 布局规则用于整页：`wire_through_symbol`（导线从符号中间穿过）、`net_overlap`（不同电位的导线重叠）报 error；`text_format`（文字太小或角度不对）、`cross_reference_clash`（压到交叉引用）报 warning。
  - `path_straddle`：器件的引脚落在另一列；`page_setup`：图框或栅格与同类页的多数不同；均为 warning。
  - `wire_number`：普通导线没有线号，info；`placeholder_tag`：设备标识里还有 `?`，warning。电位未定义、标识为空或重复由 EPLAN 自己的检查报告，体检不重复。
  - 模型视图页（3D 投影）和 P&ID 页（管道）不查电气布局规则，这两类页上的重叠和悬空线端只报 warning。
- `eplan_page_get` 的 `drawings` 新增 `drawingArea`（图框可用区域，按页面比例换算）。
- `eplan_api_try`（默认关闭）继续开放：带部件、符号或定义参数的项目对象新建和删除（ADR-0059 第 1 层）；从 imports 根目录导入到项目（STEP、JT、DesignSpace、PDF 批注）；按名称使用已有方案的导入和导出；带索引的标量设置写入，用户和工作站设置读回后立即恢复，scratch 项目的项目设置保留并返回旧值（A144）。

### 变更

- `eplan_page_review` 的 `overlap`：两个无关符号在两个方向上都重叠至少半格（至少 1 mm）时改报 **error**（原为 warning），并给出最近的空位坐标，按 `fix` 原样移动即可。同一设备的各部分、容器与成员、只擦边的重叠、图形组（如 PLC 盒里的卡件外观图）和文字重叠仍是 warning。依赖旧 warning 级别的脚本需要调整。
- 文字最小高度按打印尺寸判断：放大比例的页面（如 630 × 445.5 配 A3 图框）上，最小字高按页面与图框之比换算（A145）。
- Workbench 按 v2 设计改版：侧边栏外壳、每页自己的大标题、审批请求显示为分组卡片。

### 修复

- 模型视图页可以读了：`eplan_page_get` 只向插件要当前这一段绘图对象，不再整页传输。官方模型视图页有近 4 万个对象（17–26 MiB），以前超过插件与 Host 之间 16 MiB 的消息上限，连接被断开，AI 看到 `EPLAN_NOT_CONNECTED`（A146）。插件回复超限时现在返回 `RESOURCE_EXHAUSTED`，连接保持。
- 绘图游标不再无故过期：模型视图部件的外框、宏边框属性文字的可见性在首次读取和之后读取时不同，对象摘要随之变化，第一次给出的 `drawing_cursor` 在下一段被判为过期（A146、A147）。
- 黑盒（`SPECIAL/DC` 符号）按容器处理，导线进盒接盒内触点不再报“导线穿过符号”（A147）。
- 放大比例页面上的图框可用区域按页面比例换算，不再整页判为越界（A145）。
- 体检提速：大页面先按外框筛选再比较身份，3870 个对象的页从约 10 秒降到 3 秒以内。
- `eplan_session_close` 只在打开着的项目有挂起写入时拒绝关闭，不再被早已关闭的项目留下的挂起记录挡住。

### 已知问题

- 2026-11-17 用 8 个官方 EES 项目（256 页）连续审图时，EPLAN 进程有两次在 `page.review` 进行中崩溃（`ucrtbase.dll`，0xc0000409）；同样的完整运行另有一次通过，单页反复读审、两个项目的子集用新旧插件各跑一次都没有复现。体检只读，不改项目，但 EPLAN 崩溃会丢失未保存的修改，长时间批量审图前请先保存。原因还在查。
- 尚未实机验证的项目见待验台账 `docs/process/large-pending.md`，其中包括 `eplan_session_close` 在打开着项目时关闭、`eplan_session_restart`、`eplan_connection_route`。

## [0.6.0] - 2026-11-15

### 新增

- 新增 `eplan_session_start`（full，写入）：在本机启动 EPLAN（默认 Electric P8，可选 `variant`），等 EplanMcp 插件握手，最长 3 分钟，每 5 秒报一次进度；不打开项目，窗口正常显示（之后的审批框弹在上面）。已有 EPLAN 在运行时拒绝（`ALREADY_EXISTS`），因为第二个实例会和第一个争站点设置；超时则让 EPLAN 留着，不强制关闭。HTTP（虚拟机）模式下不可用（ADR-0058）。尚未实机验证。
- 新增发现模式 `serve --profile discovery`（ADR-0057）：只发布 `eplan_tool_search`、`eplan_tool_usage`、`eplan_tool_read`、`eplan_tool_write` 四个工具，按关键词找工具、读说明，再经只读或写入入口调用，调用仍走原工具的参数校验、安全分级和审批。适合一次只能加载少量工具的客户端；Claude Code 自己延迟加载工具，不需要它。
- 新增 `eplan_connection_route`（full，写入）：对安装空间里的 3D 连接执行 EPLAN 的布线，返回每根连接是否布通和长度（毫米）。同一模型重复布线结果一致（A141）。需要设备已放进 3D 布局且有部件；整条工具尚未实机验证。
- 新增 `eplan_translation_keyword`（只读）和 `eplan_translation_add`（full，写入）：读翻译库关键词；按关键词添加或补全译文，已有译文保留不覆盖并单独列出，先预览后执行，经导出、合并、导入、回读核对。
- `eplan_connection_create` 的电位定义项新增 `line_color`：写电位自己的连接线颜色（31005），连接按所属电位着色。
- 移动属性文字：概览页上的属性文字也能移动；设备来自宏、仍在组里时，它的属性文字可以单独移动，设备不动（A138）。

### 修正

- `eplan_object_get` 按对象实际类型读取：`eplan_object_find` 在 Terminal 下返回的 PLC 端子不再被定位检查拒绝（A140）。
- 读不到端子号的连接点改读连接点位置上的设备标识和序号，不再报错。

### 变更

- Workbench 换成 v2 设计的颜色（浅色、深色、高对比度三套主题由设计变量生成），界面字体改用 Windows 自带字体，安装包不再带 Maple Mono。
- `eplan_api_try` 可调用的操作层 API 组增至 2748 组（68.5%），到不了的从 25.1% 降到 12.6%：句柄可以从公开字段取（ADR-0055）、带键的链式步骤（ADR-0056）、属性 ID 枚举参数按数据字典校验、按调用目标项目构造服务。

- 覆盖报告：工具通过 EPLAN API 完成的官方 action 计为“由工具覆盖”，共 39 行，包括导出 PDF、DXF/DWG、图片、PXF，导入 DXF、PXF，检查，生成连接，设备、页、连接、电缆和端子编号，报表更新，翻译，部件导出、导入和同步，主数据更新，标签，PLC 原理图生成。声明写在 overlay 的 `reached-by-tool`，生成器核对工具确实调用了对应的 API 方法。有文档的 action 137 行中，已由工具或白名单覆盖 49 行，占 35.8%。

## [0.5.2] - 2026-11-13

### 变更

- 新增错误码 `APPROVAL_UNAVAILABLE`：没有可用的审批窗口（没有连接 EPLAN 或 Workbench）时报这个码，不再报 `APPROVAL_DENIED`；工程师关闭窗口或拒绝仍是 `APPROVAL_DENIED`。审批过期（`APPROVAL_EXPIRED`）的提示改成先告诉工程师，只有工程师要求时才重试。
- 内置规则插件 `iec-60204-1`、`iec-81346` 由项目负责人签核，升到 1.0.0，可以审 scratch 以外的项目。签核时的改动：N 线只认蓝色；多芯电缆的芯线不受动力黑、N 线蓝、交流控制红、直流控制蓝四条颜色规则检查，两条绿黄规则照样检查。审图规则新增事实 `connection.cable`（这根线属于哪根电缆）。签核记录见 `docs/process/rule-pack-signoff-iec.md`。
- 内置规则插件 `iec-60204-1`、`iec-81346` 升到 0.2.0（仍是草稿，只审 scratch 项目）：用 4 个官方 EES IEC 项目验证后修正误报。颜色规则不把电缆芯号当颜色，放行主开关断开后仍带电回路的橙色 `OG`，直流控制线也接受深蓝 `DBU`、蓝白 `BUWH`；绿黄线接 PE 端子、接地端子排或 PE 母排即算保护导体；继电器的 `T1`/`T3` 不算动力连接点；新增“交流控制回路用红色”。字母代码放宽为开关 `S`/`Q`/`B`、转换器 `T`/`B`、PLC 盒 `K`/`A`/`PH`/`TA`、线圈 `Q`/`K`/`B`。官方项目上的报错从 73 处降到 9 处。

### 新增

- `eplan_api_try` 可以使用部件库主数据（ADR-0054）：唯一入口是 `MDPartsManagement.OpenDatabase()`，只打开 EPLAN 当前配置的库；库句柄和从它读出的部件、模板位置等句柄跨调用使用，库关闭或配置改变后失效，最后一个引用失效时自动关库。读取不限库；写入只在当前配置的库是 scratch 根目录下的文件副本时放行，先按 ADR-0019 备份，SQL Server 库一律拒绝；建库、选库、删库、解锁和导入不开放。实机已验证读取（A137），副本写入待验证。
- `eplan_api_try` 可以调用有明确输出的导出：输出文件，或导出方法的目标目录（`strTargetDirectory` 等），目录建在本次调用的 `exports/api-try-<ID>/` 下。新开放 IFC、JT、VRML、STEP 导出、NC 和钻孔数据、生产接线、PXF 导出；打印、发送、发布、备份、恢复和导入仍不开放。实测导出 IFC。可调用组增至 2577（64.2%）。
- `eplan_api_try` 可以读返回 `Int16`、`UInt32`、`Byte`、`DateTime`（ISO 8601 文本）和字符串集合的成员，例如连接的起止序号、颜色分量、对象类型标识、部件最后修改时间；这些类型只读，不作参数。可调用组增至 2561（63.8%）。
- `eplan_api_try` 可以读服务对象的标量属性（只读）：新增 `PathInfo`，读部件、宏、符号、表格、图框等路径设置；`DrawingService`、`Transformation` 等服务的标量属性同样可读。可调用组增至 2512（62.6%）。
- `eplan_api_try` 的句柄按运行时类型给出：成员声明返回基类时，返回的子类实例（如端子、PLC、插头等模板位置，3D 约束子类）可以调用子类自己的成员（A137）。
- 覆盖报告把“明确不做”的 API 组单独列出并写明原因（策略禁止、EPLAN 标为内部或过时、属性 ID 表、进度窗口、离线宿主程序、设置写入、部件库管理），不再算作“到不了”。操作层 4014 组里可调用 2438 组（60.7%）。
- `eplan_layout_place` 新增安装面 `on: "top"`（柜顶，放塔灯、风扇），`eplan_layout_get` 的柜体返回 `top`；板上和门上对象的 `parentId` 改报安装板或门本身，与 `panel.id`/`door.id` 一致（A136）。
- 新增 `eplan_layout_remove`（full，写入）：按对象 ID 删除 3D 布置里的导轨、线槽和设备，设备留在原理图里可以重新放；导轨上的设备必须一起列出，先删设备后删导轨；一个事务，一个撤销步骤（A136）。
- `eplan_modelview_create` 的 `scale` 现在生效：`fit` 铺满框，新增手动比例 `1:N`，结果返回 EPLAN 显示的比例；插入后经 `ViewPlacement.ViewScale` 设置（action 的比例参数从插件调用时不起作用，A136）。
- 新增 `eplan_modelview_create`（full，写入）：在 ModelView 页上插入安装空间的安装板、门或整柜的 2D 模型视图（布置图），可选视角、样式和比例；插件内经 `CommandLineInterpreter` 执行 `InsertModelViewAction`（`ActionManager` 对它返回 false，A136）；一个事务，一个撤销步骤。
- `eplan_page_create` 新增页类型 `ModelView`，用来放布置图。
- 新增 `eplan_layout_place`（full，写入）：在柜体的安装板、门或导轨上按顺序放导轨、线槽和原理图设备（按 tag），位置用毫米；吸附后按实测包围盒校正到给定位置，读回后报告重叠；一个事务，一个撤销步骤（A136）。
- 新增 `eplan_enclosure_place`（full，写入）：在 3D 布置的安装空间里按部件放柜体（没有该空间就新建），挂到空间下使其成为已放置对象，读回柜体、安装板和门；一个事务，一个撤销步骤，读回无安装板时回滚（A136）。
- 新增 `eplan_layout_get`（full，只读）：读取 3D 安装布置：安装空间、柜体及其安装板和门的可用尺寸、已放置的导轨、线槽和设备（mm 包围盒），以及原理图里有部件但还没有 3D 表示的设备。M4b 第一批的第一个工具，实机验证随放柜体的工具一起做。
- `eplan_placement_delete` 可以删除位置框（LocationBox），按功能删除，有备份和审批。实测删框不改变框内设备的标识，用来把画窄或重叠的框换成新框（A135）。
- 新增 `eplan_part_build`（full，破坏性）：从 imports 下的 Excel 或 CSV 表逐行校验部件、和部件库比较字段，预览新建和更新；执行沿用主数据写入的逐次审批、备份和导入读回。实机测试还没跑，只在部件库副本上做。
- 新增 `eplan_potential_update`：修改已放置的电位定义点和电位连接点的电位名、信号名、颜色、截面、电位值和电位类型，默认预览，一步撤销；之后用 `eplan_connection_generate` 的 `rebuild: true` 让导线采用新值。
- 审图规则可以用 `connection.ends`（连接两端的“设备:引脚”）判断线接到哪种端子。

### 修复

- `eplan_action_try` 拒绝 4 个在 action 普查中让 EPLAN 退出的命令（2026-11-12 在 Electric P8 上把注册的全部 action 跑了一遍）。
- 审批窗口：一次审批结束后 EPLAN 主窗口可能一直处于禁用状态，后续调用都报 `EPLAN_BUSY`，只能重启 EPLAN。现在每次审批结束后重新启用打开前可用的窗口，关闭后模态循环仍未结束的也会被结束，插件日志记录每次审批的结束方式。审批窗口的所有者改为 EPLAN 的主框架窗口：原来取的进程主窗口可能是临时窗口，EPLAN 启动不久时它被销毁，审批窗口跟着消失，报成“工程师关闭了审批”。
- 写入后的布局检查：宏图片多的页面上插入大宏时检查很慢，实测项目 C插入交换机宏时超过 40 秒，写入结果变成 `OUTCOME_UNKNOWN`。现在查找文字所属对象改为整页只建一次索引，同样的发现，7181 个对象的机架页从 14.5 秒降到 2.2 秒。
- `eplan_page_review`：按部件放置的 GV2P 等黑盒，双端设备连接点内侧引脚连出的线被误报为“端点悬空”（EPLAN 对同一引脚报两个位置）。现在连接场景也收图形连接两端的引脚，导线端点按引脚序号取位置。原来看不到的总线端子网口引脚，没画线时会报“未连接”警告。
- `eplan_device_update`：变频器控制端子这类宏部分（非主 PLC 盒、PLC 点和屏蔽等设备连接点，没有主功能）现在能按标识找到，并能改名并入已有的 PLC 盒设备。原来只认全部是 PLC 点或 PLC 盒的设备，G120C 控制端子宏里多一个屏蔽端，就报“找不到设备”。
- `eplan_property_set`：因运行时属性定义与登记不一致而拒绝时，消息里列出 EPLAN 报告的类型和索引、内部、只读、名称组成、计算各标志，不用再单独探测。
- `eplan_device_place`：页面上已有位置框时，规划阶段读位置框范围报内部错误（EPLAN“未打开任何任务”）。现在先锁定、在事务里读完再回滚，不写入任何东西。2026-11-08 起的回归。
- `eplan_device_place` 的提示、工具说明和用法改为以同一标识配合 `join_device` 放置其余未放置功能。
- `eplan_device_update` 追加部件后，自动合并类别及引脚名序列相同的已放置非主功能，返回 `assignedFunctions`；引脚不同的功能保持不变。只有设备上已有部件模板生成的未放置功能时才会合并；先放触点、后追加部件时，EPLAN 不生成模板功能，合并数为 0（实测，api-notes A132）。
- `eplan_placement_delete` 可以删除电位连接点、电位定义点（`PotentialDefinition`）和连接定义点（`ConnectionDefinitionPoint`），删除后提示重新生成连接。
- `eplan_device_place`：标识已被占用时，报错里直接给出同字母的下一个可用标识（`metadata.free`，如 `-FC1` 被占用时给 `-FC3`），不用再猜。
- `eplan_page_review`：从电位连接点（`SPECIAL/PCP`）引出的线不再报 `dangling_end`。EPLAN 把电位连接点和电位定义点归为同一个类，审图原来把两者都排除了。
- 按 Codex 绘图评测里反复出现的错误补了工具说明：`eplan_page_review` 的 `include_image` 写明暂不支持、改用 `eplan_export_image`；`eplan_property_set` 参数形状不对时说明要 `device_tag`、`property_id`/`property_name`；用法说明写明 T 节点的 `source` 和 `variant` 二选一、只有位置框和黑盒用 `corner_x`/`corner_y`、`eplan_macro_store` 导出的宏不能直接插入。
- `eplan_device_place` 收到 `SPECIAL` 的连接符号（拐角 `CO`、T 节点 `TLRO`/`TLRU`/`TOUL`/`TOUR`、`PCP`、`ACBP`、以 `BP` 开头的中断点）时，直接指向 `eplan_connection_create` 和对应的 item kind，不再报“缺少标识”。
- `eplan_project_open`、`eplan_project_create` 在审批之前不再访问 scratch 以外的路径（包括检查是否存在）；`eplan_project_open` 规划时拒绝设备名（如 `CON.elk`），文件不存在改在批准后执行时报告。
- 虚拟机 HTTP 模式校验 `Host` 头，只接受绑定的地址和端口；别的名字（包括 `localhost`）返回 403，防止网页借 DNS 重绑定访问服务。
- 错误结果的 `message` 和 `metadata` 也按结果字符串清洗；`eplan_device_place`、`eplan_device_update` 标识重复和电缆已存在的报错不再把标识、电缆名写进消息，改放 `metadata`；页面删除、页面和设备重编号、端子重编号找不到名称时同样只在 `metadata.missing` 里列出名称。
- 项目文本返回给模型、写进审批窗口之前，去掉 Unicode 标签字符（U+E0000–U+E007F）。这些字符在任何字体里都看不见，可以把指令藏进项目文字。

## [0.5.1] - 2026-11-09

### 新增

- 新增 `eplan_project_rename`：给打开着的项目改名（项目文件名）。EPLAN API 没有改名方法，按新名复制、关闭旧项目、打开副本、删除旧项目；属破坏性操作，总要工程师审批并先备份。
- `eplan_page_review` 新增检查 `box_crossings`：文字（含电缆文字）压在位置框边线上时报 `text_crosses_box` 警告。
- `eplan_device_place`：放 PLC 连接点时没给 `plc_address`，就沿用这块卡上同一通道已编好的地址（计划里列出），总览编址后再调用的点直接显示地址。
- `eplan_macro_get`：默认表达里没有占位符而宏还有其他表达时，`hint` 提示按表达再读，避免漏掉放在 Overview 表达里的值集。
- `eplan_placement_delete` 支持删除器件符号、端子、节点和中断点，连带删除所属属性文字，并提示重新生成连接。
- `eplan_macro_insert` 支持 `items` 一次按序插入 1–20 个宏及各自值集，整批共用事务和撤销步骤，返回逐项计数，批量执行时限为 300 秒。
- `eplan_macro_get` 返回占位符与值集，`eplan_macro_insert` 支持通过 `values` 在插入的同一事务应用现有值集。
- `eplan_page_get` 的图形对象带上 `symbol`（库/符号名/变体），照着已有页重画时能放同样的符号。
- 新增 `eplan_shield_create`：在连接上画屏蔽，对应 EPLAN"插入"菜单的"屏蔽"。
- 新增 `eplan_plc_generate`：从项目里已有的 PLC 设备生成原理图页，功能并入设备，不用再改名合并。
- `eplan_device_place` 新增 `location_box_outline`：位置框可以画成带缺口或其他形状的折线。
- `eplan_structure_update` 的描述长度改为每种语言 500 字符，模板带 20 种语言的描述也能写入。
- Bridge 日志在每次调用 EPLAN 之前记录一行，原生崩溃后能查到最后在做哪一步。
- 新增 `eplan_masterdata_update`：用系统主数据更新项目里存的表格、图框和符号，从模板新建的项目报表用词才和系统表格一致。
- 新增 `eplan_report_configure`：设置部件列表是否合并同标识、同部件号的设备，以及是否列出部件组、端子排和插头排定义上的部件。
- 新增 `eplan_cable_reassign`：对应 EPLAN 的"全部重新分配"，把电缆的连接分配到部件的芯线，电缆图表和端子图表才会列出芯线和连接的对应关系。
- 新增 `eplan_project_open`、`eplan_project_close`：不弹对话框地打开和关闭项目，一个项目从创建到导出不再需要工具之外的步骤。
- 新增 `eplan_plc_readdress`：按起始地址批量给 PLC 连接点编址。
- 新增 `eplan_structure_rename`：给结构标识符改名，用到它的页和设备一起变；`eplan_structure_update` 新增 `order` 排序。
- `eplan_structure_update`、`eplan_project_update` 新增 `translate`：只给一种语言时按翻译库补其他语言。`eplan_project_update` 一次最多 50 项。
- 新增 `eplan_structure_list`、`eplan_structure_update`、`eplan_structure_delete`：一次调用读出、批量新建和描述、清除未使用的结构标识符，不再需要操作 EPLAN 的对话框。
- 新增 `eplan_project_update`：写封面和标题栏用到的项目属性（公司、地址、项目描述、创建者等，以及模板自定义的 `ESS.Project.*`），默认预览，一次撤销。
- `eplan_report_create` 新增类型 `InterconnectDiagram`（电缆图，F09 表格）；表格不在项目里时自动从系统表格目录复制。
- `eplan_connection_create` 的 `cable_definition` 新增 `cross_section_text`、`core_labels_only`，芯线的 `colour` 改为可选。
- `eplan_device_place` 新增 `location_box_polyline`（`SPECIAL/SC2`）；`eplan_macro_insert` 的 `representation` 支持 `SingleLine`；`eplan_placement_create` 可以写到单线页。
- `eplan_language_set` 新增 `show_missing_translation`，控制缺译文时是否显示占位符。
- `eplan_connection_create` 新增 `autoconnect_break`（`SPECIAL/ACBP`）：对应 EPLAN 插入菜单的中断自动连线，打印时不可见，阻止不需要的自动连线。
- `eplan_device_place` 的 `plc_text`、`terminal_strip_text` 接受多语言写法 `zh_CN@文字;en_US@text;`，标识可以只有位置（如 `+F1`）。
- `eplan_device_place` 支持 `SPECIAL/PDEF` 插头定义，必须省略连接点代号；插针用普通符号 `IEC_symbol/XBS`。
- 新增 `eplan_macro_store`，默认预览，将同页对象存为窗口宏或将指定页存为页宏；导出文件名禁止覆盖，写后校验文件与项目业务快照。
- 新增 `eplan_graphic_edit`：同页缩放、绘制顺序、组合与分解、文字固定、矩形圆角、格式复制、修剪、线长、拉伸、栅格对齐及两线倒角/圆角；默认仅预览，执行沿用审批、读回和一步撤销。
- `eplan_page_get` 的绘图项提供 `drawingOrder`，用于核对置顶、置底和指定层次。
- `eplan_page_review` 支持通过 `rule_packs` 或已启用插件按规则审图，返回条款引用、缺值提示和本页统计；草稿规则仅用于 scratch，工程师签核后可用于其他项目。

### 变更

- `eplan_project_open` 和 `eplan_project_rename` 改为按普通方式打开项目（`OpenMode.Standard`），项目名旁不再显示“专有”。
- `eplan_connection_create`：T 节点默认画成带方向的样式（同官方 EES 样例），新增 `source` 指定电从哪边来；以前不给 `variant` 时是圆点。项目里没有带方向的变体时仍画圆点。
- 发布包改为在维护者开发机上打包。从 v0.5.0 起不再附 GitHub 构建证明（attestation）；用 `SHA256SUMS.txt` 和逐文件清单校验。

### 修复

- 审批窗口被销毁却没有走关闭流程时，EPLAN 不再一直被挡住：窗口不存在了或到期仍未关闭，就结束模态循环，按取消处理。
- `eplan_project_open` 接受 `eplan_project_list` 返回的不带 `.elk` 的项目路径，关闭后可以直接用列表里的路径重新打开。
- `eplan_connection_create` 的 `cable_definition`：EPLAN 读回芯线的顺序和请求的顺序不同时，不再误报读回不一致并撤销整次调用；每条芯线按它的连接对应后再核对。
- `eplan_connection_generate`、`eplan_connection_list`：连接一端的引脚没有连接点代号时，不再报插件内部错误。
- `eplan_page_update`：EPLAN 写入某种语言的页描述时会清掉不分语言的文字（如基本项目页上的 `{{Let's start}}`），不再因此判为失败并整批回滚；其他语言丢失时仍整批回滚。
- `eplan_device_place`：部件模板是黑盒时，同时给库符号会被拒绝。以前只把黑盒换成库符号，原来的连接点还留着，库符号的引脚没有代号。
- `eplan_macro_insert` 的部件只分配给宏的主设备，不再重复分配给子设备。
- `eplan_connection_create` 在项目丢弃中断点的高层代号或位置代号时返回警告，提示使用去除结构后仍唯一的名称。
- `eplan_placement_update` 移动不带连接点的文字等对象时，不再因页面连接点几何无法预测而拒绝。
- `eplan_plc_generate` 保留未请求的已有表达，并在事务内核对原放置和新增页面，异常时回滚。
- `eplan_device_place` 允许同一页放多个同标识的位置框（比如每个现场器件各有一个 `+M` 框），只有两角完全相同的重复调用才返回 `ALREADY_EXISTS`。
- 没有页结构的项目（如 NFPA 基本项目）：器件代号不再把页号当作结构（`-CB1` 不再变成 `4-CB1`），按部件放置和改名不再报内部错误；中断点名称不再多出 `=`（插件写名字时也不再补，存成 `L1C`）；`join_device` 和重名检查能找到存成 `M1` 的设备。黑盒连接点名带 `+`/`-`（如 `PS1:+`）时放置不再因读回比较失败而回滚。`eplan_device_place` 可在单线原理图页放置符号（单线表示，可 `join_device` 到多线图里的设备）；没有页结构的项目里同一张卡的第二个 PLC 点起不再放置失败；`eplan_page_update` 可切换到页面没在用的图框（如删页后基本项目的 `NFPA_2_Ladder_mm`），EPLAN 解析不到时整批回滚。`eplan_device_place` 放置的黑盒外框覆盖 `x/y`–`corner_x/corner_y` 整个区域并显示标识（原来只画左上角的小矩形、不显示标识）。
- `eplan_page_create` 支持没有页结构的项目（如 NFPA 基本项目）：`/4` 建出名为 `4` 的页。
- `eplan_connection_generate` 支持 `rebuild: true`，让新自动连线采用电位颜色，连接读回未变化时也保留刷新。
- `eplan_project_create` 从旧版基本项目创建失败后自动升级 scratch 副本并重试，保留 imports 原文件。
- `eplan_object_get` 接受同一对象的绘图定位符，返回当前对象定位符并提示摘要差异。
- `eplan_placeholder_apply` 遇到引用无效属性的占位符仍应用值集，省略不可用的当前值并给出提示。
- `eplan_connection_create` 的数值截面积统一按 EPLAN 存储形式写成小数逗号，显式截面积文本保持原样。
- `eplan_placeholder_list` 的 `detailed` 遇到引用无效属性的占位符不再整体报内部错误，只对该占位符省略当前值。
- `eplan_connection_create` 省略 `symbol_variant` 时，中断点箭头按电流方向（从左到右、从上到下）：左端和顶端画成进线（BP 变体 E、H），右端和底端画成出线。
- `eplan_connection_create` 不再拒绝直角交叉的线：EPLAN 在交叉处不连接，三相母线和往下的分支本来就这样画。
- 从部件放端子时，新建端子排不再报 `LOCK_FAILED`，端子排名称也只在第一个端子上显示。
- `eplan_device_place` 放置失败时改用撤销回滚：之前报告已回滚，器件却可能留在页面上；读回不符时说明是哪一项不符。
- `eplan_page_get` 的绘图项先列符号和图形，属性文字放在后面，不再占满预算；`eplan_context_get` 的 `scope` 可省略。
- `eplan_plc_get` 的 `symbolicAddress` 优先返回手工填写的符号地址；`eplan_page_review` 不再把浮点误差造成的边缘相接报成重叠。
- `eplan_symbol_search` 没有匹配时提示描述按项目显示语言比较；工具用法说明写明对齐的连接点由 EPLAN 自动连线，之后调用 `eplan_connection_generate`。
- `eplan_connection_create` 的中断点接受短名称：`24V`、`-24V` 取本页高层代号，`=F-24V` 按原样写入。之前短名称读回不一致，且失败后中断点留在页上，工具报 `OUTCOME_UNKNOWN` 并暂停之后的写入。
- `eplan_connection_create` 放置中断点失败时改用撤销回滚，`Transaction.Abort` 留下的对象不再残留；`OUTCOME_UNKNOWN` 的消息同时说明写入失败和回滚核对失败的原因。
- `eplan_context_get` 只请求插件汇总时不再附带全部页面证据，页数多的项目可使用默认预算；插件汇总显示实际规则数与签核状态。
- `eplan_placement_create` 创建块时在规划阶段拒绝 Function 成员，避免 EPLAN 静默丢弃符号。
- `eplan_device_place` 和 `eplan_device_update` 改名时保留标识前缀：`-5Q1` 之前会变成 `-Q1`。没有高层代号的页上，按部件放置和端子放置不再把 `=+S1-5Q1` 误报成名称不符。
- `eplan_device_place` 放 PLC 点时沿用总览点的功能定义，输出通道才能和总览配对、显示 `&EFA1/4.2` 这样的引用。
- `eplan_device_update` 能把宏带来的、还没有主功能的 PLC 盒和连接点并入总览的 PLC 盒。
- `eplan_connection_create` 支持中断点不带结构的项目（如 EES 基本项目），之前 `=-L1` 被存成 `-=-L1`。
- `eplan_macro_insert` 的说明改正：`x`、`y` 放的是宏的 `reference_point`，不一定是外框左上角。

## [0.5.0] - 2026-11-05

### 破坏性变化

0.5.0 按 ADR-0049 / MIG-02 完成下表 38 个工具的默认值迁移；省略或传 `dry_run: true` 均只预览，不请求审批、不修改项目或文件，返回 `execution: not_started` 与执行提示。执行须显式传 `dry_run: false`，审批、读回和撤销规则不变；`eplan_plan_apply` 输入已审阅计划，作为例外，保持现有执行语义。

| 工具 | 旧：省略 `dry_run` | 新：省略 `dry_run` | 执行方式 |
|---|---|---|---|
| `eplan_device_place` | 执行 | 预览 | `dry_run: false` |
| `eplan_connection_create` | 执行 | 预览 | `dry_run: false` |
| `eplan_placement_create` | 执行 | 预览 | `dry_run: false` |
| `eplan_placement_update` | 执行 | 预览 | `dry_run: false` |
| `eplan_placement_edit` | 执行 | 预览 | `dry_run: false` |
| `eplan_macro_insert` | 执行 | 预览 | `dry_run: false` |
| `eplan_page_create` | 执行 | 预览 | `dry_run: false` |
| `eplan_page_update` | 执行 | 预览 | `dry_run: false` |
| `eplan_page_text_replace` | 执行 | 预览 | `dry_run: false` |
| `eplan_page_delete` | 执行 | 预览 | `dry_run: false` |
| `eplan_page_renumber` | 执行 | 预览 | `dry_run: false` |
| `eplan_device_update` | 执行 | 预览 | `dry_run: false` |
| `eplan_property_set` | 执行 | 预览 | `dry_run: false` |
| `eplan_device_renumber` | 执行 | 预览 | `dry_run: false` |
| `eplan_cable_renumber` | 执行 | 预览 | `dry_run: false` |
| `eplan_terminal_renumber` | 执行 | 预览 | `dry_run: false` |
| `eplan_connection_number` | 执行 | 预览 | `dry_run: false` |
| `eplan_connection_generate` | 执行 | 预览 | `dry_run: false` |
| `eplan_cable_generate` | 执行 | 预览 | `dry_run: false` |
| `eplan_report_update` | 执行 | 预览 | `dry_run: false` |
| `eplan_check_run` | 执行 | 预览 | `dry_run: false` |
| `eplan_import_dxf` | 执行 | 预览 | `dry_run: false` |
| `eplan_import_pdf_comments` | 执行 | 预览 | `dry_run: false` |
| `eplan_import_list` | 执行 | 预览 | `dry_run: false` |
| `eplan_import_plc` | 执行 | 预览 | `dry_run: false` |
| `eplan_import_pxf` | 执行 | 预览 | `dry_run: false` |
| `eplan_language_set` | 执行 | 预览 | `dry_run: false` |
| `eplan_language_remove` | 执行 | 预览 | `dry_run: false` |
| `eplan_project_translate` | 执行 | 预览 | `dry_run: false` |
| `eplan_part_import` | 执行 | 预览 | `dry_run: false` |
| `eplan_part_sync` | 执行 | 预览 | `dry_run: false` |
| `eplan_translation_import` | 执行 | 预览 | `dry_run: false` |
| `eplan_placeholder_apply` | 执行 | 预览 | `dry_run: false` |
| `eplan_action_run` | 执行 | 预览 | `dry_run: false` |
| `eplan_action_try` | 执行 | 预览 | `dry_run: false` |
| `eplan_api_try` | 执行（含读取 API） | 预览 | `dry_run: false` |
| `eplan_project_create` | 执行 | 预览 | `dry_run: false` |
| `eplan_cabinet_bind` | 执行 | 预览 | `dry_run: false` |
| `eplan_plan_apply` | 申请执行已审计划 | 保持申请执行已审计划（例外） | 省略或 `dry_run: false`；true 仅重核预览 |

### 新增与改进

- `eplan_device_place` 的 `join_device:true` 自动分配同类未放置功能，显式引脚名按序精确匹配；结果返回 `assignedFunction`、分配后的 `pins` 和未放置数量，读回偏差提交并警告。
- `eplan_device_place` 的提示、工具说明和用法改为以同一标识配合 `join_device` 放置其余未放置功能。
- 新增 `eplan_annotation_create`（full）：批量插入超链接、二维码、样条曲线和扇形，默认预览，复用布局护栏、审批、读回与一次撤销。
- 注释创建支持线性、角度、基线、递增、连续和圆尺寸标注；尺寸文字由 EPLAN 计算，写前拒绝重合的角度点与非整圆引用。
- 注释创建支持占位符及宏框，可设置名称、记录和变量。
- `eplan_page_get`、`eplan_object_find` 补齐注释的位置与关键字段；`eplan_placement_delete` 支持删除这些对象，并在执行事务内重新取得原生对象。
- action 目录新增本机注册表来源及类别、模块信息，支持 `source:"registry"` 和 `registry_kind` 筛选；同名合并，交互项标为不可按名调用，缺失文件报告缺口。

- 同步 action 目录工具规格与用法，说明注册元数据、筛选和交互项排除；目录总数以本机安装注册表为准，完整名单不入库（ADR-0030）。

- `eplan_symbol_search` 每行增加 `variantLabel`：变量编号 0–7 对应 A–H，其他编号返回空字符串。

- `eplan_device_place` 的部件路线可只传 `symbol_variant`，使用部件模板提供的库和符号；变量不存在时回滚。

- `eplan_device_place` 两条放置路线及 `eplan_connection_create.interruption_point` 支持可选 `property_arrangement`，在放置事务内设置并读回；省略时沿用原行为。

- `eplan_placement_edit` 新增 `set_arrangement`：精确匹配符号提供的本地化属性排列名，读回排列与 19307；不存在的名称在写入前拒绝。

- `eplan_placement_edit` 新增 `set_variant`：按当前库和符号预检变量，保留符号与功能定义，返回变量和位置；同页批量一次撤销，并提示按需生成连接。

- `eplan_device_place` 的部件路线支持端子排/端子编号及可选符号替换，保留部件模板的逻辑定义；无主功能的端子也能正确命名和读回。
- `eplan_device_place` 的 `join_device:true` 或 SPECIAL 符号路线可同时追加部件；提交后重新定位功能，追加与放置合为一个撤销步骤。
- `eplan_connection_create` 为中断点设置名称后调整显示名；调整返回 false 时继续保留既有写入行为。
- `eplan_device_update` 追加部件支持正整数 `count`，省略为 1；计划和提交后读回均包含实际数量。
- `eplan_property_set` 支持精确定位非主端子的 20367、20809、20035 及非主 Busbar 的 20011，按字典类型写入并校验读回。

- `eplan_connection_create` 的电位定义点新增电位值、电位类型、颜色和截面字段；按字符串或原生整数类型写入，并与名称在同一事务读回校验。
- `eplan_page_create`、`eplan_page_update` 新增 `pages[].grid_size_mm` 有限正数参数，通过 `Page.GridSize` 写入并读回；省略时行为不变，批量仍一次撤销。
- `eplan_device_update` 支持按完整名称为唯一已有非主端子追加部件；不改名，提交后核对 `ArticleReferences`，保留一步撤销。
- `eplan_connection_create` 的中断点新增整数 `symbol_variant`，可指定 BP 变体 0 和 Right 引脚；不存在或方向不匹配返回 `INVALID_ARGUMENT`，省略时保留原选择规则。
- `eplan_property_set` 新增 B8 PLC 类别白名单，支持精确定位非主 PLC 点和类型化总线系统值；已知关联允许传播，其余直接属性受守卫保护，仍为一次事务、一步撤销。
- `eplan_macro_insert`、`eplan_device_place` 支持 `layout_guard: "warn"`，用于复现已有图纸。
- `eplan_macro_insert` 的外框按宏的参考点和 `WindowMacro.Location` 计算；`warn` 且不带宏框时，改由写入后实测的对象判断是否超出页面。
- `eplan_device_place` 判断重名时，只有端子排和端子才允许省略高层代号，`=GAA+A1-FC2` 和端子排 `+A1-FC2` 不再算重名。
- `eplan_connection_create` 只放定义点时不再要求页面上的引脚互不重合。
- 端子可以使用自身逻辑定义不是端子的符号（`XTR1`），端子保留端子定义，只采用符号图形。
- `eplan_device_update` 允许 PLC 模块点改到还没有卡的标识。
- `eplan_placement_delete` 不再因页面上有不可读的空块而失败。

- `eplan_macro_get` 支持选择表达和变体，返回宏参考点与功能位置；位置不可读时返回 null 并告警。
- `eplan_device_update` 允许将全部为非主功能 PLC 点的器件并入已有 PLC 盒，保留后缀并核对两侧读回；其它重名仍拒绝。

- `eplan_connection_create` 新增 `generate:false`，可先放节点和中断点，最后统一生成；默认生成策略不变。
- 建块和删除允许普通组内对象，仍拒绝块成员及属性文字。
- 整圆保留相等的起止角；矩形、文字和路径文字的旋转接受图层标记 `-16002`，普通角度按模 360 核对。
- PLC 同名点允许第二种表达且为非主功能，同名通道不算地址重复；已知地址不一致及其它通道地址冲突仍拒绝。
- 宏内空块的不可读名称和元数据附带警告返回，不再使整个绘图读取失败。
- 文字内容改为每种语言最多 500 字符；`layout_guard:warn` 将缺少显示语言降为警告，默认校验不变。
- 连接定义点允许省略全部属性，仅放置定义点。
- `eplan_page_get` 列出块的全部成员，之前同一块只显示一个成员。

- 绘图创建、移动与连接创建支持 `layout_guard: "warn"`，用于复现已有图纸；默认仍拒绝布局违规，超页始终拒绝。
- 页面创建和更新的 `description` 支持语言代码到文本的对象，一次写入多语言并逐项读回，字符串行为保持不变。
- 器件改名改用 NameService，保留 PLC 等功能后缀，提交后按新标识读回；已占用标识仍拒绝。
- 图形创建支持 `kind: "block"`，将 2–1000 个同页定位器组成命名块，一次撤销恢复。
- 新增 `eplan_placement_delete`，默认预览，执行时只删除独立图形和自由文字，拒绝器件、连接、属性文字及块成员。

- `eplan_connection_create.interruption_point` 的 `counterpart_pages` 可省略；省略只放置中断点，提供时继续核对配对页。

- `eplan_connection_create.definition_point` 支持 `part`、`part_variant`（默认 1）和 `part_count`（默认 1）；可仅设置部件，并核对定义点及连接的部件引用。

- `eplan_connection_create` 新增 `potential_definition`，经内嵌窗口宏创建电位定义点，可设置电位名和信号名；仅放置时不生成连接并一步撤销。

- `eplan_macro_insert` 新增 `macro_box`（默认 true）；false 在插入事务内移除宏框，返回对象数不含被移除的框，内容和一次撤销语义保留。

- `eplan_placement_update.property_moves` 增加对齐、字高、可见性、图层和画笔；坐标仍为页面绝对坐标。隐藏请求单列不比较可见性读回，其他字段严格核对。

- `eplan_placement_create` 支持图形和文字的画笔、图层、折线闭合及矩形/文字角度和文字对齐；画笔接受默认值 `-16002`，角度入参为度，写入后核对原生读回。

- 写前布局检查的建议位置搜索共享 2 秒预算；耗尽后停止建议，保留全部违规规则、对象及拒绝结果，避免密集冲突长期占用主线程。

- `eplan_device_place` 新增 `join_device`，可用库符号向已有器件加入非主功能；默认仍拒绝重复标识，不支持部件、端口列表、端子或 PLC 路线。

- `eplan_placement_create` 的写入前布局预检（含预览）及批量写调用时限统一为 180 秒，其他读调用不变。

- `eplan_placement_create` 新增 ellipse；arc 起止角模 360 相等时创建整圆，分别核对 Ellipse/Circle 与原生半径、弧度角读回。

- `eplan_placement_create` 的写入前布局预检（含预览）及批量写调用时限统一为 180 秒，其他读调用不变。

- `eplan_placement_create` 的 path_text 可省略 `height_mm`，使用 EPLAN 默认高度标记 `-16002` 并严格核对读回。

- 连接定义点的 `cross_section` 接受小数点或小数逗号，写入与读回按数值比较，`1,5` 与 `1.5` 相等。

- `eplan_placement_create` 新增 ellipse；arc 起止角模 360 相等时创建整圆，分别核对 Ellipse/Circle 与原生半径、弧度角读回。

- `eplan_placement_create` 的写入前布局预检（含预览）及批量写调用时限统一为 180 秒，其他读调用不变。

- `eplan_placement_create` 的 path_text 可省略 `height_mm`，使用 EPLAN 默认高度标记 `-16002` 并严格核对读回。

- 连接定义点的 `cross_section` 接受小数点或小数逗号，写入与读回按数值比较，`1,5` 与 `1.5` 相等。

- `eplan_device_place` 的 PLC 点仅要求连接点代号，地址、手工符号地址和文字可省略；省略项不写属性、不做地址重复检查。

- `eplan_placement_create` 可在 Circuit、Overview 和 Graphics 页创建图形与文字，并照常检查布局。

- `eplan_connection_create` 允许连接的实际端点落在黑盒边缘或框内引脚上，仍拒绝真正穿越外框的路径。

- `eplan_connection_create` 仅放置节点且没有逻辑连接端点时只放置、读回，跳过连接生成并返回 `undoSteps: 1`。

- `eplan_device_place` 端子来源可选择库符号及变体，按 Terminal 类别校验；省略时保持 IEC_symbol/X 默认。

- `eplan_device_place` 支持 SPECIAL/BBDEF 母线定义及同标识 BCP 连接点，返回原生类别与主功能标志。

- `eplan_device_place` 支持 SPECIAL/DC 黑盒及同标识 DCP/DCPP3 连接点，读回原生类型、类别、主功能、外框与框内功能。

- `eplan_connection_create` 支持在导线上放置 SPECIAL `CDP` / `CDPNG` 连接定义点，写入颜色、截面和标识；预览列出属性，提交后读回核对，整次调用一步撤销。
- `eplan_connection_create` 支持独立 item 在已有自动连线上或随新建导线放置 SPECIAL `CDP` / `CDPNG` 连接定义点，写入颜色、截面和标识；预览列出属性，提交后读回核对，整次调用一步撤销。
- `eplan_macro_insert` 新增 `representation`：可在总览页插入宏的 `Overview` 表达；布局检查按所选表达和宏变体读取外框。
- `eplan_macro_insert` 可用 `part` / `part_variant` 代替 `macro`：插入部件的组符号宏，在同一事务中给主功能补上部件引用，提交后读回。
- `eplan_macro_insert`：宏的声明外框超出可绘制区但仍在已知幅面的页内时只给警告（部件总览宏铺满 A3 页）；插入的对象仍在写入后实测检查。

- `eplan_placement_create` 新增折线、圆弧、路径功能文本和 imports 图片，沿用默认预览、布局守卫、批量读回与单步撤销。
- Host 审计记录通过共享规则去除敏感键值、认证凭据、URL 用户信息及 PEM 块；审批指纹继续绑定原始参数，审计链基于去敏后的记录计算。
- Host 控制台、Bridge（含离线 stderr 与启动失败后备日志）及 Workbench 文件日志在写出前复用同一凭据脱敏规则。
- `eplan_connection_create` 中断点内置默认改为 EPLAN 插入命令使用的 `BP`，支持 SPECIAL 中含一个或多个连接点的全部中断点符号；按匹配连接点选择变体及定位，双连接点读回不再失败。可显式选择 `BPIN`、`BPOUT`、`BPF` 等符号。
- 新增 `eplan_report_create`：按报表块生成报表页，支持筛选、排序与页描述，返回同类型和表格的报表页及本次新增页；默认预览，沿用审批、单步撤销与审计。
- `eplan_page_get` 返回报表页的 `report` 设置：类型、表格、方案名、器件标识与页描述；单字段不可读时只记录警告。
- 全局插件配置可按启用顺序参与默认值解析，保留胜出与被覆盖来源；项目绑定锁定的插件跳过全局层，缺失数据只给告警。
- `eplan_pack_list` / `eplan_pack_get` 显示插件分类、提供项、标准标签和每个精确版本的全局启用标记。
- 新增 `eplan_pack_enable`：经现有 EPLAN 审批全局启停已安装的精确插件版本，保留启用顺序，以 revision 校验防止覆盖并发变更。
- 新增 `eplan_pack_install`：从插件库安装精确版本，核对索引摘要；内置库免审批，其它来源沿用安装审批，相同内容重复安装不变更。
- 工程包新增插件种类、提供项与标准标签，旧包保持原摘要；新增离线工具 `eplan_pack_library_list`，可浏览内置、本地及登记的只读共享库，查看已安装版本和更新候选。
- `eplan_device_update` 可以给已有器件的唯一主功能分配部件，可同时改名；规划时校验部件和变量，提交后读回核对引用。
- `eplan_device_place` 支持带宏或功能模板的部件；可选 `tag` 会一起改名器件的全部功能，包括未放置的功能，省略时沿用 EPLAN 的编号；`unplaced_functions` 列出提交后读回的完整名称。

- `eplan_connection_create` 支持用 `t_node.variant` 选择同方向引脚的 SPECIAL 变体，以及用 `interruption_point.sort_code` 在放置事务中设置排序码 24809 并读回；省略参数沿用原行为。

### Fixed
- 写操作异常缺少执行状态且没有回滚证据时，报告 `OUTCOME_UNKNOWN` / `unknown`，保留已证实回滚的结果，避免误报为已回滚并引发重试。
- Host 与 Bridge 双向拒绝 JSON-RPC 协议信封中的重复成员和未知成员，并附诊断编号；保持协议版本与 16 MiB 帧上限，升级时需同时更新 Host 与插件。
- `eplan_page_get` 返回四项原始报表方案数据（每项最多 4000 字符，超出截断并警告），`eplan_report_create` 可接收这些数据并设置报表块，修复来源方案名在目标项目中不存在时的端子图生成失败；审批只展示数据长度。
- 带偏移引脚的 T 节点变体（TLRO/TLRU/TOUL/TOUR 变体 0–3）：预测连线从真实引脚出发，不再被布局 R4 误判穿过自身外框；连线与中断点规划都把这类节点识别为节点并连通其各引脚。同页两个同名中断点按 EPLAN 规则互相配对，不再拒绝。提交后读回失败时，错误信息附带原因。2026-11-02 客户页重绘实机通过（`AcceptanceRedrawTests`，客户清单）。

## [0.4.1] - 2026-11-02

- 按 A77 拒绝三个已使 EPLAN 崩溃的 API 写侧，保留 4014 分母并单列 `refused_unsafe`；批量验证跳过这些侧，失联时停止并暂停写入，导入时丢弃未实际观察的后续结果。

- 修复 `eplan_api_try` 链式句柄分发覆盖设置文本的回归：以 Project 定位器读取 `Project.Settings` 仍返回字符串 `PROJECT`，设置列表和属性入口保持既有文本，其他类型的句柄与集合元素继续可用；补实际分发路径的 Small 回归，修复后 Large 待验。
- 原生调用前检查只读与页上下文；全项目对象枚举跳过无效项并记录数量，写事务内捕获原生异常时记录带 correlation id 的 Warning。审批、暂停与回滚行为保持；2026-11-01 实机通过（`ApiTryTests` 10/10、`DevicePlaceTests` 8/8）。
### Fixed
- `doctor --offline` 在没有安装 EPLAN 的机器上（CI 运行器、冒烟检查）对 EPLAN 安装检查只给警告，不再以失败退出；普通 `doctor` 仍报失败。
- 读取属性时沿属性列表的继承链查找（例如 Function → FunctionBase），恢复设备结构标识（=、+、== 等）的读取；校验与写入规划使用同一分类，写入白名单不变。2026-11-02 实机通过（`CabinetScopeTests`、`ObjectReadTests` 14/14、属性读取 22 项）。
- 带电缆定义的 `eplan_connection_create` 时限放宽到 180 秒（密集页面上一批电缆需 6 次提交和多次整页读回，实测 66.5 秒）；布局警告最多保留 20 条并注明其余数量，避免把芯线读回等核对字段挤出结果。
- 布局读取与 R2 排除 DynamicConnectionLine 的符号身份，修复 BAT 引脚接在线端时因外框交叠被误拒绝；保留真实符号重叠拒绝及已有 R3/R4 线段检查；2026-11-02 实机通过（`PageReviewTests` 8 项通过）。
- Cable 移动时，移动前后按名称归属该电缆的定义点、移动后电缆上新出现的未命名定义点，以及这些定义点自己的属性文字，均不计入闭包身份、数量与跟随比较；定义线、自身文字、其他放置及另一电缆的定义点仍逐项核验，独立定义点移动保持严格校验。实机发现移动电缆会丢失芯线归属、生成连接也不恢复（A73）：结果警告如实说明，`eplan_page_review` 只给目标位置建议并提示重画。2026-11-02 实机通过（`PlacementMoveTests` 1/1，`PageReviewTests` 8 项通过，电缆修复步骤按设计跳过）。
- 布局 R3 对本次创建或改变对象的默认文字位置冲突只给警告，列出文字归属、冲突对象及 `property_moves` 修复建议；显式定位文字仍拒绝冲突。补充 W4 精确几何回归；2026-11-01 实机通过（`AcceptanceRedrawTests` 13 个阶段完成）。

### Added
- PLC 连接点可显示卡标识（20213）、主/辅助引用（20300）和插头（20406，新参数 `plc_plug_designation`）；放置提交后按对象号读回，不在事务外保留原生对象。`eplan_plc_get` 也列出放在卡所在页之外的点。2026-11-02 实机通过（`PlcDisplaySpikeTests`、`DevicePlaceTests` 8/8、`PlcTests`、`AcceptanceRedrawTests` 完整通过）。
- 官方 action 参数离线导入：目录补充允许值、字面默认值、类型、必填性及按 TYPE 匹配的示例；调用模板采用第一条示例并替换 scratch 路径。批量验证只取官方目录行，文件、页和选择上下文缺口继续记为 `failed:needs_context`，执行保护不变。
- 每周五发布 v0.4.x 预览版，首班为 2026-11-06 的 v0.4.1；新增只准备本地版本与发布说明的 `release-prep.ps1` 和无需 EPLAN 的 Host `smoke.ps1`（使用显式跳过实时 Bridge 与授权检查的 `doctor --offline`），提交、标签、推送、插件哈希交接及发布仍由维护者执行。
- 通用工具调用模板：API 详情按生成分发表返回逐签名参数、枚举全集、来源与示例；action 详情返回已知参数、选择建议及禁用状态。参数错误附带最接近模板；评测报告新增 argument retries（目标 0），并加入先查详情再零参数重试试规划的任务。补全离线测试及契约快照，未运行 EPLAN。
- C1 Files：`eplan_api_try` 对方向明确的文件参数限制在 Host imports/新建 exports 子目录，输入哈希绑定逐次审批，输出返回路径、大小与 SHA-256；目录、打印/发送、主数据、设置及隐式目的地仍排除。TSV 方法组 read/write/excluded 从 49/184/743 变为 49/194/737，新增 14 个可执行签名；Large 导入及单步撤销测试仅编写、编译，未运行。
- C1 静态与入口片：公开静态成员无需 target，项目/页面对象通过最多两层的目录属性路径到达，补项目图层、图框和结构标识符入口；设置/方案只读，维持 scratch、逐次审批、编译分派、快照和单撤销。补充 Small 与 LargeWrite 撤销测试；未运行 EPLAN，schema 不变。
- 新增 full / Read 的 `eplan_selection_get/set`：读取当前项目/编辑页、分页选择集，按通用对象摘要定位并 replace/add/clear，仅改变 UI，报告未选中对象；`eplan_action_try` 可在审批后设置精确 selection，审批与审计记录上下文。Large spike 和单撤销验证已编写，未运行。
- 设置只读切片：`eplan_api_try` 通过 scratch Project 定位器读取 USER/STATION/PROJECT 设置、枚举节点与方案列表；路径逐级枚举核对、列表有界分页，所有设置写入仍以 settings_write 拒绝。schema 不变，补只读形状/校验测试及 LargeWrite 读取与单撤销测试；Large 仅编写未运行。
- 新增 `eplan_placement_edit`（full）：同页删除、复制、90 度旋转、镜像、对齐和等间隙分布；复用绘图事务和单步撤销，删除逐次审批并备份，返回连接影响及复制定位符。Small/Medium 覆盖失败路径；原生行为 Large spike 仅编写未运行。

- `eplan_api_try` 支持最多 4 层类型闭包、对象数组/集合的独立元素句柄（至多 200 个）、简单键索引属性读取及公开接口接收器；设置句柄仅开放读取，主数据、生命周期和外部文件限制保持。新增逐类型来源及前后缺口表，契约快照同步；Small 已补齐，LargeWrite 两步链及单撤销测试仅编写未运行。
- `eplan_api_try` 按 ADR-0033 支持对象返回句柄、句柄接收器和对象参数：同 Host 会话与 EPLAN 进程、闲置 10 分钟、每会话 500 个，使用时复核类型与 scratch 归属；审批和审计标明类型及来源，设置只读、主数据仍排除，写入保持单次撤销。Small 已补齐，LargeWrite 已编写未运行。
- `eplan_api_try` 支持受支持元素的一维数组/集合、PointD 返回、明确 out 与简单 ref 命名输出；逐项校验最多 200 项，集合结果按预算缓存分页，翻页不重放写入，保持逐次审批与单撤销。数组对象写入的规划与前后观察限定到参数涉及的页面，重复对象只描述一次；保留 30 秒规划及 120 秒执行期限。Large 既有超时失败待复验，本次未启动 EPLAN。
- 共享 LayoutGuard 实现 R1–R9、栅格空位建议及五个绘图入口的写前检查；图框采用明确标注的边距回退，未验证的设备/文字/宏与电缆完整预测暂拒绝。补充未运行的 Large 与两图框 SPIKE。
- C1 生命周期片：`eplan_api_try` 开放项目内 Create*/Remove*/Delete*/Erase* 与公开构造工厂，全部 scratch 逐次审批、单撤销写事务；审批明确创建/移除和撤销未验证，创建返回新鲜定位器，移除报告前后对象/资源观察，提交后记录 undoExpected。保留文件、主数据、设置、销毁和会话锁排除；补 Small 与未运行的 LargeWrite 撤销测试。
- C1 生命周期片：`eplan_api_try` 开放项目内 Create*/Remove*/Delete*/Erase* 与公开构造工厂；工厂复用原目录 Create 组、模板省略 target，拒绝对既有实例调用 Create；全部 scratch 逐次审批、单撤销写事务；审批明确创建/移除和撤销未验证，创建返回新鲜定位器，移除报告前后对象/资源观察，提交后记录 undoExpected。保留文件、主数据、设置、销毁和会话锁排除；补 Small 与未运行的 LargeWrite 撤销测试。
- 新增只读 `eplan_page_review`：页面规则、目标差异、分页及三轮审查修复闭环；图片留待后续。
- C1 第五片：`eplan_api_try` 新增服务类 7 个读组、90 个写组，按公开无参构造和 IDisposable 生成编译入口；Project 定位器锚定 scratch，拒绝跨项目参数及共享数据或外部资源签名，逐签名列出分类理由。写入复用单撤销事务，补充 Large 服务读取和连接两端交换撤销测试，仅编写未运行；工具契约不变。
- C1 第四片：对象发现扩展到目录驱动的 121 个查询名称（119 个原生类型），11 个名称给出明确 unsupported 原因；生成完整类型表及最派生 Properties 分发，保留原有 14 种定位器摘要。api_try 现有 384 个读组、314 个写组，支持全部新增类型的定位器参数；覆盖与契约快照同步，Large 仅编写未运行。
- C1 第三片：`eplan_api_try` 新增 9 个读方法组、18 个写方法组，支持精确重载选择、目录枚举、PointD 与同项目对象定位器参数；返回标量文本、定位器或 null，写方法复用单撤销事务。生成逐签名排除清单并更新覆盖报告，Large 已编写未运行。
- C2：新增 `eplan_action_try`，默认关闭，仅 full；目录未验证 action 只在 scratch 副本逐次审批后执行，带禁止表、前后指纹与未验证审计；超时/模态窗口按 unknown 暂停写入。Large 已编写未运行。
- 新增 `eplan_action_catalog_search` / `eplan_action_catalog_get`（full、Read）：查询官方 177 行与运行时本机 UI action，返回 TYPE、已知参数、白名单级别、验证引用及安装版本缺口；不启动 EPLAN，不保存或分发本机清单。
- 新增默认关闭的 `eplan_api_try`：scratch 限定、逐次独立审批、目录生成的编译分发表、业务快照/设计文件指纹比较和 unverified 审计；超时结果未知时暂停写入。未接入的组明确返回尚不可分发；Large 已编写未运行。
- 新增 `eplan_api_search` / `eplan_api_get`（full、Read）：离线发现全部 4,649 个 API 重载组及 69 种属性字典，查询完整签名、排除原因、覆盖状态、证据与到达工具；压缩索引嵌入 Host，无需 EPLAN。
- `eplan_connection_create` 支持在既有自动连接线段内显式放置方向对齐的 T 节点拆线并引出支路，返回被拆线段与节点位置；保留原逻辑连接，支路远端尚无器件时允许零新增逻辑连接。新增离线回归与待运行的 Large 验证。
- 七个绘图写工具（设备放置、连线创建/生成、图元创建/移动、宏插入、DXF 导入）支持 `show_page=false`：启用后先开页供实时观看，dry-run 也开页；开页失败不阻止写入，结果以 `pageShown` 和提示报告。
- `eplan_connection_list` 增加 `response_format=detailed`，返回与电缆规划同源的连接定位器，可直接用于 `cable_definition` 芯线；默认简洁输出不变。
- M8 T8a：`eplan_connection_create` 增加电缆定义/芯线只读规划，逐芯预测连接归属、编号/标签、颜色及截面，校验复合键、整次调用限额与完整相交范围并固定 stale 指纹；执行仍为 `CAPABILITY_MISSING`，留 T8b 核验 A55 多阶段提交，不增加工具或 Bridge 操作。
- M8 T5b：注册 `eplan_placement_update`（full、Write）：整体移动无组符号及属性文字、自由文本/线/矩形，读回与提交后自动线校验；失败整体撤回，无变化不留撤销步，成功一步撤销。逻辑连接另用既有生成工具更新；新增 Large 未运行。
- M8 T5a：增加 `eplan_placement_update` 未注册契约和绝对移动规划，包含父符号全部属性文字、栅格/外框/碰撞及自动线影响预测；拒绝组与宏组，校验陈旧证据并识别 no-op，执行留 T5b。
- M8 T8b：`eplan_connection_create` 电缆执行沿 A55 分阶段提交、绑定和分配显式芯线，最终读回型号/连接/标签/颜色，失败自动撤销本次提交，补偿失败报 unknown；预览/审批/结果列出 6–8 撤销步。补齐 Small/Medium 和待实跑 Large，保持工具与 Bridge 操作数量不变。
- 新增 `eplan_rule_check`（full，Read）：按柜检查本机已提升的锁定规则，分页返回四值和证据；`fix_plan` 仅编译声明的修复计划，unknown 或修复冲突时拒绝，不执行工程修改。
- M8 T7b：`eplan_connection_create.items[].kind` 增加 `interruption_point`，显式共享业务名、方向、坐标与对端页范围；拒绝歧义配对，提交后返回 EPLAN 双向对端和计算引用，保持两次提交/失败自动撤销。新增 Small/Medium 与待运行的 Large 配对撤销测试；不新增工具或 Bridge 操作。
- M8 T4c：注册 `eplan_placement_create`（full、Write、非幂等），1–50 项文字/直线/矩形同一事务创建、全部读回后提交；失败整批回滚无空步，一次撤销。明确语言限制，页界/文字完整外框的 dry-run 缺口仍保留；混合 Large 已编写，未运行。
- 模块只读检查增加供 M3 使用的内部服务：保留跨页引用、占位符值集、实际属性与模块声明，未解析引用明确列为缺口；缺 Bridge 能力或授权时拒绝，不注册新工具或写操作，实机闭包对照待验证。
- 新增 `eplan_page_open`（full，Read）：按显式项目与精确页名打开或聚焦编辑器，重复调用只重新聚焦；不保存或修改工程数据，不留撤销步。离线宿主明确拒绝；新增 Large 测试待运行。
- 新增 `eplan_asset_review`（full，本地数据）：经工程师独立窗口审核候选、关闭缺口或提升新正式规则；`eplan_pack_build` 拒绝无来源的 mandatory 规则与缺少匹配本机确认的 official，手改 standing 无效。
- M8 T4b：增加 Bridge 内部 TEXT 创建适配，要求显示语言或语言无关文字，在事务内核对语言、字高与位置后才提交，失败回滚无空撤销步；绘图发现增加字高。Host 执行仍为 `CAPABILITY_MISSING`，尚未注册工具；Large 已编写，未运行。
- M8 T4a：新增 `placement` 词表及 `eplan_placement_create` 的契约/只读规划，校验显式语言、完整外框并报告栅格吸附；工具尚未注册，执行留 T4b/T4c。
- `eplan_connection_create`（full / Write）：显式正交路径及角/T/电位连接符号，一次调用放置、生成两次提交（2 undo steps）；生成失败自动撤销放置，端点读回不符整体补偿。
- M8 T3a：新增 `eplan_connection_create` 的规格、未注册契约与 dry-run 路径/符号规划器，预测单页 SPECIAL 角/T/电位节点、吸附坐标、图形自动线和生成后的逻辑端点；执行仍返回 `CAPABILITY_MISSING`。A52 的独立连接生成及两个撤销步骤明确列入预览，未开放原子执行。
- 新增 `eplan_symbol_search`（full，只读）：查询项目已有符号库、符号变体、类型及连接点，按封闭种类过滤并分页；不导入库或修改设置。
- 新增 `eplan_cabinet_list` / `eplan_cabinet_bind`（full）：多柜映射、五层配置溯源、预览及换锁确认；`eplan_context_get` 按所选柜隔离配置与对象。
- `eplan_import_pdf_comments`（full，Write）：导入本项目经 EPLAN 导出、Acrobat/Reader 批注的 PDF，只导入便笺 Text，忽略插入标记和下划线等。文件沿用 imports 接收校验；dry run 只校验并统计现有注释，新增数执行后才知道；scratch 外按策略审批，一次 Ctrl+Z 撤销，失败或重复导入新增 0 时回滚且不留空步。结果按不可信数据清洗、限量返回页名、文字、作者和时间。M4c 工具实现完成，实机依据 S44；新增工具的 Large 测试待运行。
- 工程包格式第 2 版（M6 第 3 阶段，ADR-0029）：能读取 `schemaVersion` 2 的 `pack.json`、`eplanmcp.pack/v2` 的知识文档（新增配置项定义、配置层、事实集、规则、工作流、样例等种类）和第 2 版项目绑定；旧格式照常读取，不改写已安装的包。第 2 版绑定在 bind/migrate 之前只读。
- `eplan_pack_build` 和包检查校验配置项定义（`config_schema`：类型、登记单位、枚举、上下限、允许的层）和配置层（`config_layer`：来源、层权限、默认值与约束、未知键），问题带 JSON Pointer。包内配置层只能是 `company` 或 `cabinet_type`；配置合并在后续版本加入。
- 包检查校验规则知识文档（`rule`）：受限的类型化 JSON 表达式，只能读登记的属性和关系，限制层数、关系跳数和节点数，正则只接受字面模式；旧版裸规则资料照常可查询。规则求值在后续版本加入。

- `eplan_api_search` / `eplan_api_get`（full，只读）：离线查询 API 重载组、属性字典、完整签名、覆盖状态、排除原因及可用工具，无需启动 EPLAN。
- `eplan_object_find` / `eplan_object_get`（full，只读）：按类型分页查找对象、获取定位器并读取属性，覆盖页、功能、连接、端子、PLC、电缆及其他目录类型；不支持的类型明确说明原因。
- `eplan_action_catalog_search` / `eplan_action_catalog_get`（full，只读）：查询官方动作和本机 UI 动作的参数、白名单级别、验证依据及安装版本缺口，无需启动 EPLAN，不保存或分发本机清单。
- API 和动作详情提供 `try_template` 调用模板、参数、已知取值及选择建议；参数错误时返回最接近的模板，便于修正调用。
- `eplan_api_try`（full，默认关闭）：经逐次审批在 scratch 项目试用已接入的属性读取、标量属性写入、对象方法和服务类方法；支持精确重载、枚举、`PointD` 和同项目对象定位器，未接入的签名明确拒绝，写入失败回滚、成功单步撤销。
- `eplan_api_try` 支持方向明确的文件参数：输入限于 Host 的 `imports`，输出限于每次新建的 `exports` 子目录，结果附路径、大小和 SHA-256；目录、打印/发送、主数据、设置及隐式目的地仍不开放。
- `eplan_action_try`（full，默认关闭）：经逐次审批在 scratch 副本试用目录中的非白名单动作，执行前检查禁止表，结果和审计明确标记为未验证。
- `eplan_symbol_search`（full，只读）：分页查询项目已有符号库、变体、类型、描述及连接点，支持名称或描述过滤 `text_contains` 和语言选择 `language`。
- `eplan_page_open`（full，只读）：按项目和精确页名打开或聚焦编辑器；不修改工程数据，不产生撤销步骤，离线时拒绝。
- 设备放置、连线创建/生成、图元创建/移动、宏插入和 DXF 导入支持 `show_page=true`，执行或 dry-run 前打开目标页，默认关闭；开页失败仍可继续，结果通过 `pageShown` 和提示说明。
- `eplan_placement_create`（full）：一次创建 1–50 项文字、直线或矩形，文字须指定语言或声明与语言无关；失败整批回滚，成功一次撤销。部分页界和文字完整外框无法在 dry-run 中确认。
- `eplan_placement_update`（full）：整体移动无组符号及其属性文字，或自由文本、直线、矩形；预览栅格、外框、碰撞和自动线影响，拒绝组与宏组；失败整体撤回，无变化不留撤销步，成功一次撤销。逻辑连接须另行生成。
- `eplan_connection_create`（full）：按显式正交路径放置角、T 和电位连接符号并生成连接；共两个撤销步骤，生成或读回失败时自动撤销本次改动。
- `eplan_connection_create` 可在既有自动连接线段上放置方向对齐的 T 节点并引出支路，保留原逻辑连接；远端尚无器件时允许零新增逻辑连接。
- `eplan_connection_create` 支持 `interruption_point`：显式指定共享业务名、方向、坐标及对端页范围，拒绝歧义配对，结果返回 EPLAN 双向对端和计算引用。
- `eplan_connection_create` 支持电缆定义及显式芯线：预览每芯归属、编号、颜色和截面，执行后核对结果；一次调用有 6–8 个撤销步骤，失败自动补偿，补偿结果不确定时报 `unknown`。
- `eplan_cabinet_list` / `eplan_cabinet_bind`（full）：查看和绑定多柜映射，预览五层配置来源，换锁前要求确认；`eplan_context_get` 按所选柜隔离配置和对象。
- 工程包支持第 2 版清单、知识文档和项目绑定，继续读取旧格式且不改写已安装包；新增配置项、配置层、事实集、规则、工作流和样例校验，问题带 JSON Pointer。
- `eplan_asset_review`（full，本地数据）：由工程师在独立窗口审核候选、关闭缺口或提升正式规则；`eplan_pack_build` 拒绝缺少来源的 mandatory 规则及缺少匹配本机确认的 official 资料。
- `eplan_rule_check`（full，只读）：按柜检查本机已审核并锁定的规则，分页返回四值结果和证据；`fix_plan` 只生成声明的修复计划，遇到未知结果或冲突时拒绝，不直接修改工程。
- `eplan_import_pdf_comments`（full）：从本项目经 EPLAN 导出并由 Acrobat/Reader 批注的 PDF 导入便笺 Text，忽略插入标记、下划线等；dry-run 不预测新增数，执行成功一次撤销，重复导入无新增时不留撤销步。

### Changed

- `eplan_device_place` 支持无部件库符号、单端子及父端子排、PLC 数字输入点和 NO/NC 触点；可设置连接点代号、PLC 地址、符号地址、功能文本及原生属性显示，读回不符整体回滚，成功一次撤销。
- `eplan_device_place` 支持按位置标识和两角放置原生虚线位置框，预览页界及同页冲突；框内设备保留自身结构，成功一次撤销。
- `eplan_plc_get` 增加原生父关系、手工符号地址、计算的卡页引用及同名无父辅助表达计数；放置后的派生值可用读工具复核。
- `eplan_page_get` 可选 `include_drawings=true`，读取栅格、边界来源、绘图对象定位器、位置和属性；默认每页 50 项、最多 200 项，支持预算裁剪和过期游标。
- `eplan_connection_list` 增加 `response_format=detailed`，返回可直接用于电缆芯线规划的连接定位器，默认简洁输出保持不变。
- `eplan_workflow_plan` 支持多柜绑定、五层配置、锁定工作流及规则来源；`eplan_plan_apply` 在审批后和每步前复核柜范围、配置、知识版本和对象，发现变化或越界时拒绝并要求重新规划。
- 发布 ZIP 根目录附带 `README.md`，说明运行要求、EPLAN 授权条件与支持矩阵。

### Fixed

- 写入（尤其是插入大宏）后的布局检查不再让 EPLAN 长时间忙；写后的空位建议最多计算 2 秒，超时的项目提示用 `eplan_page_review` 检查。
- 页上已有 T 节点或角节点时可以继续连线，电缆芯线可选在含母线节点的页上；中断点摘要不再因体积超限被截断，连接不符时指出具体对象。
- 连线可接到偏离栅格的引脚（如 IEC 端子 `X`），导线和节点可穿过或位于位置框内；路径被拒绝时指出检查项及阻挡对象。
- 放置 PLC 连接点或新建端子排时，不再在页面原点额外留下器件或端子排定义。
- `eplan_connection_generate` 无新增或删除连接时，不再留下空撤销步骤。
- 机器繁忙、其他程序频繁开关命名管道时，不再偶发 `EPLAN_NOT_CONNECTED`；其他 EPLAN 实例启停时保留仍在运行的实例选择和对象游标。
- `eplan_object_find` 接收 `cursor=null` 时正确返回第一页；API 读取被拒绝时返回明确失败，不再误报为结果未知。
- Host 遇到未预期错误时向 stderr 报告，避免直接崩溃。

### Security

- API 试调用拒绝跨项目参数、共享数据及外部资源访问，并排除销毁、初始化、冻结、锁定等不适合试用的操作；文件输入哈希绑定本次审批。
- API 和动作试调用比较执行前后状态，超时或模态窗口导致结果未知时暂停写入，等待工程师确认。
- 插件每次握手重新检查 API Extension 授权；授权或能力未确认时，参考项目提取只报告缺口，不读取事实。

## [0.4.0] - 2026-10-27

### Added

- `eplan_property_set`（full）：设置功能文本 20011 或技术参数 20027；功能文本只改指定语言，支持 dry-run，失败整体回滚，成功一次撤销。
- `eplan_page_text_replace`（full）：预览并按字面替换页面自由文本，支持组内及多语言文字；不改图框、属性放置、功能文本或路径文本，成功一次撤销。
- `eplan_page_update` 增加 `plot_frame`：切换为项目其他页已使用的图框，分别返回设置值和实际图框，与页描述修改合用一个撤销步骤。
- `eplan_translation_import`（full）：导入 UTF-16 制表符分隔的词汇表，每次审批并先备份为 `.zw7`；只新增词条和补全空译文，保留已有译文。
- `eplan_action_run` 新增 `synchronize/MULTILINE`、`synchronize/OVERVIEW` 和 `SwitchProjectType`，共 15 个白名单条目；均可一次撤销，拒绝切换到当前项目类型，`synchronize/SINGLELINE` 仍未开放。

### Changed

- `eplan_property_schema` 将 20011、20027 标记为可写；`full` 工具集增至 75 个工具。继续支持 EPLAN 2026（Electric P8、Pro Panel），需要 API Extension 授权。

## [0.3.0] - 2026-10-26

### Added

- `eplan_workflow_plan` 将 1–20 步建页、改页、删页、设备改名、插宏或页/设备重编号编译为不可变计划；`eplan_plan_get` 分页审阅预期和差异，计划也可作为 MCP Resource 读取。
- `eplan_plan_apply` 按计划最高风险级别整体审批，执行前备份，每步独立事务、一次撤销一步，首次失败即停；支持 dry-run，`eplan_task_get` 跟踪任务。计划范围被手工修改时返回 `PLAN_STALE` 并列出冲突。
- `eplan_context_get` 返回计划所需的默认柜上下文、来源、哈希及缺口；计划工具可通过 `workflow` 和 `full` 工具集使用。
- `eplan_property_schema` 按 ID 或正式名称查询 8,155 条可读属性；`eplan_property_get` 批量读取项目、页、设备和定位器目标的属性，区分值、空值、不适用和拒绝读取，支持分页及预算截断。
- 新增[计划使用指南](docs/guides/plans.zh-CN.md)（[English](docs/guides/plans.en.md)）。

### Changed

- 新计划只核验受影响页的内容并筛查全项目名称，结果列出未观察页及核验覆盖范围；旧计划继续按原方式执行。
- 计划支持至 3,000 页的项目；10,000 页尚不支持。重编号计划限全项目最多 50 页、10,000 个对象，含无页功能的设备改名尚不支持；`full` 工具集增至 72 个工具。

### Fixed

- 设备改名计划不再把连接端点名、计算地址及省略结构段的可见名等派生变化误报为计划外改动。
- `eplan_macro_get` 读取没有 2D 外框的宏（如 3D 宏）时，`size` 返回 null 并说明原因，不再报内部错误。

### Security

- 通用属性读取不返回路径、联系人等个人数据；计划含 Destructive 步骤时，scratch 内也必须审批。

## [0.2.0] - 2026-10-23

### Added

- `eplan_action_run`（full，默认关闭）：在 `config.json` 启用 `actionRun` 后，可运行 12 个白名单 EPLAN 动作，逐条校验参数并比较执行前后状态。
- Workbench 状态页可勾选 EPLAN 变体并逐个注册或撤销插件；命令行新增 `addin-variants`。
- `client-config claude-code --plugin` 和 Workbench 的“生成本地市场”生成本机 Claude Code 插件市场，写入实际 Host 路径。
- 虚拟机侧新增 `serve --http --address <IPv4>`，通过 Streamable HTTP 连接固定的 EPLAN 实例；提供 `vm-key create|show|delete`、`vm-firewall show|add|remove`、`vm-instances` 及 `doctor` 检查。
- 宿主机侧可用 `client-config <客户端>... --vm --url http://<IPv4>:<端口>/mcp --key-stdin` 写入 `eplan-vm`，用 `--vm --remove` 移除、`vm-test` 检查连接；Claude 桌面版不支持远程配置。
- Workbench 提供虚拟机地址、端口、密钥和防火墙面板，以及宿主机连接向导；HTTP 服务随 Workbench 退出而停止。
- 中英文入门指南增加语言切换及 ZIP 安装、升级、卸载和虚拟机部署说明，Claude Code 插件同步附带指南。

### Security

- 虚拟机连接使用 Bearer 认证、失败限流及 `httpAllowedOrigins` 允许列表，密钥经 DPAPI 保存、只经 stdin 传给配置命令；防火墙只放行指定宿主机 IPv4，审计记录来源地址。
- HTTP 连接不加密，仅用于宿主机与虚拟机间的私有网络；宿主机客户端配置中的密钥为明文。

### Breaking

- 交付改为 `EplanMcp-<version>.zip`，停止提供 Inno Setup 安装包。解压到短且固定的目录，运行 `workbench\EplanMcp.Workbench.exe`；升级前关闭 EPLAN、Workbench 和客户端并整体替换程序目录，卸载前先在 Workbench 撤销注册。数据根目录仍为 `%USERPROFILE%\EplanMcp`。

## [0.1.0] - 2026-10-22

### Added

- 首个预览版，支持 EPLAN 2026（Electric P8、Pro Panel），需要 API Extension 授权；提供按用户离线安装包、SHA-256、CycloneDX SBOM 和构建来源证明，0.x 程序未签名。安装和使用见[中文入门指南](docs/getting-started/zh-CN.md)。
- `eplanmcp` 提供 stdio MCP 服务，插件随 EPLAN 启动；`eplan_session_status` 查看连接，`eplan_session_select` 在多个 EPLAN 实例间选择，`eplan_tool_usage` 查询工具用法。
- `eplanmcp serve --profile core|full`：`core` 提供 25 个常用工具且不含 Destructive 工具，默认 `full` 提供全部 64 个工具。
- `eplan_project_list` / `eplan_project_get` 查看已打开项目、当前项目及工程概况；`eplan_page_list` / `eplan_page_get` 按名称、类型或描述查页并读取页内设备。
- `eplan_device_list` / `eplan_device_get` 查看设备、部件、辅助功能和连接点；短标识有歧义时返回 `AMBIGUOUS_NAME` 和候选。`eplan_connection_list` 查询连接两端、截面和颜色，`eplan_part_list` 汇总项目部件数量。
- `eplan_cable_get` 读取电缆型号、芯数、长度、两端及每芯颜色和线号；`eplan_terminal_strip_list` / `eplan_terminal_strip_get` 查看端子排、端子顺序、内外侧连接和跨接。
- `eplan_plc_get` 读取 PLC 盒、站、机架、槽、部件及通道地址、符号地址、数据类型、功能文本和另一端；`eplan_part_search` 按部件号、型号、订货号、描述或制造商搜索系统部件库。
- `eplan_message_list` 读取系统消息，`eplan_check_list` 读取已有检查结果；`eplan_revision_list` 查看修订状态、记录及已修改页，不创建或完成修订。
- `eplan_macro_list` / `eplan_macro_get` 分页查找窗口宏并读取表达类型、变体、尺寸和设备，无需插入项目；`eplan_placeholder_list` 查看占位符、变量及值集，`eplan_placeholder_apply` 应用一个值集，成功一次撤销。
- `eplan_project_create` 从 `imports` 中的 `.zw9` 新建或 `.zw1` 还原为关闭的新项目，拒绝已有目标，失败只清理本次产物；scratch 外逐次审批。
- `eplan_page_create` 批量新建 1–50 页，`eplan_page_update` 修改指定语言的页描述并保留其他语言；均支持 dry-run、失败整批回滚、成功一次撤销。
- `eplan_device_update` 同步修改主、辅助功能的设备标识并检查重名；`eplan_device_place` 按部件号插入部件宏并设置标识，缺部件、宏或指定变体时拒绝，成功一次撤销。
- `eplan_macro_insert` 将窗口宏放入电路图页，支持自动编号或保留标识；保留标识导致设备合并、或宏外框超出已知页界时拒绝，成功一次撤销。
- `eplan_connection_generate` 在 1–50 页上生成连接，返回新增、删除及数量；`eplan_check_run` 按方案检查全项目或指定页，`eplan_report_update` 更新全部或指定报表页，均支持 dry-run 和一次撤销。
- `eplan_page_delete` 精确删除 1–50 页；`eplan_page_renumber` 重编 1–50 页页号并检查冲突；`eplan_device_renumber` 按方案给指定页或全项目设备编号，可只处理带 `?` 的标识。
- `eplan_terminal_renumber` / `eplan_cable_renumber` 按方案重编端子或电缆标识；`eplan_connection_number` 按方案编线号并选择是否覆盖已有线号。上述删除及编号操作每次审批、执行前备份，成功一次撤销。
- `eplan_export_pdf` / `eplan_export_dxf` 导出 PDF、DXF 或 DWG；`eplan_export_image` 将 1–20 页导出为 PNG/JPG，最多 4 页可直接返回图片内容；`eplan_export_pxf` 导出完整 EPJ（PXF）项目。
- `eplan_export_parts` 导出项目部件 XML，`eplan_export_labels` 按标签方案导出文本或 Excel，`eplan_export_untranslated` 导出指定语言的缺失词表；`eplan_translation_export` 导出系统翻译库的文本或 XML。
- `eplan_part_export` 导出系统部件库 XML、EDZ 或可恢复的 `.zw6` 备份；XML/EDZ 可选 1–500 个部件号，备份只能整库导出且不支持 SQL Server。所有导出写入每次新建的 `exports` 子目录，失败或取消时清理本次目录。
- `eplan_import_dxf` 将 `imports` 中不超过 100 MB 的 DXF/DWG 插入已有页，成功一次撤销；`eplan_import_pxf` 将不超过 2 GB 的 EPJ（PXF）导入首个 scratch 根目录的 `imported`，不改已有项目。
- `eplan_import_list` 导入设备清单或项目部件清单，`eplan_import_plc` 导入 PLC 总线数据；两者每次审批并先备份项目，不承诺用 Ctrl+Z 恢复。PLC 文件预检有限，导入后发现设备重名会回滚。
- `eplan_part_import` 将不超过 50 MB 的部件 XML 导入系统部件库，支持新增、更新或替换，拒绝 SQL Server 库；`eplan_part_sync` 将项目部件同步到系统部件库，并将仅引用的部件存入项目。每次审批并先备份，部件库侧只能从备份恢复。
- `eplan_language_set` 设置显示语言、增加翻译语言或设置源语言，不翻译文本，须用原值再次调用恢复；`eplan_language_remove` 删除语言及其译文，`eplan_project_translate` 用翻译库翻译全项目或 1–200 页，须先设源语言和翻译语言；后两者每次审批并先备份。
- `eplan_cable_generate` 按明确方案生成或更新自动电缆，保留旧名；每次审批并先备份，dry-run 只列现状，不承诺一步撤销。
- 工程包工具（full，无需 EPLAN）：`eplan_pack_import` 导入资源为开发包，`eplan_pack_list` / `eplan_pack_get` 查看版本、要求和缺口，`eplan_pack_build` 校验后冻结为不可变版本；支持依赖和项目版本锁定，同一版本内容不同则拒绝。
- `eplan_asset_search` / `eplan_asset_get` 查询包资源、来源、哈希、事实及可用性；`eplan_asset_update` 编辑候选、模块、物料对应表和缺口，不能将候选直接改成正式规则。PDF、DOCX、XLSX 只保存，不解析内容。
- 工程包提供只读资源 `eplanpack://{pack}/{version}/manifest`、`eplanpack://{pack}/{version}/{kind}/{name}` 和 `eplanpack://{pack}/{version}/previews/{file}`；`eplanmcp pack scan|check|export|install` 可离线扫描、检查、导出和安装 `.eplanpack`。通过工具安装外来包须工程师在 EPLAN 中确认，拒绝或超时不安装。
- Workbench 提供中英文界面、浅色/深色/跟随系统/高对比主题、托盘及登录时启动；可处理审批、查看结果和审计详情、校验审计链、运行状态自检，以及预览和配置 MCP 客户端。
- `eplanmcp doctor` 检查安装、插件、授权和运行环境，报告导出与备份占用；`doctor --format json`、`audit verify --format json` 输出结构化结果，见[架构 5.2](docs/architecture/architecture.md#52-host-组件)。
- `eplanmcp client-config <客户端>… [--dry-run|--remove] [--format json]` 支持 Claude Code、Claude 桌面版、Codex、Gemini CLI、Qwen Code、Kimi Code CLI、CodeBuddy Code、OpenCode、Qwen Agent、Cursor 和 VS Code Copilot；只更新 `eplan` 条目并先备份，检测到并发改动则拒绝。JSONC 注释在改写后丢失，可从备份恢复。
- `eplanmcp install-addin [--variant <变体>]… [--format json]` / `eplanmcp uninstall-addin [--format json]` 注册或撤销所选 EPLAN 变体的插件，核对实际加载路径；EPLAN 已运行或插件属于其他 Windows 用户时拒绝，遇到登录或授权窗口交由工程师处理。
- 列表统一分页并在超出预算时截断提示，多语言读取支持 `language`；长调用报告进度，取消在安全点生效，提交前可回滚，已提交的修改保留。
- 附带 Claude Code 本地插件市场、英文入门技能及中文使用指南。
- `eplan_project_create`（full）：从 imports 中的 `.zw9` 新建或 `.zw1` 还原为关闭的新项目；scratch 外逐次审批，拒绝任何已有目标，完成后检查兼容性，失败仅清理本次产物。
- Claude Code 本地插件市场与英文入门技能，以及中文入门指南（安装、校验、客户端连接、审批、自检和卸载）。
- M5 按用户离线安装器、按标签构建并实测插件的发布脚本，以及附 SHA-256、CycloneDX SBOM 和来源证明的草稿发布流程。
- 项目启动：架构方案、ADR、设计规范、开发流程与仓库基础配置。
- `eplanmcp`（stdio MCP 服务器）及前两个只读工具：`eplan_session_status`（EPLAN 与插件的连接状态，EPLAN 不可用时也正常返回并给出下一步提示）、`eplan_project_list`（已打开的项目和当前项目，分页）。
- EPLAN 插件 `EplanMcp.Bridge.Eplan`：随 EPLAN 启动，通过只允许当前用户访问的命名管道为 `eplanmcp` 服务。
- `eplanmcp doctor`：检查 EPLAN 安装、运行状态、插件连接与授权、MSIX 环境、用户 PATH 长度，中英文输出。
- M2 只读工具：
  - `eplan_project_get`：项目概况和计数；
  - `eplan_page_list`、`eplan_page_get`：按名称前缀、类型、描述过滤页，页上的设备；
  - `eplan_device_list`、`eplan_device_get`：设备、部件、辅助功能和连接点；短标识对应多个结构时返回 `AMBIGUOUS_NAME` 和候选；
  - `eplan_connection_list`：按设备或页列出连接的两端、截面和颜色；
  - `eplan_part_list`：项目中的部件，按部件号汇总数量；
  - `eplan_message_list`：EPLAN 系统消息；
  - `eplan_check_list`：项目中已有的检查结果（不运行检查）；
  - `eplan_session_select`：同时运行多个 EPLAN 时选择要操作的实例；
  - `eplan_tool_usage`：按需返回每个工具的详细用法。
- 宏的只读工具（M3b 的准备）：
  - `eplan_macro_list`：按名称列出 EPLAN 宏目录中的窗口宏（`.ema`），分页；不跟随链接和联接点，扫描最多 2 秒；
  - `eplan_macro_get`：不插入地读出一个窗口宏的表达类型、变体、尺寸和其中的设备，项目不变。
- 写入审批（`config.json` 中 `writesOutsideScratch` 为 `approve` 时）：scratch 之外的写入先在 EPLAN 中弹出审批对话框，按系统界面语言列出工具、项目和变更清单；期限内未批准即自动拒绝，期限默认 120 秒，可用 `config.json` 中的 `approvalTimeoutSeconds` 设为 60–300 秒，`eplanmcp doctor` 显示当前值；等待期间，客户端提供了进度令牌时，每 15 秒收到一次进度通知，说明正在等待 EPLAN 中的审批；对话框打开期间其他调用返回 `EPLAN_BUSY`；每个决定单独写入审计。
- 第一个写工具 `eplan_page_create`（M3a）：按完整页名一次新建 1–50 页，可带页描述；在 EPLAN 中只占一个撤销步骤"AI: eplan_page_create"，任何一页失败或读回与请求不同时全部回滚；支持 `dry_run`；经写入流水线（策略、审批、审计、结果取回），scratch 之外的项目默认拒绝。
- 写工具 `eplan_page_update`：改 1–50 页在一种语言下的页描述，其他语言保持不变，空串清除该语言；已经相同的页不改，全部相同时不写入；同样只占一个撤销步骤，读回不一致时全部回滚。
- 写工具 `eplan_device_update`（这一版只改设备标识）：主功能和全部辅助功能（包括其他页上的触点）一起改名，`new_tag` 以 `-` 开头时保留原结构；新标识已被其他设备使用时拒绝（EPLAN 自己不检查重名）；EPLAN 丢掉新标识的一部分、或仍有功能带旧标识时回滚。
- 写工具 `eplan_connection_generate`（M3b）：在指定的 1–50 页上执行"生成连接"（只更新，不重建全部，也不对整个项目执行），把页上画出的连线变成连接；结果列出每页前后的连接数和新增、删除的连接（合计最多 100 条，删除的优先）；`dry_run` 只返回现有的连接数；同样只占一个撤销步骤。
- 写工具 `eplan_macro_insert`（M3b）：把宏目录中的窗口宏插到电路图页的指定位置（毫米，宏外框的左上角），设备取页的结构并在图上显示标识；默认 `numbering: number` 由 EPLAN 分配不冲突的标识，`keep` 保留宏中的标识、与已有设备合并时回滚；宏路径只接受宏目录之下的相对路径；外框超出幅面已知的页时拒绝；只占一个撤销步骤"AI: eplan_macro_insert"。
- 写工具执行时的进度（M4）：客户端提供了进度令牌时，等待 EPLAN 期间每 5 秒收到一次心跳，说明在做什么和已用秒数（如 `Creating pages (10 s)`）；插件报告的分步进度（如 `Exporting page 3 of 20`）随到随转。与等待审批的进度连在一起，数值只增不减。
- 取消工具调用（M4）：客户端取消调用时，还在队列中的请求不再发给 EPLAN；已经发出的，插件在下一个安全点停下（不打断正在进行的一次 EPLAN 调用），写操作在提交前停下就回滚；已提交的不撤回。写操作照样取回真实结果写入审计，停下的记为 `CANCELLED`。旧版插件不支持时，已发出的调用照常执行完。
- 写工具 `eplan_check_run`（M4）：对整个项目或指定的 1–50 页运行 EPLAN 的检查，替换项目中的检查消息；结果给出各级别的消息数和前 20 条消息（格式同 `eplan_check_list`，不含已处理的）；省略 `scheme` 时用 EPLAN 当前的检查方案，EPLAN 不认识的方案回滚并返回 `INVALID_ARGUMENT`；`dry_run` 只返回检查的页数和现有的消息数；只占一个撤销步骤"AI: eplan_check_run"。`eplan_check_list` 在没有检查消息时改为提示用它运行检查。
- 写工具 `eplan_report_update`（M4）：更新项目的全部报表（EPLAN 的"生成项目报表"），或只更新指定的 1–50 张报表页；结果给出更新前后的报表页数，以及按页名比较得出的新增、删除的报表页（合计最多 100 条，删除的优先）；没有增删时也提交；`dry_run` 只返回现有的报表页数；不是报表页时返回 `INVALID_ARGUMENT`；只占一个撤销步骤"AI: eplan_report_update"。
- 导出工具（M4，ADR-0012）：`eplan_export_pdf` 把页或整个项目导出为一个 PDF（可选方案、彩色/灰度/黑白、文件名），`eplan_export_dxf` 导出为 DXF 或 DWG（每页一个文件，格式、子目录和文件名由方案决定）。
  - 每次调用只写进服务器新建的目录 `<数据根目录>\exports\<项目名>\<UTC 时间>-<后缀>\`，没有目录参数；结果返回这个目录和其中的文件（最多列出 50 个）；
  - 不改项目的设计数据，不需要审批，注解为 `readOnlyHint: false`；导出后 EPLAN 下次默认的方案不变；
  - 出错、超过 300 秒或取消时删除本次的目录，目录中出现链接、联接点或没有文件时按失败处理；等待期间每 5 秒发一次进度通知；
  - `eplanmcp doctor` 报告导出目录中的导出次数和占用的空间（不自动清理）。
- 导出工具 `eplan_export_image`：把 1–20 页导出为 PNG 或 JPG 图片（每页一张，宽 200–4000 像素），结果按页列出图片文件；`inline` 为 true 时（最多 4 页）图片也作为 MCP image 内容放进工具结果，让模型能"看"页面。目录、失败和取消的处理与 `eplan_export_pdf` 相同；等待期间插件逐页报告的进度（如 `Exporting page 3 of 20`）随到随转，与心跳连在一起，数值只增不减。
- Destructive 写入流水线（M4，ADR-0013）：每次都请求审批（scratch 中也一样），批准后先把整个项目复制到 `<数据根目录>\backups\<项目名>\<UTC 时间>\` 再执行，备份失败时不执行并返回新的错误码 `BACKUP_FAILED`；审计记录备份的路径和是否完成；备份从不自动删除，`eplanmcp doctor` 报告备份的份数和占用的空间。
- 第一个 Destructive 工具 `eplan_page_delete`（M4）：按完整页名精确删除 1–50 页；每次都要工程师在 EPLAN 中审批（scratch 中也一样），审批对话框列出删除后在其他页上失去主功能的设备（如电缆的芯线）；执行前先备份整个项目，结果的 `backup` 给出副本路径；只占一个撤销步骤"AI: eplan_page_delete"，读回不符时全部回滚；提示用 `eplan_report_update` 更新报表。
- Destructive 工具 `eplan_device_renumber`（M4）：让 EPLAN 按编号方案给指定页（1–50 页）或整个项目的设备标识编号，默认只给带 `?` 的标识编号（如插入宏后的 `-?QA1`），也可以全部重新编号；每次审批、执行前备份、一步撤销；结果按设备列出改变的标识，以及仍带 `?` 的标识（EPLAN 不一定都能编号）；方案名不存在时返回可用的方案。
- Destructive 工具 `eplan_page_renumber`（M4）：让 EPLAN 按结构给 1–50 页新的页号（起始值、步长，可保留页号中的字母，子页保留、连续编号或转成主页）；每次审批、执行前备份、一步撤销；新页号与已有页冲突时回滚并列出重名的页；结果列出每页的新旧页名，提示用 `eplan_report_update` 更新目录等报表。
- EplanMcp Workbench（M5，ADR-0014、ADR-0017）：桌面程序，中英文界面，浅色、深色、跟随系统和高对比主题，每个用户和数据根目录一个，关闭窗口时缩到托盘。这一版有：
  - 审批队列：Host 经只允许当前用户访问的命名管道发来的审批问题，按到期时间排列，显示工具、级别、项目、EPLAN 实例、未经验证的客户端名称、变更清单（纯文本，去掉双向控制字符）和倒计时；"批准""拒绝"两个按钮样式相同、不是默认按钮、没有快捷键，问题显示 500 毫秒后才响应；新问题只让托盘和任务栏提醒，不抢焦点；已回答的问题和执行结果在"已回答"中；
  - 等待中的问题达到 50 个时不再接收，Host 改用 EPLAN 中的对话框；退出时如果还有等待中的问题先确认，退出后它们按"已取消"返回；
  - 审计、状态、MCP 与客户端三个页面暂为占位。
- `eplanmcp doctor --format json`、`eplanmcp audit verify --format json`（M5）：输出带 `schemaVersion` 的 JSON，供 Workbench 使用；doctor 的每一项带稳定的 `id`，便于分组。结构见[CLI 参考](docs/reference/cli.md#json-输出契约)。
- `eplanmcp client-config <客户端>… [--dry-run|--remove] [--format json]`（M5）：为 Claude Code、Claude 桌面版、Codex、Gemini CLI、Qwen Code、Kimi Code CLI、CodeBuddy Code、OpenCode、Qwen Agent、Cursor、VS Code Copilot 写入名为 `eplan` 的 MCP 服务器，运行本机的 `eplanmcp.exe serve`；可以一次写多个客户端，分别报告结果，任何一个失败时退出码为 1。
  - 只改 `eplan` 这一项，文件中的其他服务器和设置都保留；已有的 `eplan` 是本地服务器（有 `command`）时只更新命令和参数，其他字段保留，否则整项替换；JSONC 文件中的注释在改写后丢失（原文件在备份中），Codex 的 TOML 中无法安全地逐行修改的写法拒绝写入；
  - 写入前把原文件复制为同目录的 `<文件>.bak_<UTC 时间>`；读取之后文件被其他程序改动时拒绝写入；
  - `--dry-run` 只显示 `eplan` 这一项改动前后的写法，不显示文件的其他部分；
  - 写入和移除都记在 `<数据根目录>\state\clients.json`；`--remove` 不带客户端时移除记录中的全部条目，供卸载使用；
  - 拒绝的情况：由 MSIX 打包的客户端（如 Claude 桌面版）启动时一律拒绝（写入会被重定向）；已安装 Claude Code 插件 `eplan-mcp@eplanmcp-local` 时不为 Claude Code 写配置（插件已经提供服务器）；Claude 桌面版运行时不改它的配置文件，请先完全退出；配置文件是符号链接或路径不完整时不修改；桌面版以 MSIX 安装时写包中的那份文件；
  - JSON 结构见[CLI 参考](docs/reference/cli.md#json-输出契约)。
- `eplanmcp install-addin [--variant <变体>]… [--format json]`、`eplanmcp uninstall-addin [--format json]`（M5）：用 EPLAN 官方的命令行 `EplApiModuleAction /register` 注册 `eplanmcp.exe` 旁的插件，支持范围内每个 EPLAN 版本的所选变体各一次（不带 `--variant` 时为全部已安装的变体）。先去掉插件文件的下载标记；有 EPLAN 正在运行时拒绝；等命令启动的 EPLAN 加载插件（最多 2 分钟），从握手核对加载的是这个 DLL，之前注册在别处时先撤销、再注册，那个位置在另一个 Windows 用户的目录中时不再继续；然后请 EPLAN 正常关闭，从不强制结束，显示登录、授权对话框或系统消息窗口时留给工程师处理。注册记在 `state\addins.json`，`uninstall-addin` 按记录逐个 `/unregister`。任何一项失败时退出码为 1。
- 列表工具统一分页（`nextCursor`），结果超出大小预算时截断并提示；来自项目的文本按不可信数据处理。
- 支持 `language` 参数读取多语言文本。
- M4c 只读工具（只在 `full` 中）：
  - `eplan_cable_get`：一根电缆的型号、芯数、截面、长度、两端的设备、部件，以及每根芯线的颜色、线号和两端；芯线分页。列出电缆用 `eplan_device_list`（`category: "Cable"`）。
  - `eplan_terminal_strip_list`：项目中的端子排及每排的端子数、跨接数，按名称排序、分页，可按名称中的文字过滤。
  - `eplan_terminal_strip_get`：一个端子排的端子（按排列顺序，分页），每个端子内侧、外侧连接的另一端、与之跨接的端子、所在页；不带结构的短名称（如 `-XD4`）在多个位置出现时返回 `AMBIGUOUS_NAME`。
  - `eplan_plc_get`：一个 PLC 盒的站、机架、槽、部件，以及每个通道对象（同一连接点名称可以有输入、输出或两种表达）的页、是否主表达、地址、符号地址、数据类型、功能文本和连接的另一端（空闲通道没有），通道分页。列出 PLC 盒用 `eplan_device_list`（`category: "PLCBox"`）。
  - `eplan_part_search`：在 EPLAN 配置的系统部件库中按部件号、型号、订货号或描述中的文字查部件，可限定制造商；给出描述和是否有宏，分页。部件库只读打开、用完关闭，从不修改。
  - `eplan_revision_list`：项目的修订状态（按链接文件扩展名：`none`、`tracking`、`completed`，后者写保护、写工具会失败）、修订记录（名称、说明、用户、UTC 日期，分页）、EPLAN 列为已修改未完成的页和带修订标记的页数。只读，不新建、不完成修订。
- M4c 导出工具（只在 `full` 中；与 `eplan_export_pdf` 相同，只写进每次新建的导出目录，失败或取消时删除该目录）：
  - `eplan_export_pxf`：整个项目（含连接）导出为一个 EPJ（PXF）文件，可选带上主数据；导出前要求导出目录所在的磁盘至少有 2 GB 可用空间。
  - `eplan_export_parts`：项目的部件清单导出为一个 XML 文件（不提供 CSV，见 api-notes A25）。
  - `eplan_export_labels`：按 EPLAN 的标签方案（必填，如 `Device tag list`、`Terminal diagram`）导出一个清单文件，扩展名按方案的输出格式（文本 `.txt`、Excel `.xlsx`）；方案不存在时列出可用的方案，其他输出格式暂不支持。
  - `eplan_export_untranslated`：导出项目中在翻译库里找不到指定语言译文的文本（缺失词表），制表符分隔的 Unicode 文本；语言必须是项目的翻译语言，否则列出项目的翻译语言。翻译库只读。
  - `eplan_part_export`：把 EPLAN 配置的系统部件库（不是项目）中的部件导出为一个 XML 或 EDZ（带宏和图片，慢）文件，可用 `parts` 指定 1–500 个部件号（每个变体都导出），默认全部；结果给出文件中的部件数（一个部件号只算一次）和变体数；有部件号找不到时返回 `PART_NOT_FOUND`，不导出。目录为 `exports\parts-database\…`；部件库只读打开、用完关闭。
  - `eplan_translation_export`：把 EPLAN 配置的系统翻译库（不是项目）整个导出为一个制表符分隔的文本（默认）或 EPLAN 的 XML 文件，不按语言过滤；目录为 `exports\translation-database\…`，时限 60 秒；翻译库只读。
- 写工具 `eplan_language_set`（M4c，只在 `full` 中）：设置项目图上显示的语言（按顺序，`["##_##"]` 清除），往翻译语言中加语言，或用 `source` 设置项目的源语言（`##_##` 清除；源语言未设置时 EPLAN 什么也不翻译），不翻译文本；结果给出前后的翻译语言、显示语言和源语言；设置已是所求时不写入；失败或取消时把设置写回原值（EPLAN 的回滚不管项目设置），写回失败时返回 `OUTCOME_UNKNOWN` 并给出原值。Ctrl+Z 不能撤销语言设置，审批对话框和结果都说明用原来的值再调用一次来恢复。
- 写工具 `eplan_device_place`（M4c，只在 `full` 中）：按部件号在电路图页上放置一个设备，与工程师手工放置部件相同（EPLAN 插入部件的宏），并给它标识，以 `-` 开头时取页的结构；部件不在部件库中返回新的错误码 `PART_NOT_FOUND`，变体不存在、部件没有宏、标识已被使用时在执行前拒绝；设备的其他功能（如接触器的触点）留在未放置中，结果给出数量；一次 Ctrl+Z 撤销。
- 写工具 `eplan_import_dxf`（M4c，只在 `full` 中）：把导入目录 `<数据根目录>\imports\` 中的 DXF 或 DWG 文件（不超过 100 MB）作为图形插入一个已有的页，按页面缩放或保持原尺寸，放在页中央或左下角；只新增图形，一次 Ctrl+Z 撤销。`file` 只接受导入目录下的相对路径（拒绝绝对路径、UNC、`..`、链接和联接点，SEC-31），文件不在时返回新的错误码 `FILE_NOT_FOUND`；审批对话框、结果和审计都给出文件的大小和 SHA-256，审批之后文件变了就不导入（`PLAN_STALE`）。
- 写工具 `eplan_import_pxf`（M4c，只在 `full` 中）：把导入目录中的 EPJ（PXF）文件（不超过 2 GB）导入为新项目，新项目只建在第一个 scratch 根目录的 `imported\` 中，不打开、不改动已有项目，所以不需要审批；可能要一分钟以上，每 5 秒报告一次进度。名称已被占用时返回 `ALREADY_EXISTS`；导入失败或被取消时删除本次新建的文件，删不掉时返回 `OUTCOME_UNKNOWN`。结果给出新项目的路径。
- 写系统主数据的工具 `eplan_part_import`（M4c，只在 `full` 中，ADR-0019）：把导入目录中的部件 XML 文件（不超过 50 MB）导入 EPLAN 配置的部件库，部件库被所有项目共用。每次都要工程师在 EPLAN 的对话框中审批，scratch 中也一样；执行前用 `backup /TYPE:MASTERDATA` 把部件库备份到 `<数据根目录>\backups\masterdata\` 下的新文件夹，备份失败就不执行；导入撤不回，只能按备份恢复。`mode` 选择只加新部件（默认）、只更新、两者都做或整条替换；dry run 列出新增、更新、不变的部件号；执行后读回。SQL Server 上的库一律拒绝；`config.json` 的新配置 `masterDataWrites`（`approve` 默认 / `deny`）可以禁止这类写入，`doctor` 显示当前值。结果未知时暂停对这个库的写入，直到工程师确认。
- 写系统主数据的工具 `eplan_part_sync`（M4c，只在 `full` 中，ADR-0019）：把项目中存储的部件同步进 EPLAN 配置的部件库（"主数据 > 部件 > 同步"），`mode` 选择只加新部件（默认）、只覆盖或两者都做；EPLAN 同时把项目只引用的部件存进项目，所以也写项目。每次都要工程师审批，执行前备份部件库和项目；Ctrl+Z 只撤回项目一侧，部件库只能按备份恢复。dry run 列出新增、覆盖、存入项目的部件号；执行后读回两侧。
- 只读工具 `eplan_placeholder_list`（API 能力覆盖第一期的样例，只在 `full` 中）：列出项目或一页上的占位符对象（随带值集的宏进入项目），给出名称、所在页、值集、变量和引用的对象数；`detailed` 另给出每个值集中每个变量的值和占位符的当前值（按语言回退），分页。名称、值集数和变量名由从 API 目录生成的读取代码读出。
- 写工具 `eplan_placeholder_apply`（API 能力覆盖第一期的样例，只在 `full` 中）：给一页上的一个占位符应用一个值集（EPLAN 把值集中各变量的值写进占位符引用的对象），一次 Ctrl+Z 撤销；scratch 之外需要审批，审批对话框列出值集中各变量的值。按名称和值集找不到或找到多个时在执行前拒绝并列出页上的占位符；执行后读回占位符本身，结果给出前后的当前值和是否改变。调用 `ApplyRecord` 用的是从 API 目录生成的重载表。提交后的持久性和 Ctrl+Z 待实机验证。
- `eplan_part_export` 新增 `format: backup`（API 能力覆盖第一期的文件输出样例）：用 EPLAN 的主数据备份（与写部件库之前的备份相同）把整个部件库打成 EPLAN 能恢复的 `.zw6` 归档，写进本次新建的导出目录；不能与 `parts` 同用，文件名只能用 ASCII 字母、数字、`-` 和 `_`，SQL Server 上的库不做。action 的参数由从 action 目录生成的参数类写入。待实机验证。
- Destructive 工具 `eplan_language_remove`（M4c，只在 `full` 中）：从项目的翻译语言中删除 1–10 种语言，连同项目文本中这些语言的全部译文；每次审批、执行前备份；源语言和项目没有的语言返回 `INVALID_ARGUMENT` 和候选；结果给出受影响的文本数、前后的语言设置，EPLAN 同时改了显示语言时在提示中说明。失败或取消时译文由回滚撤回，语言设置由工具写回原值（EPLAN 的回滚不管项目设置）。
- Destructive 工具 `eplan_project_translate`（M4c，只在 `full` 中）：用 EPLAN 的翻译库把整个项目或 1–200 页（连同页上的功能）的文本，从项目的源语言译进项目的全部翻译语言；每次审批、执行前备份。源语言未设置（`##_##`，EPLAN 什么也不翻译）或没有别的翻译语言时返回 `INVALID_ARGUMENT`，提示用 `eplan_language_set` 的 `source`、`add`；没有缺少译文的文本时不审批。结果给出改动的文本数、前 50 个改动的文本（名称、属性、前后缺少的语言）和仍缺少译文的文本数（翻译库中没有词条，可用 `eplan_export_untranslated` 导出）；源语言的文本被改动时回滚。
- Destructive 工具 `eplan_cable_generate`（M4c，只在 `full` 中）：按三个明确的项目方案生成或更新自动电缆，固定保留旧名和只处理自动电缆；每次审批、执行前备份，预算 300 秒。dry-run 只列现状，结果按身份列最多 200 条变化；返回本次系统消息（最多 20 条，保留总数，读取失败仅警告）。不承诺无变化或一步撤销，`undo=null`。正向生成与完整读回待 Large 验证。
- M4c 编号工具（Destructive，只在 `full` 中；每次审批、执行前备份、一步撤销，方案必须给出，不存在时返回可用的方案）：
  - `eplan_terminal_renumber`：让 EPLAN 按端子编号方案给 1–50 个端子排或整个项目的端子编号，默认只给名称中 `:` 之后带 `?` 的端子编号，也可以按端子排中的顺序全部重新编号；结果列出改变名称的端子，以及仍带 `?` 的端子。
  - `eplan_cable_renumber`：让 EPLAN 按电缆编号方案给指定的 1–200 根电缆（完整标识或显示的标识）或项目的全部电缆重新编号，`keep_existing` 时保留已有标识、只编带 `?` 的；结果列出改变标识的电缆（可能两两互换）。
  - `eplan_connection_number`：EPLAN 的"连接编号"，按线号方案给整个项目的连接编线号；`overwrite` 决定已有线号的处理（默认 `except_manual` 保留手工输入的，`none` 都保留，`all` 全部覆盖）；结果列出线号改变的连接（前后线号和所在页，最多 200 条）和编号后有线号的连接数。
- M6 工程包（只在 `full` 中，不需要 EPLAN）：
  - `eplan_pack_import`：把工程师放进导入目录（或 `config.json` 新增的 `packSources` 列出的根目录）的宏、表格、图框、文档、物料对应表、基本项目、备份和项目导入开发包 `packs-dev\<包 ID>\`，自动生成清单和资源索引；规则和物料对应表一律是候选；项目默认只引用（需要 `packSources`），工程师同意后可以复制进包；需要 EPLAN 才能判断的事项记为缺口；只写数据目录，写审计 `pack_change`。
  - `eplan_pack_list`：开发包和已安装的版本，以及锁定每个版本的项目；只读清单，不算哈希。
  - `eplan_pack_get`：一个包的清单摘要、完整校验发现的问题（包括按 `packSources` 核对的引用资源）、开放的缺口，以及连接的 EPLAN 和本服务器是否满足包的要求（EPLAN 版本、变体、Bridge 操作、工具为硬要求；能力目录条目只警告）。
  - `eplan_pack_build`：把开发包冻结为不可变的版本，安装到 `packs\<包 ID>\<版本>\`（只读），项目以后按摘要锁定；完整校验、引用资源核对和依赖解析不通过时 `PACK_INVALID`；同一版本内容不同时拒绝，内容相同时什么都不做；不导出 `.eplanpack`（第 3 阶段）。
  - `eplan_asset_search`：按文字、种类、包、版本、标签、EPLAN 版本搜索资源索引（宏、项目、表格、文档、物料对应表、候选、模块、缺口）；索引由清单和知识文档每次生成；不可用的资源照样列出并说明原因。
  - `eplan_asset_get`：一个资源的来源位置（输入名和相对路径）、哈希、从文件中测得的事实、知识文档的来源和内容，以及按它自己的哈希核对后是否可用；只有 PNG/SVG 资源有页面预览，宏和项目页的预览要用 EPLAN 导出（第 2 阶段）。
  - `eplan_asset_update`：在开发包中新建或替换知识文档：候选、模块元数据、物料对应表、缺口；按种类严格校验，问题带 JSON 指针；不能写事实，候选恒为 `proposed`、缺口恒为 `open`，从不设为正式规则（要工程师确认，第 3 阶段）。
  - 只读的 MCP 资源模板（只在 `full` 中）：`eplanpack://{pack}/{version}/manifest`（清单）、`eplanpack://{pack}/{version}/{kind}/{name}`（与 `eplan_asset_get` 相同的内容）、`eplanpack://{pack}/{version}/previews/{file}`（预览图片）；内容都能经工具取到。
  - `eplan_pack_import` 的唯一输入是 `.eplanpack` 时改为安装别人的工程包（ADR-0024）：先解到临时目录完整校验，再由工程师在 EPLAN 的对话框中确认（列出包、版本、作者、摘要、EPLAN 文件、能力要求、引用的资源；Workbench 协议第 1 版没有这类问题的字段），批准后安装为只读的版本；拒绝、超时或 EPLAN 没有运行时什么都不装，不留下文件；写审计 `pack_change`。
- `eplanmcp serve --profile core|full`：`core` 只提供 25 个常用工具（全部只读、写入和导出工具，不含删页、重编号这类 Destructive 工具），给对工具数量有上限的客户端用；默认 `full`，提供全部工具。

### Changed

- scratch 外的普通写入默认逐次审批，可用 `"writesOutsideScratch": "deny"` 禁止；删除、重编号等 Destructive 操作在 scratch 内也必须审批并先备份。
- 省略 `language` 且缺少界面语言文本时，优先回退到英文或其他已有语言，并标明实际返回的语言；显式指定语言时行为不变。

### Fixed

- 长于 30 秒的写操作等待到自身时限并返回完整改动清单，不再过早只返回恢复状态。
- 多个 Host 同时读写审计时，不再误报共享冲突、`AUDIT_UNAVAILABLE` 或末行哈希链断开。
- `doctor` 正确识别 Claude 桌面版启动进程的 MSIX 路径重定向；按页或类别查询设备时不再重复列出同一设备。
- `eplan_project_get`、`eplan_page_get`、`eplan_device_get` 大量读取详细属性时，不再持续耗尽 EPLAN 内存导致退出。

### Security

- 插件连接仅供当前 Windows 用户访问；项目、客户端及审计文本按不可信数据处理，移除双向控制字符并以纯文本显示。
- 写入留下可校验哈希链的审计；连接中断后取回原调用结果，结果未知时暂停后续写入，须工程师确认后恢复；审计不可用时拒绝写入。
- 审批默认等待 120 秒，可配置为 60–300 秒；Workbench 审批不抢焦点，超时拒绝，不可用时回退到 EPLAN 对话框。
- 导入限于受控目录，拒绝绝对路径、UNC、`..`、链接和联接点；文件审批绑定大小及 SHA-256，批准后文件变化则返回 `PLAN_STALE`。`masterDataWrites` 可禁止系统主数据写入。
