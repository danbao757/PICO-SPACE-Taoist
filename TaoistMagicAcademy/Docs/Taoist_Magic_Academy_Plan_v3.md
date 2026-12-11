# 「东方道士在西方魔法学院当交换生」开发方案 v3（PICO Story + Unity 双引擎混合版）

> [!IMPORTANT]
> **v3 开发方案核心定位**
> - **双引擎分工**：**PICO Story Studio（Seedance Space 2.5，180° 3D 沉浸视频）** 接管全部大场面穿越、宏大 180° 远景、动态串门油画/胖夫人与各关电影级定场过场；**Unity 6 URP（`TaoistXR_Project`）** 专注 6DoF 纯裸手 + 眼动 + 头部姿态的实时交互高潮。
> - **内容定版**：保留「开场穿越 + 旋转楼梯大厅教学 + 三节递进魔法课（集齐 3 枚 S 级印章）」，**取消炼丹**，关卡 1 定为 **魔咒课（1 位古典胡须尖帽教授 + 3～4 名学生）**，关卡 2 为 **黑魔法防御课两轮对决（与关卡 1 复用哥特礼堂壳体）**，关卡 3 为 **室外飞行课御剑夺金色飞球**。
> - **算力与点数策略**：PICO Story Studio 采用 **「1080P（425点/5s）抽卡挑片 → 仅终稿走 4K（65点）/ 8K（260点）视频超分」** 策略（严禁 995 点 4K 盲抽），推荐预算 **35,000～40,000 创作点**；Unity 端继续走 **PCVR 实时裸手采样 + 离线 4K 60fps 重渲染**。
> - **配套文档**：完整视频分镜与口播大纲见 [Video_Outline_v3_With_PICO_Story.md](./Video_Outline_v3_With_PICO_Story.md)，钉钉原大纲评审见 [Outline_Feasibility_Review.md](./Outline_Feasibility_Review.md)。

---

## 一、当前开发基线盘点（整合前期工作，零重复劳动）

以下基建与资产在前期开发（对话 `3623681c` 与当前工作区）已全部就绪，v3 直接继承：

| 类别 | 已完成内容 | 当前状态 |
| :--- | :--- | :--- |
| **引擎与 SDK** | 国际版 **Unity `6000.7.0f1 LTS`**（含 Android 模块）+ 工程 `E:\PICO SPACE\TaoistXR_Project` + **PICO Unity SDK 6.3.2**（已修复 Unity 6.7 `GetInstanceID()` 编译报错）+ 阿里云 Gradle 国内镜像 | ✅ 已就绪 |
| **V1 硬件验证** | **PICO 互联 + SteamVR OpenXR + PICO Space Pro 双手 26 关节裸手追踪**实测通过（`左手=True，右手=True`，0 报错） | ✅ 已通关 |
| **V2/V3 透视验证** | Android 打包安装链路已跑通；`Mobile_RPAsset` 已关 HDR；[V2PassthroughEnabler.cs](../../TaoistXR_Project/Assets/Scripts/V2PassthroughEnabler.cs) 已升级 | ⏳ 仅剩 `Ctrl+S` 保存后重打 1 次 APK 确认透视与录屏 |
| **已入库免费 CC0 资产（12 套）** | `TaoistXR_Project/Assets/Art/` 下已自动下载 Poly Haven 免费商用资产：<br>• **5 套古典欧式画框**（`fancy_picture_frame_01/02`、`hanging_picture_frame_02/03`、`standing_picture_frame_02`）→ 直接用于**旋转楼梯串门壁画、胖夫人与教学画框**<br>• **5 套哥特吊灯/烛台/高脚杯/提灯** → 直接用于**魔咒课 & 防御课教室陈设**<br>• **2 张 4K 天空球**（`qwantani_dusk_2_puresky_4k.hdr`、`belfast_sunset_puresky_4k.hdr`）→ 直接用于**关卡 3 室外飞行课** | ✅ 已入库（装 `glTFast` 后立即可拖入场景） |
| **v3 核心 C# 脚本** | 17 个 v3 脚本已编写并通过 UTF-8 语法结构校验（存放在 `TaoistMagicAcademy/Assets/Scripts/`） | ⏳ 待同步至 `TaoistXR_Project` 并补装 3 个 Package |

