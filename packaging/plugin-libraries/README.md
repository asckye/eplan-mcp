# 内置插件源

`builtin/<id>/pack.json` 是构建输入，保留固定来源日期与插件元数据；`resources` 由构建器扫描旁边的 KnowledgeDocument 文件生成，不手写摘要。

Host 构建与发布复用 `PluginLibraryBuilder`、`PackWriter`、`PackArchive`，将 `library.json` 和 `.eplanpack` 写入输出的 `plugin-libraries/builtin/`。同一份源产生相同的 PackDigest 和归档字节；仓库不保存二进制归档。

## 内置插件

| 插件 | 标准 | 内容 | 状态 |
|---|---|---|---|
| `iec-base` | IEC 60617、IEC 81346-2 | 端子排定义等默认值和符号事实 | — |
| `iec-60204-1` | IEC 60204-1:2016 | 导线颜色 6 条 | 已签核 1.0.0（2026-11-10），见 [IEC 签核表](../../docs/process/rule-pack-signoff-iec.md) |
| `iec-81346` | IEC 81346-2 | 设备字母码 10 条 | 已签核 1.0.0（2026-11-10），同上 |
| `gb-t-5226-1` | GB/T 5226.1-2019 | 导线颜色 6 条（规则数据同 IEC 60204-1，等同采用） | 已签核 1.0.0（2026-11-10），见 [GB/NFPA 签核表](../../docs/process/rule-pack-signoff-gb-nfpa.md) |
| `nfpa-79` | NFPA 79:2024 | 接地、接地导体、动力、交直流控制颜色 8 条 | 已签核 1.0.0（2026-11-10），同上 |
| `nom-001-sede` | NOM-001-SEDE-2012 | 接地导体和接地的电流导体颜色 4 条；墨西哥项目与 `nfpa-79` 一起用 | 已签核 1.0.0（2026-11-10），同上 |

规则只有参数和条款号，不含标准原文；条款号来自二手资料。审图只检查收录的规则，结果干净不等于图纸符合标准。公司自己的作图取值不放这里，按 [公司作图配置模板](../../docs/templates/company-drawing-profile.example.md) 写在公司自己的仓库或 `kind: company` 插件里。

`iec-base` 的标准编号只作适用标签，不宣称标准符合性。P1 仅提供 A83 已验证的端子排定义 `TDEF`/0；中断点默认值尚未核实，留给维护者后续补充。
