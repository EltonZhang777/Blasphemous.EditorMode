# Editor Mode 中文本地化词库

适用文件：`resources/localization/Editor Mode.txt`（`lang: zh` 段，387 键）
权威依据：仓库根目录 `GLOSSARY.md`；代码语义以 `Localization/`、`Editing/`、`Runtime/` 下的调用点为准。
权威层级：英文术语的含义以 `GLOSSARY.md` 与代码为准，中文写法以本表为准；含义有争议时先校正含义，再修正本表的译法。

**规范地位：本文件是编辑器中文本译名的唯一事实来源（single source of truth）。** 翻译工作区里的 CSV、校对报告、草稿都是工作产物，不具备规范地位；仓库内只有本表约束中文译文。决定记录见 `docs/adr/0011-govern-chinese-editor-translations-with-a-term-base.md`。

---

## 1. 怎么用

1. 新增或修改英文键时，先在本表查术语，再动笔。
2. 同一英文词只允许一个中文译名；下表“禁用/变体”列列出必须避免的写法。
3. 中文写法冲突时以本表为准；本表未收的术语，含义以 `GLOSSARY.md` 为准，译名按“同域同构”造词并补进本表。
4. 改完必须运行仓库的本地化测试（`Blasphemous.EditorMode.Tests/LocalizationFileTests.cs`）；键集合、占位符顺序与 `\n` 数量必须与英文完全一致。

---

## 2. 核心术语表

### 2.1 对象与场景

| 英文 | 中文 | 说明 / 禁用变体 |
|---|---|---|
| Room | 房间 | 游戏房间。禁用“场景”；scene/path 才译“场景/路径”。 |
| Room Overlay | 房间覆盖层 | overlay 固定“覆盖层”。 |
| Overlay | 覆盖层 | |
| Level | 关卡 | 禁用“等级”“关卡场景”。 |
| Level Framework | 关卡框架 | 单独出现的 Framework 亦作“框架”。 |
| Framework | 框架 | |
| Placement | 放置对象 | 动作 Place 才是“放置”。禁用“放置项”“摆放物”。 |
| Editable Overlay Placement | 可编辑覆盖层放置对象 | 禁用压缩写法“可编辑覆盖层放置”。 |
| Placeable Object | 可放置对象 | `GLOSSARY.md` 用语。 |
| Original Object | 原始对象 | 禁用“原版对象”“原有对象”；vanilla 作定语时用“原版”，如“原版原始对象”。 |
| Original Objects | 原始对象 | 页面名，与单数同译。 |
| Additions | 新增 / 新增内容 | 页面名用“新增”；指条目本身用“新增内容”。 |
| Room Identity | 房间标识 | identity 固定“标识”。 |
| Identity | 标识 | 禁用“身份”。 |
| Baseline | 基线 | 禁用“基准线”。 |
| Snapshot | 快照 | |
| Transform | 变换 | Unity 语境。禁用“转换”。 |
| Property | 属性 | |
| Authored state | 创作状态 | 关卡里已定义的原始状态，与“实时状态”相对。禁用“已创作状态”。 |
| Live state | 实时状态 | |
| Deletion state | 删除状态 | |

### 2.2 编辑与操作

| 英文 | 中文 | 说明 / 禁用变体 |
|---|---|---|
| Edit | 编辑 | |
| Modification | 修改 | |
| Deletion | 删除 | |
| Operation | 操作 | 报告中的 operation 指一次编辑/导入动作。 |
| Apply Modify | 应用修改 | 按钮名；正文引用时加引号。 |
| Remove Edit | 移除编辑 | 按钮名。 |
| Place | 放置 | 按钮/动作。 |
| Pick | 拾取 | 按钮名。 |
| Keep | 保留 | 冲突解决动作。 |
| Freeze / Resume | 冻结 / 恢复 | 成对使用；Resume 不译“继续”。 |
| Undo / Redo | 撤销 / 重做 | |
| Conflict | 冲突 | |
| Locatable | 可定位 | 禁用“可寻址”（addressable 另有其词）。 |
| Unlocatable | 不可定位 | |
| Targeted | 有操作指向 | 指未激活但被导入/待定操作指向的对象；禁用“定向”。 |
| Locked | 锁定 | |

### 2.3 创建器与来源

