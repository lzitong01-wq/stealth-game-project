# 对话 UI 与节点说明

场景：`Assets/Scenes/EnemyTest_Office.unity`。  
对话数据在 `Assets/Settings/Story/`。  
打开工程用 Unity **2022.3.17f1c1**。不要执行 `Tools/Stealth Prototype/Build Office Scene`，那个菜单会按程序重做整张关卡，手动摆过的 NPC 和碰撞会被盖掉。

按 E 对话。对话打开时游戏时间不暂停，移动、敌人、广播都照常跑。广播字幕是别人的 HUD，不要为了给对话框让位去改它。

---

## 1. 玩家看到的界面

走近带 `StoryNpc` 的角色，脚下出现 **E 对话**。底图是名字牌 `tag_narrator`，尺寸 317×55。

按下 E 之后：

| 部分 | 用什么 | 位置 |
|---|---|---|
| 整屏边框 | `frame_complete` | 贴着游戏画面四边，对话打开时一直在，打开员工守则时也不收 |
| 说话人 | `tag_narrator` | 对话框左上方 |
| 对话框 | `panel_dialogue` | 画面偏下，黑底、浅色字 |
| 右下角按钮 | 纯黑底，字是浅色 | 还有下一句时写「继续」，没有下一句时写「结束」 |

字号：说话人 24，正文 30，按钮 27。

立绘不是必填。节点上的「立绘」空着就不留空框，正文从左边起排。

员工守则不是第二块全屏界面，而是画面中间一张 720×560 的卡片：

- 底是黑色，不用美术切图，避免九宫格拉伸花掉
- 左侧一条色块，颜色 `#A18B8F`（和画框主亮线同一色）
- 「已获得」用同一颜色。只有第一次拿到这份文档时出现，再读不出现
- 右下角是「关闭文档」

纸条、工牌仍是原来的纸页，没有改成这张黑卡片。

三张切图在 `Assets/Resources/UI/`：

- `frame_complete.png`：整张图，不要做九宫格
- `tag_narrator.png`：名字牌，也用来做「E 对话」
- `panel_dialogue.png`：对话框

换图不用改脚本。选中 `Assets/Settings/Story/StoryUiTheme.asset`，在 **对话界面切图** 里换 `Dialogue Frame`、`Name Tag`、`Dialogue Panel`。

---

## 2. 数据放在哪

对话不是挂在物体上的脚本逻辑，而是 Unity 的 **ScriptableObject** 资源，类型叫 `StoryConversation`。它像一份可以在 Project 窗口里点开编辑的对话稿。场景里的 NPC 只负责引用它。

| 资源 | 作用 |
|---|---|
| `StoryConversation` | 一段完整对话。里面有若干节点 |
| `StoryItemDefinition` | 文档、纸条或工牌。对话节点可以把它打开 |
| `StoryDialogueCatalog` | 编辑器用的目录，方便从下拉列表里选对话。不参与运行 |
| `StoryUiTheme` | 上面说的三张切图，以及一些旧的纯色（纸条、工牌还在用） |

现有文件：

- `Assets/Settings/Story/Conv_Guide.asset`：引导。第一句 → 员工守则 → 第二句 → 结束
- `Assets/Settings/Story/Conv_Twins.asset`：双子对话
- `Assets/Settings/Story/one.asset`：单句对话示例
- `Assets/Settings/Story/Item_Handbook.asset`：员工守则
- `Assets/Settings/Story/Item_Note.asset`、`Item_Badge.asset`：纸条和工牌

拉下代码后，如果 `EnemyTest_Office` 里还没有下面这些物体，执行一次 **Tools → Stealth Prototype → Bind Story Content**。它只补缺失的物体和空引用，不会改写已经填好的对话。

场景里应有：

- `Characters/NPC_Guide` 用 `Conv_Guide`
- `Characters/NPC_Twin2` 用 `Conv_Twins`
- `Characters/NPC_Twin3` 可以指定另一段对话
- `Props/Pickup_Badge`、`Pickup_Note` 是可拾取物
- `Systems/StoryRoot` 上的 `StoryDirector` 负责播放。场景里留这一个就够了

---

## 3. 节点怎么走

一段对话从 `startNodeId` 指向的节点开始。每个节点有自己的 `nodeId`，用 `nextNodeId` 指向下一节点。

节点只有三种：

| 检查器里的名字 | 程序里的枚举 | 发生什么 |
|---|---|---|
| 普通对白 | `Line` | 显示说话人和正文。按钮是「继续」或「结束」 |
| 显示文档／物品 | `ShowItem` | 关掉对话框，打开节点上指定的物品。关掉文档后，从该节点的「下一节点」继续，只接一次 |
| 正常结束 | `End` | 这段对话结束 |