---

## 二、核心技术架构：「PICO Story Studio + Unity 6 URP」双引擎混合管线

```mermaid
flowchart LR
    subgraph PICOStory["轨道 1：PICO Story Studio (story.picoxr.com · Seedance Space 2.5)"]
        PS1["1080P/5s 抽卡选片\n(425 点/单元 · 约 70 次)"]
        PS2["终稿视频超分\n主画面 8K(260点) / 画框 4K(65点)"]
        PS3["产出 S1~S7 沉浸镜头\n开场空间幻化 · 楼梯远景\n角色卡串门壁画 · 定场过场 · 回归现实"]
        PS1 --> PS2 --> PS3
    end

    subgraph UnityXR["轨道 2：Unity 6 URP (TaoistXR_Project · 纯裸手+眼动+6DoF)"]
        U1["场景 0：旋转楼梯大厅\n画框磁吸 · 蹲起对接断梯"]
        U2["关卡 1 & 2 复用哥特大礼堂\n魔咒课隔空御物 · 防御课八卦盾与天雷"]
        U3["关卡 3：室外古堡高空\nSpline 蹲起/侧倾御剑 · 42cm 磁吸抓飞球"]
        U4["PoseRecorder 采样 + Unity Recorder\n导出 4K 60fps 影视级互动画面"]
        U1 --> U4
        U2 --> U4
        U3 --> U4
    end

    subgraph Output["成片合成（剪辑 + 右下角真人道袍 PiP 同步对齐）"]
        OUT["PICO Story 8K 沉浸穿越/定场\n+ Unity 4K 实机裸手交互高潮\n+ Story Studio 画布幕后录屏"]
    end

    PS3 -->|"模式 A：导出 MP4 进 Unity 画框/穹顶\n模式 B：头显 Story App 录屏剪辑衔接"| Output
    U4 --> Output
```

### 1. 轨道 1：PICO Story Studio 生产规范与两种对接模式
- **访问入口**：Web 端直接打开 `https://story.picoxr.com/studio/conversation?is_from_pico=1`（无 PC 安装包），头显端通过 PICO Store 安装 **`Story`**（`v1.0.3`）实时预览立体效果。
- **省点数铁律（节省 50%+ 预算）**：
  - `1080P/5s（425点）+ 4K 超分（65点）= 490 点`（比直出 4K 的 `995 点` 便宜一半）；
  - `1080P/5s（425点）+ 8K 超分（260点）= 685 点`（比直出 4K 还便宜 310 点且清晰度翻倍）。
- **与 Unity 衔接的两种模式（拿到点数后 5 分钟实测确认）**：
  - **模式 A（若 Web 端支持下载本地 `.mp4`）**：
    - `S3` 角色卡串门壁画/胖夫人直接导入 `Assets/Art/Portrait_Video/`，挂在已下好的 5 个 Poly Haven 画框 `MagicPortraitController` 上播放；
    - `S2` 旋转楼梯中庭远景 & `S6` 室外古堡云海可直接作为 Unity `Stereo180Dome` 立体视频穹顶，大幅削减大场景 3D 建模。
  - **模式 B（若仅支持在头显 `Story` App 内观看、不可导出原片）**：
    - `S1/S2/S4/S5/S6/S7` 在 PICO Space Pro 的 `Story` App 内播放并用头显系统录屏输出，作为各幕的 180° 沉浸穿越/定场镜头与 Unity 4K 交互段剪辑拼接；
    - `S3` 墙面壁画用头显录屏裁切或 2D AI 视频导入 Unity 画框。