| 英文 | 中文 | 说明 / 禁用变体 |
|---|---|---|
| Creator | 创建器 | 组件名。禁用“创建者”（那是人）。 |
| Creator catalog | 创建器目录 | catalog=目录，不译“清单”。 |
| Creator registry | 创建器注册表 | registry=注册表。 |
| Creator inventory | 创建器清单 | inventory=清单，与 registry 区分。 |
| Creator source | 创建器来源 | source 在 creator 语境译“来源”。 |
| Loader | 加载器 | |
| Modifier | 修饰器 | 禁用“修改器”（易与游戏修改器/trainer 混淆）；与 Modification“修改”区分。 |
| Registry | 注册表 | |
| Inventory | 清单 | |
| Catalog | 目录 | |
| Content Catalog | 内容目录 | 面板标题。 |
| Source | 来源 | 导入/导出的文件语境译“源文件”。 |
| Provenance | 来源 | 与 Source 同译，靠上下文区分。 |

### 2.4 运行时与协调

| 英文 | 中文 | 说明 / 禁用变体 |
|---|---|---|
| Runtime | 运行时 | 作定语保留，如“运行时工厂”。 |
| Projection | 投影 | |
| Reconciliation | 协调 | 禁用会计术语“对账”。 |
| Reconciliation projection | 协调投影 | |
| Adopter | 接管器 | 接管框架已创建对象的组件；禁用“采用器”。 |
| Factory | 工厂 | |
| Diagnostic | 诊断 | |
| Hit | 命中 | 指针/射线命中。 |

### 2.5 导入导出

| 英文 | 中文 | 说明 / 禁用变体 |
|---|---|---|
| Level Export | 关卡导出 | |
| Level import | 关卡导入 | |
| Room import | 房间导入 | |
| Canonical | 正式 | canonical Level Export=“正式关卡导出”；禁用“规范关卡导出”。 |
| Committed | 已提交 | |
| Rollback | 回滚 | |
| Export / Import | 导出 / 导入 | |

### 2.6 会话与报告

| 英文 | 中文 | 说明 / 禁用变体 |
|---|---|---|
| Session | 会话 | |
| Level Edit Session | 关卡编辑会话 | 不再叠加“可编辑”，避免“编辑”重复。 |
| Entry | 条目 / 项 | 集合中的记录=“条目”；计数=“项”。 |
| Summary | 摘要 | |
| Report | 报告 | |
| History / Edit History | 历史 / 编辑历史 | |
| Step | 步骤 | |

### 2.7 界面

| 英文 | 中文 | 说明 / 禁用变体 |
|---|---|---|
| Page | 页面 | “页面：新增”“在原始对象页面不可用”。 |
| Inspector | 检查器 | |
| Selection | 选择 | |
| Candidate | 候选 | |
| Row | 行 | |
| Details | 详情 | |
| Retry | 重试 | |
| Preview | 预览 | |
| Not requested | 未请求 | |
| Ready | 就绪 | |
| Unavailable | 不可用 | |
| Disabled | 不可用 | 与 Unavailable 同译；由上下文区分。 |

### 2.8 保留原文（不译）

`P0`、`BaseModifier`、`RoomLoaded`、`Creators`、`CR` / `LF` / `CR/LF`、`Ctrl+C` / `Ctrl+V`、`P`、`flag:` / `gamemode:` / `penitence:`。

---

## 3. 状态值与枚举

| 英文 | 中文 | 备注 |
|---|---|---|
| Clean | 无改动 | 会话状态 |
| Partial | 部分完成 | 会话/报告状态；与“有改动”区分 |
| Dirty | 有改动 | |
| Failed | 失败 | |
| NotReady | 未就绪 | |
| none | 无 | 状态值；页面无内容时用 `<无>` |
| unknown | 未知 | |
| compatible | 兼容 | |
| blocked | 受阻 | 禁用“已阻止” |
| yes / no | 是 / 否 | |
| locked / not locked | 锁定 / 未锁定 | 状态栏用“锁定/否”对 |
| empty | 空 | 剪贴板 |
| passed / partial / failed | 已通过 / 部分完成 / 失败 | 报告状态 |
| `<none>` | `<无>` | 保留尖括号，表示占位为空 |

---

## 4. 句式规范

- **R1 参数缺失**：`必须提供 X。` —— 禁“X 为必填项”（表单语域）、“缺少 X”。
  例：`Original Object modification is required.` → `必须提供原始对象修改。`
- **R2 前置条件**：`需要 X。` 或 `X 前必须……`。
  例：`Original Object recoverable authored state is required for deletion.` → `删除原始对象需要可恢复的创作状态。`
- **R3 失败句**：动宾结构 + `失败：{0}`；禁“X 的失败”“X 查找失败”式名词堆叠。
  例：`The cursor Placement lookup failed: {0}` → `查找光标处的放置对象失败：{0}`
- **R4 拒绝句**：`X 拒绝了 Y。` 保持短句，不补“进行/予以”。
  例：`Projection rejected reconciliation.` → `投影拒绝协调。`
- **R5 不可用/不存在**：`无法 X。` / `没有 X。` / `X 不可用。`；规则性陈述用“不可 X”，一次性失败用“无法 X”。
  例：`Original objects cannot be removed.` → `原始对象不可移除。`
