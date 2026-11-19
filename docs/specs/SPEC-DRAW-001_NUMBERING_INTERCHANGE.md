---
id: SPEC-DRAW-001
type: spec
status: accepted
owner: project
created: 2026-07-25
updated: 2026-09-09
related:
  - SPEC-TOPO-001
  - ADR-0001
  - REF-SCHEMA-001
  - TASK-DRAW-001
  - TASK-CAD-001
supersedes:
  - LEGACY-DRAWING-NUMBERING
superseded_by:
---

# SPEC-DRAW-001：编号、方向与图纸交换

## 1. 目标

模型、Excel、DXF、JSON 和 CAD 必须消费同一有向 Beam Line/Span 结果，避免局部坐标、编号和梁表左/中/右互相漂移。

## 2. 编号要求

| ID | 要求 |
|---|---|
| DRAW-R001 | 交付 Span 编号为 `<楼层>-<PB|SB><梁线序号>-<跨号>`，例如 `F1-PB5-3`；跨号不含 `S`。 |
| DRAW-R002 | 同一父 Span 内连续相同截面的 Object 合并为截面段，段编号为 `<Span编号>.1`, `.2`, ...，沿 I→J 排序；A-B-A 为三段。源 Object 的 GUID 和名称仍保留用于审计，父 Span 不变。payload 2.3 使用此语义；兼容读取 2.0/2.1/2.2，旧 payload 不自动重号。 |
| DRAW-R003 | Excel、DXF、JSON、工作簿和写回调用同一 formatter/resolver，不得各自拼接字符串。 |
| DRAW-R004 | GUID 是身份，编号是可变投影；新增对象导致编号变化时必须生成 added/removed/renumbered 差异。 |
| DRAW-R005 | 未受 override 影响的楼层和梁线应保持编号稳定。 |

## 3. 方向要求

| ID | 要求 |
|---|---|
| DRAW-R006 | Beam Line 保存唯一 `i_point/j_point` 和 `local_1_direction`。 |
| DRAW-R007 | 模型 Object I→J、局部 1 轴、Span 路径、计算站点和配筋协调沿结构方向。交付梁表的 ET1/ET2 和计算结果 DXF 的左右端按父跨编号文字正向解释。 |
| DRAW-R008 | 父跨文字从完整结构路径的累计长度中点取切线，归一化为可读角度。父跨编号、其 `.n` 编号和计算结果文字统一采用该角度。归一化若翻转 180°，梁表和计算结果的两端随显示交换；跨中、编号、路径顺序和结构 I/J 保持原义。 |
| DRAW-R009 | 无法取得有效父跨平面切线时标注方向未知，并将该跨计算结果标为错误。历史梁表缺少方向信息时须明确标出未确认，并以原结构顺序供核查。 |

实现必须保持文字表现层与结构方向分离；持久稳定编号、正式 CAD JSON、模型截断及 I/J 协调由
[TASK-CAD-001](../delivery/tasks/TASK_REGISTER.md) 作为后续交付门禁管理。

## 4. 交换数据要求

正式交换包至少包含：

- `schema_version`、生成时间、run ID、模型路径/哈希、源/副本标识。
- ETABS/API、Git/dirty、配置、拓扑/编号算法版本和单位。
- Beam Line/Span ID、PB/SB、楼层、GUID、当前 Object 名、I/J 路径和三维坐标。
- 支承来源、弧形/悬挑/多截面状态、异常和人工 override 来源。
- 设计/配筋引用或稳定关联键，不在多个文件复制需求数字。梁表 JSON 的 `schedule_display_revision=parent_label_v1` 与 `parent_label_directions` 按父跨记录角度及两端是否交换。历史 JSON 可使用同次运行的 `topology_spans.csv` 恢复显示方向。

字段见 [Interchange Schemas](../reference/schemas/INTERCHANGE_SCHEMAS.md)。

## 5. 模型修改边界

模型整理和图纸导出是两个阶段。写回必须生成预览、使用工作副本、显式确认并按 GUID 验证；CAD 只消费确认后的交换数据，不直接修改 ETABS。

## 6. 验收顺序

1. 拓扑不变量通过。
2. I→J 与模型写回计划一致。
3. 编号重复运行稳定。
4. DXF 一跨一条 polyline，文字正向可读，顶点顺序保持并与结构 I→J 一致。
5. JSON schema 和哈希完整。
6. 抽查非对称配筋，分别验证 CAD 编号文字、计算结果数值、Excel 端部字段与结构路径的物理端点一致。