下面两种情况也会结束，按钮会写成「结束」：

- 「下一节点」留空
- 「下一节点」写了编号，但这份对话里没有这个编号

结束时才会把这段对话记成已完成，并触发 `StoryDirector.DialogueCompleted`。中途关掉（现在对话框上没有单独的关闭按钮；测试代码里的 `PressCloseDialogue` 仍算中断）不会记完成。同一段对话可以再按 E 重看。

R 重开关卡会清掉本局的完成记录和已获得物品。

员工守则那条节点的接法是：

1. 普通对白，下一节点指向「显示文档」
2. 显示文档，物品选 `Item_Handbook`，下一节点指向关文档后要说的那句
3. 普通对白，下一节点指向结束节点，或留空

玩家点「关闭文档」之后，出现的是第 2 步写的下一节点，不是文档节点本身。

---

## 4. 加一段新对话

### 4.1 新建对话资源

在 Project 窗口进入 `Assets/Settings/Story/`。

右键 → **Create → Stealth → Story Conversation**。

点开这份资源，填：

- **Conversation Id**：这段对话的唯一编号，用英文，例如 `reception`。完成事件用的是这个字，不要和已有的 `guide`、`twins`、`one` 重复
- **Start Node Id**：第一个要播放的节点编号。必须和下面某个节点的「节点编号」完全一致，包括大小写

然后在节点列表里按 **+** 增加节点。可以拖动手柄排序，排序只影响检查器里的阅读顺序，播放顺序只看「下一节点」。

每个节点：

| 字段 | 怎么填 |
|---|---|
| 节点编号 | 本份对话内唯一，例如 `n1`、`n2`。不要空着，不要两个节点用同一个编号 |
| 类型 | 普通对白 / 显示文档／物品 / 正常结束 |
| 说话人 | 显示在名字牌上。文档节点可以空着 |
| 正文 | 对话框里的字。文档节点的正文不会显示，字写在物品资源上 |
| 立绘 | 可空 |
| 下一节点 | 下一句的节点编号。结束就留空 |
| 文档或物品 | 只有「显示文档／物品」需要拖一个 `Story Item` |

检查器会提示这些问题，有提示时按提示改，否则可能一按 E 就没有界面：

- 节点编号为空，或重复
- 起始节点对不上任何一个节点编号
- 「显示文档／物品」没有拖物品
- 普通对白的下一节点编号在这份对话里不存在

**两个容易填错的下拉框**

「选择起始节点」和每个节点右边的下一节点下拉，在左边文本框还是空的时候，右边也会显示列表里的第一项。那只是下拉框的显示，不代表已经写进资源。以左边文本框里的字为准。没有下一句时，左边留空，不要去点右边的下拉，一点就会把编号写进去，对话会跳到那一句，甚至自己接自己。

起始节点同样：新建资源时默认字是 `start`。如果你的第一个节点叫 `n1`，把起始节点改成 `n1`。留着 `start` 的话，游戏里按 E 不会出对话框。

### 4.2 新建一份文档或物品

右键 → **Create → Stealth → Story Item**。

| 字段 | 怎么填 |
|---|---|
| Item Id | 唯一编号。第一次获得时用来判断要不要写「已获得」 |
| Title | 卡片标题，例如「员工守则」 |
| Meta | 标题下面的一行小字 |
| Body | 正文。员工守则这种长文放这里，可以滚动 |
| Image | 可空 |
| Layout | `Document` 用黑底卡片；`Note` 纸条；`Badge` 工牌 |

把这份物品拖到对话节点的「文档或物品」上。

### 4.3 接到场景里的人身上

选中 NPC，上面要有 `Story Npc` 组件。没有就 Add Component，搜 `Story Npc`。

- **Conversation**：把刚做的 `Story Conversation` 拖进来。拖了才算绑上
- **World Label**：头顶名字
- **Label Color**：头顶名字的颜色

「从对话目录指定」那个下拉也一样：资源还是 None 时，下拉可能已经显示目录里的第一段。那不是已经指定。要在下拉里重新选一次，或直接把资源拖到 Conversation 槽。

NPC 不需要碰撞体。玩家走到距离该物体位置 1.85 米内，按 E。这一下 E 的优先级是：翻越（必须蹲着）、符咒背刺、然后才是最近的可交互物。对话不会抢走翻越。

同一份 `Story Conversation` 可以拖给多个人，他们会说同一段内容。

### 4.4 目录

