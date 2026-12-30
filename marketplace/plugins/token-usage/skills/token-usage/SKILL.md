---
name: token-usage
description: 统计本机 Codex Token 消耗、每日趋势、各模型用量、输入输出、推理和缓存命中率。Use for Codex token usage reports and historical consumption.
---

用 node 运行本 SKILL.md 同目录下的 usage.mjs，传入 --json。使用技能所在绝对路径，保留用户的工作目录。无需安装依赖或读取原始对话。

按用户要求汇总 days（本地日期）或 models（按日期和模型的明细）。默认展示今天、近七天、本月、全部，以及今日缓存命中率。近七天含今天。缓存命中率为 cached / input，分母为零、数据缺失或不完整时显示横线。cached 已包含在 input 中，reasoning 已包含在 output 中，只用 total 汇总。不要将 Token 换算成账单或套餐余额。若有 warnings 或没有有效数据，明确说明覆盖范围。仅在用户要求时展示会话标识。


按 provider 与 model 组合分组，同名的不同服务商请分别展示。普通数字来自日志或完整字段的精确计算，不等于计费凭证。null 或 — 表示缺失，不能当作 0。字段名出现在 partial 中表示仅部分记录有数据，数值前加 ≥，出现在 estimated 中表示估算，数值前加 ≈。模型行的 window 是当日该模型最近一次记录的窗口，kind=reported 来自日志，estimated 是配置或目录推算，missing 表示缺失。不要根据模型名称编造容量。