### 2. 轨道 2：Unity 6 URP 实时交互与离线 4K 重渲染链路
- **运行平台（零 SteamVR 升级版）**：全部 4 个交互关卡（场景 0 + 关卡 1/2/3）直接打包为 **PICO Space Pro 原生 Android 一体机 APK**（基于 OpenXR `Hand Tracking Subsystem` 纯裸手 26 关节，彻底摆脱 SteamVR 串流延迟与手柄干扰）；一体机端自动关闭 `SmoothSpectatorCamera` 省 GPU，并通过 `TaoistVRHandHUD` 内置的裸手直戳面板完成切关、动作兜底与 **`录制动作` / `● 停止录制`** 采数；实拍完后将 `/sdcard/Android/data/<package>/files/Recordings/*.json` 拉回电脑端 Unity Editor 离线 4K 60fps 重渲染（操作细则见 [Unity_Scene_Builder_Guide.md](./Unity_Scene_Builder_Guide.md)）。
- **三路无声触发兜底（`ShotTriggerBus.cs`）**：每个招式同时支持 `裸手/头部动作` → `VR 内裸手直戳面板 / 蓝牙脚踏 / 调试键盘（Digit1~9 / Space / F / G / B / R）` → `超时自动推进`，确保单人穿窄袖道袍实拍绝不卡机。
- **4K 大片出片法（`PoseRecorder.cs` + `PoseReplayer.cs` + `Unity Recorder`）**：一体机实拍时架一台固定相机拍真人动作（后期做右下角 PiP），裸手戳 **`录制动作`**（或 PC 端按 `F9`）触发同步白闪合掌打点，记录头手位姿与事件 JSON；事后拉回电脑端 Unity Editor 开满体积雾与抗锯齿，由 `PoseReplayer` + `SmoothSpectatorCamera` + `Unity Recorder` 离线导出 4K 60fps MP4（回放期间 `TaoistVRHandHUD` 自动隐身）。

---

## 三、分模块开发设计（场景、脚本、交互与防坑细则）

### 模块 0：序幕穿越 + 旋转楼梯大厅（`Intro_Staircase/`）
- **视觉分工**：
  - 开场现实变魔法光圈传送门优先走 **PICO Story 空间扫描幻化 / `S1` 180° 3D 镜头**（若同时测通 V2/V3 彩色透视，可叠加 `MRBurningLetterPortal.cs` 实录猫头鹰停手读信）；
  - 旋转楼梯宏伟中庭远景用 PICO Story `S2`，Unity 仅搭近处 1 段站立平台 + 1 段可平移对接的断梯 + 5 个 Poly Haven 古典画框。
- **核心脚本与交互**：
  - `RotatingStaircaseHallController.cs` + `MagicPortraitController.cs`
  - **串门壁画 & 胖夫人**：5 个 Poly Haven 画框挂载 `VideoPlayer`，通过错开 `0.45s` 切换视频切片实现画中人物左右“串门”。
  - **动作教学**：拇指食指捏合（`< 3.2cm`）捡起地板物件 → 保持捏合拖动倾斜画框至发光虚影位（`<= 28cm` **自动磁吸对齐**，防松手弹飞）→ **蹲起一次**（头显高度 `< -0.22m` 再起身，触发 `SquatStairAlign`）平稳对接前方断梯（**绝不旋转玩家脚下平台防晕**）→ 弹出 `SGradeReportCard` 解锁 3 枚 S 章任务。

### 模块 1：关卡 1 魔咒课（`Level1_Charms/`，取消炼丹）
- **场景与角色（极省工期方案）**：
  - 与关卡 2 **共用同一套哥特大礼堂/教室 3D 建筑壳体**，本关开启暖金色烛光、摆放课桌书架及已下载的 Poly Haven 吊灯/烛台/高脚杯。
  - **1 位教授**：选用**大胡子 + 眼镜 + 标志性巫师尖帽**古典模型（胡须与帽檐天然遮挡 3D 面部僵硬感），接入 4 段 Mixamo 动作（`示范` / `AngryHatLost` / `ApproveAndStamp`）。
  - **3～4 名学生**：1 套长袍人形换 2～3 套发色/材质，摆在中景左右两侧，接入 3 段 Mixamo 动作（`持杖念咒` / `ShockedLookUp` / `ClapCheer`）。
