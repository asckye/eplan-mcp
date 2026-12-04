# MCP Registry 元数据（草稿）

[server.json](server.json) 是 EplanMcp 在[官方 MCP Registry](https://registry.modelcontextprotocol.io) 的条目草稿，命名空间 `io.github.asckye/eplan-mcp`，格式按 schema `2025-12-11`。决策见 [ADR-0068](../../docs/adr/0068-mcp-prompts-and-engineering-skills.md)。

## 为什么还不能发布

Registry 只收这几种包：npm、pypi、nuget、oci、cargo、mcpb。EplanMcp 发布的是 GitHub Release 上的 ZIP 安装包，加上要在 EPLAN 里注册的插件，不属于任何一种，所以草稿里没有 `packages`。真正发布前要先选一种可安装的包（例如 `.mcpb` 包或 NuGet dotnet tool），再补 `packages`，同时：

- 改 `eng/scripts/release-prep.ps1`：它现在只认 server.json 里唯一的 `version` 字段，加了包以后包也有 `version`；
- 改 `DistributionMetadataTests`：它断言草稿没有 `packages`。

## 版本

`version` 和产品版本一致：`release-prep.ps1` 准备发布时和插件 `plugin.json` 一起改，`DistributionMetadataTests` 检查它等于 Host 的版本。

## 校验

按官方 schema 校验（PowerShell 7 自带 `Test-Json`）：

```powershell
Invoke-WebRequest https://static.modelcontextprotocol.io/schemas/2025-12-11/server.schema.json -OutFile $env:TEMP\server.schema.json
Test-Json -Path packaging/mcp-registry/server.json -SchemaFile $env:TEMP\server.schema.json
```

发布用官方的 `mcp-publisher`：先 `mcp-publisher login github`（证明拥有 `io.github.asckye` 命名空间），再在本目录执行 `mcp-publisher publish`。这一步对外公开，须项目负责人决定后由负责人执行。

## 其他代理安装 Skills

仓库根目录的 [skills.sh.json](../../skills.sh.json) 把 `npx skills add asckye/eplan-mcp` 指到 `packaging/claude-plugin/eplan-mcp/skills`，和 Claude Code 插件用同一批 Skill，不复制、不做软链。其中 `getting-started` 讲的是本机安装后的连接排查，对没有安装 EplanMcp 的代理没有用处。
