# 发布

依据 [规范开发流程条款](https://github.com/asckye/engineering-standards/blob/v3.0/skills/general-engineering-standard/references/15-build-release.md#build-release)、[ADR-0016 的 ZIP 修订](../adr/0016-per-user-installer.md)、[ADR-0020](../adr/0020-no-self-hosted-runner.md) 和 [M5 设计](../design/2026-10-20-m5-operability.md)。只交付 ZIP，程序不签名（1.x 也不签名，发布说明里写明）；附 SHA-256、CycloneDX SBOM、GitHub 来源证明。全程保留草稿，最后由维护者手动发布。

0.x 是预览版（GitHub 上标为 prerelease）。负责人 2026-11-21 决定发布 1.0.0：从 1.0.0 起是正式版，按语义化版本递增，1.x 内 MCP 工具契约、`config.json` 格式和命令行保持兼容；`release-prep.ps1` 对 1.x 生成“正式版”说明，草稿不再带 `--prerelease`，其余步骤与下文相同。v0.9.0 的草稿没有单独发布，它的内容随 1.0.0 发布。

## 每周预览版（发布列车）

当前 MCP SDK 固定版本、协议 revision 及客户端兼容注释以 [`Directory.Packages.props`](../../Directory.Packages.props) 为来源；运行时绑定见[架构协议说明](../architecture/architecture.md)。

负责人于 2026-11-01 决定每周五从 main 发布预览版，11-02 决定有已验证内容就提前发布。2026-11-04 决定：main 带 ADR-0049 的破坏性变化，按 **v0.5.0 预览版**发布，原 v0.5.0 的验收目标（小项目 16 页完全一致、客户页精确重绘）顺延到 **v0.6.0**。此后按 0.5.x 递增 patch；patch 不带破坏性契约变化，此类变化进入下一个次版本。2026-11-14 负责人决定 M8 不再以精确重绘为验收，从 main 直接发布 **v0.6.0**，之后按 0.6.x 递增。2026-11-05 起发布包在本机打（ADR-0051），`release.yml` 只能手动触发，推标签不会启动它。

只有受影响 Large 类已通过的功能可默认开启。逐行审阅 [待验台账](large-pending.md)：未关闭项保持默认关闭，或在发布说明中逐项明确标为“未实机验证”，不能将其算作已验证发布范围；`apiTry`、`actionTry` 已默认关闭，继续保持。随包携带待验实现不代表发布验收通过，也不改变发布范围内的 Large、Agent 评测和支持矩阵要求。

每班由维护者完成：

1. 同步 main 和标签（`git fetch origin main --tags`），在干净且 `HEAD == origin/main` 的检出中运行 `pwsh eng/scripts/release-prep.ps1 -Version 0.5.0`（后续换为下一 patch；带破坏性变化时换为下一个次版本，脚本只接受这两种）。脚本只更新三个产品项目的构建版本及 Claude 插件模板版本、将 CHANGELOG Unreleased 移入带当天日期的新版本节，并生成 `.local/release/v0.5.0-notes.md`；留下空的 Unreleased。它只读取本地 Git 引用，不联网、不提交、不打标签、不推送、不创建发布。
2. 审阅从 Unreleased 生成的中文说明和台账未关闭行，核对默认开关、受影响 Large 通过证据及明确排除的待验范围；补齐支持矩阵、Agent 与界面验收记录。台账缺失或格式不明仅提示证据缺口，由维护者核对。
3. 审阅并提交准备改动，在干净工作区执行 `pwsh eng/scripts/local-gate.ps1 -Full -Push`；必须是最终发布提交关卡全绿且已落到 main，不能沿用旧提交结果。准备脚本后的提交与关卡均为人工步骤；关卡若变基，重新核对该提交的验证证据。
4. 在该提交的 Release 构建上执行 `pwsh eng/scripts/smoke.ps1`（可用 `-HostPath` 指定已构建的 Host），完成 `doctor --offline`（未安装 EPLAN 只记警告）、stdio initialize 与 tools/list 往返；离线自检明确标记未检查实时 Bridge 与授权，不需要 EPLAN，任何失败均须处理，不能替代实机 Large。
5. 在通过关卡的准确提交上打标签、推送标签，再用生成说明创建 **draft prerelease**；按下节执行 ADR-0020 插件构建与 **Add-in SHA-256 整行交接**，再用 `release-package.ps1` 在本机打包并上传到草稿（[ADR-0051](../adr/0051-build-release-packages-locally.md)）。
6. 核对最终产物、哈希、实机证据和最终 ZIP 验收，最后由维护者发布草稿。脚本不会执行发布动作。打标签前先看 main 常规 CI 的结果。

若某个周五没有新增且完成验证的内容，**跳过该班**，在 [路线图](../roadmap.md) 记录日期与跳过原因，不消耗 patch 号、不为空列车打标签。

## 发布前

- 将 CHANGELOG 的 Unreleased 整理为目标版本，确认 main 的常规 CI 通过。
- 打标签前核对 `packaging/zip/README.md`：它会复制到 ZIP 根目录 `README.md`，必须与发布说明携带同一份支持矩阵，逐项检查下面的清单。
- 维护者审阅后通过本地关卡直接落到 main；从同一提交准备版本、验证并打标签。核对 Workbench 注册/撤销、任意程序目录 Host 定位与本地市场生成；`packaging/claude-plugin/` 提供模板和技能，`client-config` 在数据根目录生成含实际 Host 绝对路径的市场，中英文指南同步到技能副本。插件版本须与标签一致，缺少输入时打包失败。
- 维护者准备 PowerShell 7.4+、global.json 指定的 SDK、git、已登录的 gh、本机 EPLAN 2026 引用程序集和授权；关闭示例夹具，供脚本复制。脚本默认使用 2026.0.3 的 Platform 与 Electric P8 Bin，可用参数覆盖这两个目录，但引用程序集仍须属于 2026。本机 Electric P8 自 2026-11-06 起用负责人的群晖主数据，离线 Large 要加 `-OfflineVariantBin 'C:\Program Files\EPLAN\Pro Panel\2026.0.3\Bin'`，否则部件搜索和宏检查的离线测试失败。`release-addin.ps1` 单独运行，不与实机测试并行（v0.4.1 时离线宿主并行崩溃过一次）。
- 另行完成界面中的 Large 测试、Agent 评测、Workbench 冒烟检查（讲述人、高对比度、200% 缩放、中英文和键盘），并记录结果；离线宿主测试不能证明插件注册、审批窗口或 Ctrl+Z 正确。

## 标签、草稿与插件交接

以下命令由维护者执行；示例版本为 `v0.5.0`，在仓库根目录的 PowerShell 中运行。

```powershell
git tag v0.5.0 HEAD
git push origin v0.5.0
gh release create v0.5.0 --repo asckye/eplan-mcp --verify-tag --draft --prerelease --title 'v0.5.0 preview' --notes-file .local/release/v0.5.0-notes.md
eng/scripts/release-addin.ps1 -Tag v0.5.0 -WhatIf
eng/scripts/release-addin.ps1 -Tag v0.5.0 -OfflineVariantBin 'C:\Program Files\EPLAN\Pro Panel\2026.0.3\Bin'
```

`-WhatIf` 只显示计划，不联网、不建 worktree、不构建、不启动 EPLAN、不上传。实际执行会核对本地标签与远端标签（含附注标签的提交），在系统临时目录建立新的 detached worktree，确认干净，按标签版本构建 Release 插件（`EplanSign=false`、锁定还原）。工作区中的未提交修改不会进入产物。

脚本还从该 worktree 构建离线宿主及 Large 测试，将示例复制到该 worktree 的 scratch，在隔离管道上运行 `--filter-trait 'Host=Offline'`。无通过测试、有失败或跳过时不上传。临时进程环境恢复后退出，不修改 PATH、全局环境、插件注册或工程师的项目。

本机没有安装 EPLAN 时（负责人 2026-12-04 决定，v1.2.0 起），可加 `-SkipOfflineLargeReason '<原因，10–500 字符>'`：只用复制来的 2026 引用程序集（`-EplanBin`）构建插件，不构建离线宿主、不跑离线 Large；manifest 记 `offlineLargePassed: 0` 和 `offlineLargeSkipped` 原因，`release-package.ps1` 只在有原因时接受 0。发布说明必须写明跳过及代替它的实机证据（例如虚拟机实测）。

成功后输出 `EplanMcp-addin-v0.5.0.zip`，并只上传这个文件到**已有草稿**；禁止覆盖已有插件附件。ZIP 仅含三个产品 DLL、插件 SBOM 和标签/提交/测试数量记录，不含 EPLAN 程序集、授权、项目和测试日志。构建、测试输出及包保留在打印出的临时 worktree，供核查；保存需要的内容后，按脚本打印的 `git worktree remove --force -- ...` 命令清理。

将脚本打印的以下整行原样粘贴到 GitHub 草稿发布说明中，用实际哈希替换占位符；不要放进列表、行内代码或代码围栏：

```text
Add-in SHA-256: <64 位小写十六进制 SHA-256>  EplanMcp-addin-v0.5.0.zip
```

发布说明还须写明“程序包和插件由维护者在开发机上从标签 v0.5.0 构建，没有 GitHub 构建证明”，附提交号、离线 Large 结果、其他实机和 Agent 评测结果，并按以下清单列出“支持矩阵”（版本边界见 [ADR-0009](../adr/0009-supported-eplan-versions.md) 和[版本兼容性](../eplan/eplan-versions.md)）：

- [ ] 已验证 EPLAN 年份、完整构建号与变体：2026，实测 2026.0.3.25421，Electric P8、Pro Panel。
- [ ] 尚未验证：2024、2025、2027，留待 M7；与已验证版本分开列出。
- [ ] 暂不支持：2022、2023。
- [ ] 授权须包含 API Extension（API 扩展）。
- [ ] 授权须允许加载未签名 API 插件；0.x 插件未签名（[ADR-0007](../adr/0007-licensing-and-distribution.md)）。
- [ ] Windows 10/11 x64；本机安装与连接无需管理员权限，虚拟机网络权限需管理员授权。
- [ ] 客户端：Claude Code 与其他 stdio MCP 客户端；虚拟机连接须支持 Streamable HTTP，Claude 桌面版不适用，仅限宿主机与虚拟机私有网络、HTTP 不加密且没有密钥（访问只靠防火墙规则，ADR-0062）；仅 Claude Code 连接已实测，其他客户端、跨机器连接与 UAC 待验收，见[虚拟机部署](../getting-started/zh-CN.md#10-虚拟机部署)。

补齐上述附件和发布说明后，在 `release-addin.ps1` 保留的临时 worktree 上打包：

```powershell
eng/scripts/release-package.ps1 -Tag v0.5.0 -Worktree <脚本打印的 worktree>
```

脚本要求 worktree 干净且在标签提交上，先下载草稿里的插件 ZIP，核对说明中的哈希行、manifest 的标签、提交和测试记录；再发布 Host 与 Workbench、收集许可证、合并 SBOM、打包，生成校验文件，只上传到草稿，插件 ZIP 不覆盖。`release.yml` 保留但不再由标签触发。

## 产物与核查

插件 ZIP 的实际哈希必须符合发布说明中唯一且格式完全一致的 `Add-in SHA-256: …  EplanMcp-addin-vX.Y.Z.zip` 行，上传前再次核对；manifest JSON 的标签、提交和测试记录也必须符合。打包不执行 EPLAN，不自动发布 release。上传后在解压的程序包上跑 `smoke.ps1 -HostPath`，并扫描程序包里有没有本机路径。

Host 为 win-x64 自包含单文件；Workbench 为 win-x64 自包含目录，不附带字体（用 Windows 自带字体，ADR-0034 第 3 条 2026-11-20 第二次修订）。发布使用独立的 `packages.win-x64.lock.json`，常规 CI 继续使用原锁文件，两者都保持 locked mode。CycloneDX 6.0.0（Apache-2.0，仅构建工具）生成三个项目的 SBOM 后合并，并补充随包运行时和 TIA 主题。暂存 `app\` 的全部内容打进唯一顶层目录 `EplanMcp-<version>\`，包括点目录；不套 `app\`，不调用 Inno Setup。

以 `v0.5.0` 为例，发布保留以下 6 个附件：

- `EplanMcp-0.5.0.zip`：工程师下载的完整程序包，顶层目录 `EplanMcp-0.5.0\`；打开其中 `workbench\EplanMcp.Workbench.exe`。
- `SHA256SUMS.txt`：所有其他附件的 SHA-256，包括插件 ZIP、manifest 和安装文件清单；不计算自身的哈希。
- `EplanMcp-v0.5.0.cdx.json`：合并的 CycloneDX SBOM。
- `EplanMcp-v0.5.0-files.sha256`：ZIP 内每个文件的路径和 SHA-256（含版本顶层目录），供解压后逐文件核查。
- `EplanMcp-addin-v0.5.0.zip`：维护者构建的插件包。
- `EplanMcp-addin-v0.5.0.json`：从插件包提取的标签、提交和测试记录（manifest）。

不为每个附件单独生成 `.sha256` 文件。逐文件清单作为附件。没有构建证明：它要 GitHub Actions 的身份，本地打包做不到（ADR-0051）；v0.4.1 及更早版本的证明仍可用 `gh attestation verify` 核验。插件 ZIP 仅用于 ADR-0020 交接和核查，工程师无需另下。

```powershell
$asset = 'EplanMcp-0.5.0.zip'
$expected = @(Get-Content .\SHA256SUMS.txt | Where-Object { $_ -cmatch "^[0-9a-f]{64}  $([regex]::Escape($asset))$" })
if ($expected.Count -ne 1) { throw 'Missing or duplicate SHA-256 entry.' }
$actual = (Get-FileHash -LiteralPath ".\$asset" -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actual -cne $expected[0].Substring(0, 64)) { throw 'SHA-256 mismatch.' }
```

校验 SHA-256 不需要联网。维护者须下载最终 ZIP，在标准用户、无开发工具、断网的干净 Windows 虚拟机上完成 I1–I10，记录 SmartScreen 和智能应用控制状态。校验后先在 ZIP 属性中解除锁定，再解压到短且固定的任意目录；测试从 `workbench\EplanMcp.Workbench.exe` 勾选变体注册、客户端绝对路径和生成市场、失败提示、撤销后删程序及数据保留。升级必须先关闭 EPLAN、Workbench、客户端，再整体替换同一路径的程序目录；不依赖安装器做进程检查或拒绝降级。

卸载先移除需要清理的客户端配置/Claude Code 市场，在 Workbench 关闭登录自启动、撤销注册，成功后退出并删除程序目录。默认及自定义数据根目录均保留；程序移动后须重新注册、重写客户端配置或生成市场。一台电脑由一个 Windows 用户使用 EplanMcp（Q15）。确认所有证据齐全后，维护者手动发布草稿。

## 安装验收清单（M5 发布前逐项通过）
清单来源：本项目实机验证中踩过的坑，以及国内 EPLAN 插件用户反映的常见安装问题（[电气CAD吧插件商店](https://www.cad-bbs.cn/pluginstore/)的安装说明与用户评论）。

| # | 要求 | 用户常遇到的问题 |
|---|---|---|
| I1 | 安装、使用、卸载都**不需要管理员权限**，不需要"以管理员身份运行 EPLAN" | 不以管理员身份运行时，插件提示"未联网"或注册表访问被拒绝 |
| I2 | 只通过 EPLAN 官方的 `EplApiModuleAction` 注册插件，不写注册表、不往 EPLAN 安装目录复制文件 | 安装程序把类库复制到 EPLAN 目录、改注册表 |
| I3 | 安装后**无需手工**在 API 管理中卸载再加载；需要重启 EPLAN 时（例如更新插件，api-notes A8），安装程序明确提示 | 装完要在 API 管理中先卸载再加载，图标才出现 |
| I4 | 升级时直接覆盖安装，不需要先手工卸载旧版本 | 部分版本要求先卸载旧版再安装 |
| I5 | 安装和使用都**不需要联网**（MIT 开源，没有在线授权检查）；只有工程师点击“检查更新”时才访问 GitHub，只读版本号（[ADR-0066](../adr/0066-manual-update-check.md)） | 断网安装报错 |
| I6 | **不绑定电脑**，没有授权注册、注销和转移的流程 | 重装系统或换电脑后授权作废，转移要先注销 |
| I7 | 支持矩阵中的每个 EPLAN 版本都实际安装验证过；不支持的版本，`doctor` 给出明确提示 | 新旧版本兼容问题，例如某个小版本图标不显示 |
| I8 | 在虚拟机中同样可以安装和使用 | 虚拟机上授权受限 |
| I9 | 在 Workbench 或经 `uninstall-addin` 完全撤销注册后，再删除程序目录 | 卸载不干净、插件管理混乱 |
| I10 | 由 MSIX 打包的客户端（Claude 桌面版）启动时同样正常工作（ADR-0008） | 本项目实测：`%LOCALAPPDATA%` 被重定向；数据根目录和命名管道不受影响（spike S5） |

## 回归检查

回归检查运行 `pwsh -NoProfile -File tests/release/Release.Tests.ps1`，也由发布作业执行：检查 YAML、PowerShell 和 action SHA，以假附件验证交接与失败路径，并实际验证 ZIP 顶层目录、点文件、逐文件哈希、两类证明 subject 和附件清单；不会调用 EPLAN、git、gh 或网络。