- **核心脚本与交互（`CharmsClassController.cs`）**：
  1. 旁观同学挥杖羽毛仅微颤 → 主角**掌心朝上快速上抬**（`PalmLiftRise`，实拍时嘴上同步喊“起！”，不接头显离线 ASR 防延迟）→ 全屋物品与**教授巫师帽**切入**程序化平稳漂浮+微自转**（**禁止满屋刚体互撞穿模**）。
  2. **眼动/视线锁物 + 捏合隔空御物**：只需亲手把 **3 件标志物**（飞书、课桌、**把巫师帽扣回教授头上**）拖入发光轮廓磁吸归位。
  3. **一键收尾**：3 件归位后（或单手下压触发 `PalmDownSettle` “收！”），其余悬浮杂物“唰”一下整齐归位 → 教授点头 → `SGradeReportCard.AwardStamp(0)` 盖第 1 枚 S 章。

### 模块 2：关卡 2 黑魔法防御课（`Level2_Duel/`）
- **场景复用**：直接复制关卡 1 的哥特教室场景，切换为**冷蓝暗调灯光 + 体积雾**，隐藏普通课桌、摆上决斗长台即可（省 2 天搭景）。
- **核心脚本与两轮编排（`DefenseDuelController.cs` + `AirTalismanDrawer.cs` + `EnemyDuelCaster.cs` + `SkyThunderStrike.cs`）**：
  - **第 1 轮（防守 vs 金发傲娇同学）**：对手挥杖发出缴械咒（`EnemyDuelCaster`）→ 主角**双手胸前掌心向外画弧**（宽容展开距离判定 `BaguaReflectShield`）→ 身前展开立体旋转金光八卦盾，直接将飞弹 `ReflectBackToSender()` 反弹击倒对手。
  - **第 2 轮（进攻 vs 教授）**：教授上场开启护盾 + 空中显现半透明发光符箓引导轨 → 主角剑指沿大致轨迹虚空画符凝结天雷符 → **捏合松手前推或推掌**放出**自带锁敌**的天雷符（防高速甩手扔偏）→ 紫白雷光劈碎护盾、震飞教授魔杖落地。
  - **还魔杖盖章**：裸手捏合捡起地上魔杖递至教授手边（`45cm` 宽容触发区自动交接）→ 教授点头 → `SGradeReportCard.AwardStamp(1)` 盖第 2 枚 S 章。

### 模块 3：关卡 3 室外飞行课 + 夺金色飞球（`Level3_Flight/`）
- **场景组合**：启用已入库的 Poly Haven 4K 落日云海天空球（`belfast_sunset_puresky_4k.hdr`）+ 少量哥特塔楼阵列（室外大场面起飞与全景由 PICO Story `S6` 托底）。
- **核心脚本与防晕/防摔机制（`FlyingSwordSplineRig.cs`）**：
  1. **双手向两侧摊平**（双掌间距 `>= 0.92m` 触发 `SummonFlyingSword`）→ 玄铁古剑破空悬停在脚下发光剑阵。
  2. **迈步安全升空**：玩家**向前迈一步踏入剑阵**即升空（**严禁戴头显带光纤线室内起跳**）。
  3. **防眩晕航线控制**：Unity `Splines` 40 秒固定主航线自动推进（相机始终保持水平防晕，仅倾斜脚下飞剑视觉 `±15°`）；自动读取 `HeadHeightDelta` 实现**蹲起起伏微调高度**、读取 `HeadLateralLean` 实现**身体左右倾压弯**，推掌爆发青金剑气音爆超车旁边骑扫帚的同学。
  4. **橡皮筋领飞 + 42cm 磁吸抓飞球**：金色飞球沿航线前方蛇形领飞，航程 65% 后动态拉近至触手可及距离；伸手进入 **42cm 磁吸半径**并捏合即稳稳抓入掌心 → `SGradeReportCard.AwardStamp(2)` 盖第 3 枚 S 章 → 自动触发下课铃与成绩单化光飞走（衔接到 PICO Story `S7` 回归现实）。

