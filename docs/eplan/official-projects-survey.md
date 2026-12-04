# EES 官方项目调查（2026-11-07）

17 个官方包恢复成 scratch 项目后用 EplanMcp 工具读出的概况。"生成的报表"包括电缆图、端子图、部件清单与汇总、目录、设备清单、端子排和电缆总览、结构标识符总览。官方文件本身不入库。

| 项目 | 页数 | 原理图 | 总览 | 生成的报表 | 占位符 | 主要页类型 |
|---|---|---|---|---|---|---|
| EES_basic_gb | 9 | 1（11%） | 0 | 2 | - | TitlePage 6, TableOfContents 1, StructIdentifierOverview 1, Circuit 1 |
| EES_blocks_gb | 22 | 10（45%） | 0 | 0 | - | Circuit 10, Graphics 9, TitlePage 3 |
| EES_stacking_gb | 121 | 28（23%） | 8 | 74 | - | InterconnectDiagram 27, Circuit 27, TerminalDiagram 21, PartsSumList 9, Overview 8, TitlePage 6 |
| EES_parts_gb | 47 | 12（26%） | 1 | 2 | 8 | Graphics 24, Circuit 10, TitlePage 3, TableOfContents 2, CircuitFluid 1, Overview 1 |
| EES_additional_iec | 547 | 203（37%） | 51 | 23 | 46 | ModelView 177, Circuit 168, PanelLayout 58, Overview 51, CircuitSingleLine 34, Graphics 29 |
| EES_stacking_iec | 134 | 28（21%） | 8 | 84 | 7 | InterconnectDiagram 27, Circuit 27, TerminalDiagram 21, PartsSumList 15, PartsList 8, Overview 8 |
| EES_wallbox_iec | 37 | 7（19%） | 0 | 17 | 0 | Circuit 7, TitlePage 6, PartsSumList 4, ModelView 4, TerminalDiagram 3, InterconnectDiagram 3 |
| EES_hvac_iec_1 | 199 | 50（25%） | 20 | 103 | 62 | Circuit 49, InterconnectDiagram 41, TerminalDiagram 29, Overview 20, PreplanningPlanningObjectOverview 12, PartsSumList 10 |
| EES_hvac_iec_2 | 72 | 18（25%） | 0 | 0 | 50 | ProcessAndInstrumentationDiagram 40, Circuit 18, Graphics 10, TitlePage 3, ExternalDocument 1 |
| EES_s7_1500 | 98 | 26（27%） | 14 | 50 | 21 | Circuit 25, TerminalDiagram 22, Overview 14, PartsSumList 10, TitlePage 6, TableOfContents 5 |
| EES_rittal_3d | 44 | 0（0%） | 0 | 14 | 0 | ModelView 23, TitlePage 6, PartsList 6, PartsSumList 5, TableOfContents 2, ExternalDocument 1 |
| EES_plc_tags_tia | 98 | 26（27%） | 14 | 50 | 21 | Circuit 25, TerminalDiagram 22, Overview 14, PartsSumList 10, TitlePage 6, TableOfContents 5 |
| EES_device_list_1 | 14 | 1（7%） | 0 | 6 | 0 | TitlePage 6, ExternalDocument 1, TableOfContents 1, StructIdentifierOverview 1, TerminalStripOverview 1, TerminalDiagram 1 |
| EES_device_list_2 | 11 | 1（9%） | 0 | 3 | 0 | TitlePage 6, ExternalDocument 1, TableOfContents 1, StructIdentifierOverview 1, TerminalStripOverview 1, Circuit 1 |
| EES_phoenix_planning_1 | 15 | 2（13%） | 0 | 7 | 0 | TitlePage 6, TerminalDiagram 3, Circuit 2, TableOfContents 1, StructIdentifierOverview 1, TerminalStripOverview 1 |
| EES_phoenix_planning_2 | 14 | 2（14%） | 0 | 6 | 0 | TitlePage 6, TerminalDiagram 3, Circuit 2, TableOfContents 1, StructIdentifierOverview 1, TerminalStripOverview 1 |
| EES_rittal_ebuild | 3 | 1（33%） | 1 | 0 | 0 | TitlePage 1, Overview 1, Circuit 1 |
| EES_rockwell_iab | 6 | 0（0%） | 2 | 0 | 0 | TitlePage 4, Overview 2 |

## 要点
- **真实项目里原理图只占 19–27%。** 码垛系统（GB 121 页、IEC 134 页）、充电桩（37 页）、楼宇 HVAC（199 页）、S7-1500（98 页）：原理图 19–27%，EPLAN 生成的报表 46–63%，PLC 卡总览 7–14%。一个 200 页的项目，要画的原理图大约 40–55 页，其余由 EPLAN 生成或由 PLC 配置生成。
- **参数化在官方示例里真的在用：** 码垛系统 7 个占位符，S7-1500 21 个，HVAC 62 个，部件宏项目 8 个。值集例子：24V 选择性模块每通道 3A–10A，模拟量卡每通道 U/I，SITOP 电源单机/并联。
- **5 个 `.zw9` 用不了：** IEC 原理图块和部件宏项目（DE、EN）、HVAC 项目模板。EPLAN 2026 提示"必须更新所使用的项目模板或基本项目"，旧版基本项目要先升级。工具还不能升级基本项目（缺口）。
- `EES_plc_tags_tia` 和 `EES_s7_1500` 页类型完全相同，是同一个项目的两种用法（PLC 数据交换）。
- 值得接着研究的最佳实践（都是"从清单到图纸"）：设备清单导入（Start → Result）、Phoenix 端子规划（Start → Result）、与 TIA 交换 PLC 变量。

## 项目名对照
`EES_basic_gb` GB 基本项目模板 2022；`EES_blocks_gb` GB 原理图块宏项目 2023；`EES_parts_gb` GB 部件宏项目 2022；`EES_additional_iec` IEC 补充数据（部件宏总项目）；`EES_stacking_gb/iec` 码垛系统；`EES_wallbox_iec` 充电桩；`EES_hvac_iec_1/2` 楼宇 HVAC 示例和 HVAC 宏项目；`EES_s7_1500` 西门子 S7-1500 与 ET200SP；`EES_rittal_3d` Rittal 3D 机柜；`EES_plc_tags_tia` TIA 变量交换；`EES_device_list_1/2` 设备清单导入的结果和起点；`EES_phoenix_planning_1/2` 端子规划的结果和起点；`EES_rittal_ebuild` Rittal eBUILD 信号灯柱；`EES_rockwell_iab` Rockwell IAB。
