# 对话归档：PICO Space Pro「东方道士在西方魔法学院当交换生」选题立项与工程落地

- **原对话 ID**：`40c0cad5-28c3-4fa2-a941-3860d61d47ca`（[跳转原对话](conversation://40c0cad5-28c3-4fa2-a941-3860d61d47ca)）
- **原对话时间**：`2026-12-10 10:13:16 ~ 11:35:33 (+08:00)`
- **归档时间**：`2026-12-10 11:55 (+08:00)`
- **关联项目目录**：[TaoistMagicAcademy](../../TaoistMagicAcademy/README.md)
- **原始选题附件**：[topic_brief_original.jpg](./attachments/topic_brief_original.jpg)

---

## 一、原始选题截图内容

![原始选题截图](./attachments/topic_brief_original.jpg)

> **选题五：体验东方道士在霍格沃茨当交换生的一天...**
>
> **【场景设定】**
> 用AI制作东方道士来到霍格沃兹魔法世界当交换生的游戏，戴上PICO Space Pro以东方道士的第一视角体验游戏。
>
> **依次递进三个游戏环节：**
> 期间穿插符咒、炼丹、引雷、御剑飞行对上魔法世界的魔药、咒语、飞天扫帚

---

## 二、需求对齐与核心决策锁死（Grill-Me 三轮结果）

在原对话中经过 3 轮 Grill-Me 决策对齐及补充确认，以下项目边界已锁定并获审批通过：

| 决策维度 | 最终锁定方案 |
| :--- | :--- |
| **最终交付形态** | 面向视频成片的「**高光可玩版**」（三关独立跑通核心交互，优先保证真机第一视角录屏出片与 PICO 卖点展示） |
| **人员与周期** | **单人独立制作**，总周期 **1～2 周（按 12 天排期）** |
| **个人技术背景** | 有 Unity 或 UE 基础（懂编程，可配合 AI 写脚本、搭场景与调灯光） |
| **开发算力** | 高配 Windows 电脑（RTX 3080/4070 及以上），可流畅跑高画质 PCVR 串流 |
| **头显与外设** | 已有（或很快拿到）**PICO Space Pro 真机，仅主机无手柄**（100% 裸手手势 + 眼动/视线交互） |
| **资产与预算策略** | 已有 Codex / Gemini 等 AI 订阅模型；**如有现成高质量 3D 资产包可购买** |
| **还原度底线** | **不妥协三项**：写实级宏大场景（哥特礼堂/古堡高空）+ 高还原度会动/有表情对戏的 NPC + 写实级中西道具模型 |
| **IP 合规与视觉风格** | 泛化为「**西方魔法学院**」（规避华纳/霍格沃茨版权，适合商单投放）；**MR 彩色透视 + VR 写实大场景结合** |
| **必露产品卖点（全 5 项）** | ① 裸手手势追踪 + 眼动锁定；② 10ms 低延迟 MR 彩色透视；③ 4K Micro-OLED + PCVR 高码率串流/DP 直连；④ 264g 分体轻量化佩戴；⑤ PICO OS 6 原生 AI（Seedance Space 180° 沉浸视频 + 豆包实时语音） |
| **技术架构拍板** | **单一 Unity URP 工程「一机双轨」**：第一关 Android 原生 APK（MR 透视 + dToF 遮挡）+ 第二/三关 Windows PCVR（PICO Connect / DP 直连 + OpenXR 26 关节裸手透传） |

---

## 三、完整对话记录摘要与关键结论

### 第 1 轮（10:13）｜PICO Space Pro 产品能力调研与选题匹配

- **用户提问**：你知道 pico space pro 这个产品吗？（附选题截图）
- **调研与核心结论**：
  - **产品定位**：字节跳动旗下 PICO 于 **2026 年 12 月 2 日**发布的旗舰级混合现实（MR）头显（原代号 Project Swan），定位「智能空间计算机」，对标 Apple Vision Pro，国内 16GB+256GB 售价 **15,999 元**。
  - **硬件特性**：
    - **分体极轻设计**：外置随身计算盒 + 100Gbps 定制聚合光纤线，头显本体仅重 **264g**。
    - **光学与芯片**：双 1.35 英寸 **4K Micro-OLED**（单眼 `3840×3552`，中心 PPD 45+），105° 水平 FOV；高通 3nm 骁龙至尊空间计算处理器 + 自研 **PICO Luna** 协处理器，13 路传感器，端到端 VST 透视延迟 **~10ms**，支持眼动对焦透视（ETAF）。
    - **交互与生态**：主打眼动 + 26 关节高精度裸手手势（手柄为选配）；运行 **PICO OS 6**，深度集成豆包大模型与 **Seedance Space**（180° 立体沉浸视频生成模型），支持 WebXR、OpenXR/Unity（含 Coding Agent 友好的 PICO CLI）、高码率无线 PCVR 串流（PICO Connect v10.4.5+ 支持裸手骨骼透传）与 DP 直连。
  - **与选题的匹配点**：裸手演法术（画符、结印、引雷、炼丹、御剑）极具节目效果，且轻量化分体架构非常适合穿道袍做大动作实拍。

---

### 第 2 轮（10:15）｜选题可行性深度评估（综合评分：8/10）

- **用户提问**：关于我发给你的这个选题，结合网上可用资源和设备自身能力，判断一下可行性。
- **核心判断**：**可行性高（8/10）**，前提是按「**3 个独立短交互小关卡 + AI 工具链拼装**」执行，而非大而全的开放世界 RPG。
- **三关可行性与风险规避评估**：

| 递进环节 | 对抗内容 | 落地难度 | 推荐交互与避坑要点 |
| :--- | :--- | :--- | :--- |
| **环节 1：课堂整活** | **炼丹 vs 魔药** | 低（★★★★★） | 做成 **MR 彩色透视模式**；药材投炉不用纯刚体物理，改用 **靠近炉口自动磁吸 + 触发器判定** 防止穿模。 |
| **环节 2：魔法对波** | **符咒 + 引雷 vs 咒语** | 中（★★★★☆） | 空中画符 **不做严苛汉字笔画识别**，改判轨迹长度/折角触发发光黄符；配合眼动/头显中心射线锁敌降雷。 |
| **环节 3：空中竞速** | **御剑飞行 vs 飞天扫帚** | 偏高（★★★☆☆） | 规避 VR 自由飞行晕动症：改用 **Spline 固定航线自动推进 + 有限横移避障**，并刻意在视野下沿常驻放大飞剑与速度线。 |

- **提前识别的 4 大真实风险**：
  1. **IP 版权与商单审核**：规避「霍格沃茨」原名与电影咒语，统一泛化为「西方魔法学院」。
  2. **“AI 做游戏”预期管理**：明确表述为「AI 全流程辅助开发（3D 资产 + 交互代码 + 语音特效 + Seedance Space 过场）」，不把 180° 沉浸视频误当成交互游戏。
  3. **WebXR 画面廉价感 vs Unity/PCVR 质感取舍**：纯 WebXR 3～5 天可出原型但光影质感有限；追求写实高还原应选 Unity + PCVR 串流。
  4. **第一视角录屏呈现**：法术、符纸、剑身需适度放大并贴近中下视野，避免第一视角画面发空。

---

### 第 3 轮（10:22–10:37）｜三轮 Grill-Me 交互式决策访谈

1. **第一轮对齐（目标形态 / 技术路线 / 工期 / 版权风格）**：
   - 用户选定「视频成片高光可玩版」「1～2 周」「泛化西方魔法学院 + MR/VR 结合」，并明确提出：**WebXR 建模还原度不够，需要还原度较高的模型**。
2. **第二轮对齐（团队 / 硬件 / 美术底线 / 必露卖点）**：
   - 用户明确：**只有我一个人**、**无手柄仅主机（纯裸手+眼动）**、**写实场景 + 高还原对戏 NPC + 写实道具三项均不能妥协**、**PICO 五大卖点全部露出**。
3. **第三轮对齐（技能背景 / 电脑算力 / 预算）**：
   - 用户明确：**有 Unity/UE 基础**、**有 RTX 3080/4070+ 高配 Windows 电脑**、**已有 Codex / Gemini 等 AI 订阅**，并补充：**如有现成 3D 资产可以购买**。

---

### 第 4 轮（10:39）｜完整 12 天单人落地方案交付与审批

- 产出总方案文档（原 Artifact `taoist_magic_academy_plan.md`），现已归档至：
  [Taoist_Magic_Academy_Plan.md](../../TaoistMagicAcademy/Docs/Taoist_Magic_Academy_Plan.md)
- **核心亮点**：
  - 同一 Unity URP 工程双轨构建（Android 原生 MR APK + Windows PCVR OpenXR 裸手串流）
  - 资产采购铁律（建筑/西式道具/特效/带 ARKit 52 Blendshapes 人形骨架全买现成，仅用 Gemini 三视图 + 混元3D/Tripo 定制中式道教道具）
  - 低成本高还原 NPC 活人感三件套（`uLipSync` 语音口型 + `OnAnimatorIK` 头眼盯人 + ARKit 眨眼/微表情）
  - 4 大防误触稳定裸手姿势 + 单人实拍键盘防翻车兜底热键
  - PCVR OBS 4K 60fps 专用阻尼防抖副相机方案
- **11:30:29**：用户正式审批通过该方案。

---

### 第 5 轮（11:30–11:35）｜工程脚手架、8 个核心 C# 脚本与生产文档交付

在核实 Unity `XR Hands`、`Splines` 正式 API 与 URP 资产选型后，原对话一次性产出全部工程代码与生产文档（原存于临时目录 `scratch/TaoistMagicAcademy`，**现已完整迁移至本工作区 `TaoistMagicAcademy/`**）。

---

## 四、已归档全部交付物清单

### 1. 项目文档（`TaoistMagicAcademy/`）
- [README.md](../../TaoistMagicAcademy/README.md) — Unity URP 工程接入、必装 Package、双轨配置与实拍热键速查表
- [Taoist_Magic_Academy_Plan.md](../../TaoistMagicAcademy/Docs/Taoist_Magic_Academy_Plan.md) — 已审批 12 天单人高还原落地方案总纲
- [Asset_And_AI_Production_Guide.md](../../TaoistMagicAcademy/Docs/Asset_And_AI_Production_Guide.md) — Day 1–2 写实 3D 资产精准采购清单、Mixamo 动作表、Gemini 三视图生图 Prompt 与 Seedance Space 180° 片头 Prompt
- [Video_Storyboard_And_Dialogue.md](../../TaoistMagicAcademy/Docs/Video_Storyboard_And_Dialogue.md) — 15 镜完整视频分镜、PICO Space Pro 五大卖点卡点与 7 条 `uLipSync` 逐字对戏台本

### 2. Unity URP 核心 C# 脚本（`TaoistMagicAcademy/Assets/Scripts/`）
- **核心底座**
  - [TaoistHandPoseDetector.cs](../../TaoistMagicAcademy/Assets/Scripts/Core/TaoistHandPoseDetector.cs) — OpenXR 26 关节纯裸手姿势识别 + 键盘热键兜底
  - [SmoothSpectatorCamera.cs](../../TaoistMagicAcademy/Assets/Scripts/Core/SmoothSpectatorCamera.cs) — PCVR OBS 4K 防抖平滑副相机 + 天雷/炸炉震屏
- **NPC 导演控制**
  - [NpcDirectorRig.cs](../../TaoistMagicAcademy/Assets/Scripts/NPC/NpcDirectorRig.cs) — `OnAnimatorIK` 头眼盯人 + 自动随机眨眼 + 情绪 Blendshape + `uLipSync` 对口型
- **第一关：MR 桌面炼丹 vs 西式魔药**
  - [MRAlchemyController.cs](../../TaoistMagicAcademy/Assets/Scripts/Level1_Alchemy/MRAlchemyController.cs) — 药材 18cm 自动磁吸投炉 + 双手催旺三昧真火 + 爆盖成丹联动震炸坩埚
- **第二关：哥特礼堂符咒引雷 vs 西方魔杖**
  - [AirTalismanDrawer.cs](../../TaoistMagicAcademy/Assets/Scripts/Level2_Duel/AirTalismanDrawer.cs) — 剑指空中画符 + 推掌自瞄拦截对波
  - [SkyThunderStrike.cs](../../TaoistMagicAcademy/Assets/Scripts/Level2_Duel/SkyThunderStrike.cs) — 眼动/视线锁敌八卦阵 + 指天聚雷 + 下劈天雷击飞
  - [EnemyDuelCaster.cs](../../TaoistMagicAcademy/Assets/Scripts/Level2_Duel/EnemyDuelCaster.cs) — 对手魔杖发波控制（支持 `G` 键精准卡实拍节奏）
- **第三关：古堡高空御剑 vs 飞天扫帚**
  - [FlyingSwordSplineRig.cs](../../TaoistMagicAcademy/Assets/Scripts/Level3_Flight/FlyingSwordSplineRig.cs) — Unity Splines 40 秒固定航线防晕 + 剑指横移 + 推掌加速超车