---

## 四、资产采购与 AI 生产总清单（绕开受限的国际版 Unity Asset Store）

鉴于国际版 Unity Asset Store 触发区域限制，v3 全部资产走 **「PICO Story Studio + 已下 Poly Haven CC0 + Fab/Sketchfab 免费 `.glb`/`.fbx` + Tripo/混元 3D + Mixamo」** 零阻力管线：

| 资产类别 | 具体需求 | 获取渠道与处理方式 | Unity 目标目录 |
| :--- | :--- | :--- | :--- |
| **180° 沉浸镜头 & 串门壁画** | `S1～S7` 共 11～13 条成片（约 80s） | **PICO Story Studio**（`1080P` 抽卡 + 终稿 `4K/8K` 超分，预算 `3.5万～4万点`） | `Assets/Art/Portrait_Video/`（或独立剪辑素材库） |
| **天空球 & 古典画框/烛台** | 2 张 4K 天空球 + 5 画框 + 5 哥特灯具 | **✅ 已下载完成**（Poly Haven CC0） | `Assets/Art/HDRI/` & `Props_Western/PolyHaven_CC0/` |
| **核心建筑（3 个轻量化模块）** | ① 哥特大礼堂/教室（关卡 1/2 复用）；② 单段旋转石梯；③ 古堡尖顶塔楼（关卡 3 阵列） | **Fab.com**（`View: Products` → `More filters > Price: Free` + `GLTF/FBX`）或 **Sketchfab**（`Downloadable + CC0/CC BY`） | `Assets/Art/Environments/` |
| **角色与动作（3 套素体）** | ① 古典大胡子尖帽教授；② 长袍学生（换材质出 3～4 人 + 马同学/扫帚同学） | Fab/Sketchfab 找现成巫师长袍人形 → 传 **Mixamo** 一键自动绑骨并下载动作（念咒、惊恐、鼓掌、生气、施法、击退、骑乘） | `Assets/Art/Characters/` |
| **专属中式 & 魔法特写道具** | 玄铁本命飞剑、黄符贴图、立体八卦盾贴图、魔杖、扫帚、金色飞球、羽毛、猫头鹰、羊皮纸成绩单 | **Gemini 出三视图 → Tripo / 混元 3D** 生成 `.glb`（或 Fab 免费道具） | `Assets/Art/Props_Taoist_AI/` & `Props_Western/` |
| **法术特效 & 音效** | 紫白雷电、金色符光拖尾、八卦旋转光效、剑气速度线、盖章/雷鸣/下课铃音效 | Unity URP 粒子 + LineRenderer + Bloom 程序化编写（零费用且最贴合代码控制）；免版权影视音效库 | `Assets/Art/VFX/` & `Assets/Audio/` |

---

## 五、Unity 工程接入与必装 Package（立即执行清单）

在现有工程 `E:\PICO SPACE\TaoistXR_Project` 中完成以下 3 项配置即可全面进入搭景：

1. **在 `Package Manager` 补装 3 个官方包**：
   - **`glTFast`**（`com.unity.cloud.gltfast`）—— 装完立刻可加载已下好的 10 套 Poly Haven `.gltf` 道具及后续所有 Fab/AI `.glb` 模型
   - **`Splines`**（`com.unity.splines`）—— 关卡 3 御剑轨道依赖
   - **`Unity Recorder`**（`com.unity.recorder`）—— 配合 `PoseReplayer` 离线导出 4K 60fps 素材