`StoryDialogueCatalog` 只是检查器里的名单。新对话放进 `Assets/Settings/Story/` 后，执行一次：

**Tools → Stealth Prototype → Refresh Dialogue Catalog**

它只会补上还没有的条目，不会改已经写好的对话正文。

**Tools → Stealth Prototype → Bind Story Content** 也一样：场景里缺的 NPC、拾取物会补上；已经指定过的对话和物品不会被覆盖，已经写好的句子也不会被写回去。

---

## 5. 照着做一段新对话

下面做一段三句的前台对话。编号可以换成自己的，但同一份资源里的编号必须对得上。

1. 在 `Assets/Settings/Story/` 右键，**Create → Stealth → Story Conversation**，命名为 `Conv_Reception`。
2. 点开它：
   - Conversation Id 填 `reception`
   - Start Node Id 填 `a1`
3. 加四个节点：

| 节点编号 | 类型 | 说话人 | 正文 | 下一节点 | 文档或物品 |
|---|---|---|---|---|---|
| a1 | 普通对白 | 前台 | 行政处在走廊尽头。 | a2 | 空 |
| a2 | 显示文档／物品 | 空 | 空 | a3 | 拖入一份 Layout 为 Document 的 Story Item |
| a3 | 普通对白 | 前台 | 看完再过去。 | a4 | 空 |
| a4 | 正常结束 | 空 | 空 | 空 | 空 |

4. 若还没有那份文档：右键 **Create → Stealth → Story Item**。Item Id 填 `reception-note`，Title 填标题，Body 填正文，Layout 选 `Document`。把这个资源拖到 a2 的「文档或物品」。
5. 看检查器警告。有「起始节点不存在」或「下一节点无效」就先改编号，不要进游戏试。
6. 场景里选一个 NPC，Add Component → `Story Npc`，把 `Conv_Reception` 拖到 Conversation。World Label 填头顶要显示的名字。
7. 保存场景。走进 1.85 米，出现「E 对话」。按 E 应看到 a1。点继续打开文档。点「关闭文档」应看到 a3。再点一次，按钮是「结束」，对话记完成。
8. 执行 **Tools → Stealth Prototype → Refresh Dialogue Catalog**，这段对话会出现在 NPC 的「从对话目录指定」里。

只要一句、说完就结束：只留一个普通对白，节点编号和 Start Node Id 写成同一个字，下一节点留空。按钮会直接是「结束」。

---

## 6. 改已有的一句词

直接打开对应的 `Story Conversation`，改那个节点的正文，保存资源。

不要为了改一句词去改 `StoryContent.cs`。那个文件里现在只留着物品的初始文本，而且只在对应物品资源还不存在时才会用来生成。资源已经在工程里时，改脚本不会改变游戏里读到的字。

---

## 7. 相关文件

| 路径 | 做什么 |
|---|---|
| `Assets/Scripts/Story/StoryConversation.cs` | 对话资源和节点字段 |
| `Assets/Scripts/Story/StoryItemDefinition.cs` | 文档、纸条、工牌 |
| `Assets/Scripts/Story/StoryDirector.cs` | 播放、完成记录、打开文档后回到哪一句 |
| `Assets/Scripts/Story/StoryView.cs` | 对话框、整屏边框、员工守则卡片 |
| `Assets/Scripts/Story/StoryActors.cs` | 场景里的 `Story Npc` 和 `Story Pickup` |
| `Assets/Scripts/Stealth/OfficeSession.cs` | E 键。对话打开时不再触发世界交互 |
| `Assets/Editor/StoryConversationEditor.cs` | 检查器里的节点列表和警告 |
| `Assets/Editor/StorySceneBinder.cs` | 菜单 Bind Story Content |
| `Assets/Settings/Story/` | 已经写好的对话和物品 |
| `Assets/Resources/UI/` | 边框、名字牌、对话框切图 |
| `Assets/Settings/Story/StoryUiTheme.asset` | 三张切图的指定位置 |
| `Assets/Scenes/EnemyTest_Office.unity` | 正在玩的关卡 |

`Library`、`Temp`、`Logs`、`UserSettings` 是本机生成的，不要提交。

---

## 8. 不要动的规则

- 不改玩家移动、敌人 AI、E 键的原有优先级
- 对话不设置 `Time.timeScale`
- 不把广播字幕从屏幕底部挪走
- 不运行 Build Office Scene
- `frame_complete` 保持整图，不要在 Sprite Editor 里加 Border 再改成 Sliced，拉开会花
- 提交时带上 `.meta`。对话资源、贴图、脚本丢了 meta，别人打开工程会对不上引用