- **R6 冲突**：`多个操作指向同一标识，……前必须解决冲突。` 不省略“冲突”二字。
- **R7 引用 UI 名称**：按钮、命令、页面名加中文引号，如 `“应用修改”`、`命令“{0}”`。
- **R8 占位符**：`{n}` 原样保留，顺序不得调整；中文与占位符之间的空格沿用现有风格（本次未统一改动）。
- **R9 换行**：`\n` 原样保留，数量必须与英文一致（状态段落 2 个、原始对象段落 2 个）。
- **R10 量词**：条目用“个/条/项”按英文名词走；`{2} 项/操作` 这类并列保持“项/操作”，不写“个成功项/操作”。
- **R11 名词化压缩**：英文 3 个以上名词连用时，拆成动宾或补“的”，如 `原始对象的命中来源`、`原始对象操作的目标`。
- **R12 页面提示**：`在{1}页面不可用`（不加“的”，不加引号）。
- **R13 状态值**：单词化、不加句号；与标签区分（标签可带冒号）。
- **R14 不写译注**：UI 内不加括号解释、不加英文原词（保留原文的标识符除外）。

---

## 5. 标点与排版

- 中文正文一律全角标点；句末用“。”，并列用“、”，转折用“；”。
- 引号统一 `“”`；**禁用**直角引号 `「」` 与英文直引号 `"`。
- 破折号统一 `——`，标题与操作提示之间不空格：`重叠的原始对象——请选择一行`。
- 斜杠两侧空格沿用英文版式：`导入 / 待定操作`、`检查器 / 选择`。
- 省略号用 `…`（单字符），不用 `...`。
- 不在中文与占位符之间新增空格，也不删除原有空格（避免 UI 断行变化）。

---

## 6. 高频搭配（照抄即可）

- 创建器清单 / 创建器注册表 / 创建器来源 / 创建器目录 / 创建器加载器 / 创建器修饰器
- 可编辑覆盖层放置对象 / 放置对象标识 / 放置对象不可编辑
- 房间覆盖层 / 房间标识 / 房间导入
- 原始对象基线 / 原始对象标识 / 原始对象目录 / 原始对象操作 / 原始对象预览 / 原始对象实时状态
- 关卡框架快照 / 关卡框架键 / 关卡框架创建器注册表
- 运行时投影 / 运行时工厂 / 运行时接管器 / 运行时修饰器
- 协调投影 / 拒绝协调
- 正式关卡导出 / 已提交状态
- 编辑会话 / 关卡编辑会话 / 会话状态
- 部分完成（会话/报告）/ 有改动（会话）/ 无改动（会话）

---

## 7. 判断项（可推翻）

以下四条是本次校对中“改与不改”都会有人支持的判断，已按最合理方案落地；若要回退，改动面已列在括号里。

1. **Placement = 放置对象**（保留原译）。
   `GLOSSARY.md` 定义为 “One instance of a Placeable Object within a Layout”，强调“对象实例”；译“放置项”会与列表行“项”冲突，也丢掉对象义。代价是比“放置项”长 2 字，但 UI 中该词只出现在说明句和检查器，不占按钮位。
2. **Adopter = 接管器；Reconciliation = 协调**（改自“采用器/对账”，共 3 键）。
   代码注释为 “adopting objects already created by Level Framework”，是“接管已创建对象”；reconciler 的职责是幂等重建 Room Overlay，不是会计对账。
3. **Canonical = 正式；Authored = 创作**（改自“规范/已创作”，共 2 键）。
   canonical export 指已经写入、作为权威产物的导出文件；“正式”比“规范”更像玩家能理解的“正式版”。authored state 是关卡里已定义的状态，与 live state 相对，“创作状态”区分度足够。
4. **Targeted = 有操作指向**（改自“定向”，1 键）。
   代码用 `_targetedObjectKeys`（来自 modifications/deletions 的 identity）决定是否显示“否（有操作指向）”；“定向”在中文里没有这个含义。

> 另有两条属于“规范”而非“术语”，若团队另有约定可直接改：R1 的“必须提供”、R3 的“动宾+失败”。

---

## 8. 维护

- 新增术语：先加进本表，再用于译文；键值与词库在同一次改动内完成。
- 修改本表即修改规范：术语增删、禁用变体或句式规则的变化，都必须在同一次改动中检查受影响的键并更新译文。
- 术语只在某一域生效时，在“说明”里写清域，例如“仅 creator 语境”。
- 每次改完运行 `Blasphemous.EditorMode.Tests/LocalizationFileTests.cs`；键集合、占位符顺序与 `\n` 数量必须与英文完全对应。