2. **同步脚本**：将 `E:\PICO SPACE\TaoistMagicAcademy\Assets\Scripts\` 下全部 17 个 v3 脚本同步进 `E:\PICO SPACE\TaoistXR_Project\Assets\Scripts\`（确认 0 编译报错）。
3. **建立 4 个 Unity 场景文件**（`Assets/Scenes/`）：
   - `Scene0_StaircaseHall.unity`（挂 `ShotTriggerBus`、`TaoistHandPoseDetector`、`RotatingStaircaseHallController`、`SGradeReportCard`、`PoseRecorder`）
   - `Scene1_CharmsClass.unity`（挂 `CharmsClassController` + 1 教授 + 3～4 学生 + 3 件 `IconicRestoreItem`）
   - `Scene2_DefenseDuel.unity`（复制 Scene1 换冷光撤桌，挂 `DefenseDuelController`、`AirTalismanDrawer`、`EnemyDuelCaster`、`SkyThunderStrike`）
   - `Scene3_FlyingClass.unity`（挂 `FlyingSwordSplineRig` + `SplineContainer` 航线 + 金色飞球 + 扫帚同学）
   - *（可选）`Scene0_IntroMR.unity`：仅在需要实拍 Android MR 烧信门洞时启用 `MRBurningLetterPortal` + `V2PassthroughEnabler`*

---

## 六、11 天开发与出片排期（从当前进度直接续跑）

| 天数 | 阶段目标 | 当日硬交付标准 | 止损 / 保底退路 |
| :--- | :--- | :--- | :--- |
| **Day 1（今天）** | **基建收尾 + 启动 PICO Story** | ① `Ctrl+S` 重打验证 V2/V3 透视；② 装齐 `glTFast`/`Splines`/`Unity Recorder` 并同步 v3 脚本 0 报错；③ 申请 PICO Story **3.5～4 万创作点**并实测是否支持导出本地 MP4 | 若 V2/V3 透视不理想，开场 100% 走 PICO Story 空间幻化，零阻塞 |
| **Day 2–3** | **双线拉齐素材（PICO Story + 3D 资产）** | ① PICO Story Studio 跑完 `S1～S7` 全部 `1080P` 抽卡选片，并把终稿拉完 `4K/8K` 超分；② Fab/Sketchfab 下完哥特大礼堂/塔楼，Mixamo 导出教授与学生动作，Tripo 出飞剑/魔杖/扫帚/飞球 `.glb` | 某模型修贴图超 2 小时直接换包；大场面不足处优先用 PICO Story 过场补足 |
| **Day 4–5** | **关卡 1（魔咒课）+ 关卡 2（防御课）** | 搭完 1 套哥特礼堂壳体，完成暖光魔咒课（全屋起飞 + 隔空扣教授帽 + 收尾盖章）与冷光防御课（八卦盾反弹 + 画符天雷破盾 + 还魔杖盖章）真机实测跑通 | 教授面部若略显生硬，压暗环境辅光并利用胡须帽檐+中景构图 |
| **Day 6–7** | **关卡 3（室外飞行课）+ 场景 0（旋转楼梯）** | ① 室外古堡 Spline 航线 + 蹲起/侧倾御剑 + 42cm 磁吸抓飞球跑通；② 旋转楼梯大厅接入 5 个 Poly Haven 画框串门视频 + 磁吸摆画框 + 蹲起断梯对接 | 若旋转楼梯工期偏紧，优先保住壁画串门 + 摆画框 + 断梯对接三拍核心动作 |
| **Day 8** | **穿道袍彩排 + 正式真机动作采集** | 穿窄袖/束袖道袍彩排清零手势误触；架固定三脚架拍真人动作（PiP），用 `PoseRecorder` 采齐 4 个场景的真实动作 JSON（含合掌白闪同步帧） | 高速动作偶发丢帧直接用脚踏/键盘热键（`Digit1~9`）无缝补发 |
| **Day 9** | **离线 4K 批量重渲染 + 补拍缓冲** | Unity Editor 挂载 `PoseReplayer` 开满体积雾，用 `Unity Recorder` 导出全部高光交互段 4K 60fps MP4；补录 PICO Story Studio 节点画布幕后操作画面 | — |
| **Day 10–11** | **成片粗剪配乐 + 合规核验送审** | 拼装全片（PICO Story 8K 穿越/定场 + Unity 4K 交互 + 右下角 PiP 同步 + 创作思路揭秘 + 音效配乐）；核对版权词、PICO 官方卖点参数与离线渲染角标后送审 | — |
