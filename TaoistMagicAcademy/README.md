# TaoistMagicAcademy — Unity URP + PICO Space Pro 工程接入手册（v3 新大纲定稿）

本目录包含「东方道士在西方魔法学院当交换生」**v3 新大纲完整落地方案**的全部核心 C# 脚本与生产文档，兼容 **Unity 6 / Unity 2022.3 LTS（URP + 新版 Input System + XR Hands + Splines）**。

---

## 一、目录结构（共 17 个核心脚本 + 6 份文档）

```text
TaoistMagicAcademy/
├── Assets/Scripts/
│   ├── Core/
│   │   ├── ShotTriggerBus.cs                   # v3 三路无声触发总线（裸手 / 蓝牙脚踏 / 超时自动推进）
│   │   ├── TaoistHandPoseDetector.cs           # v3 OpenXR 26 关节裸手识别 + 头显蹲起/侧倾基线检测
│   │   ├── SGradeReportCard.cs                 # v3 跨关卡 3 枚 S 级印章成绩单 + 集齐飞走回归现实
│   │   ├── PoseRecorder.cs                     # 真机动作数据录制 + PiP 音画同步白闪场记板
│   │   ├── PoseReplayer.cs                     # 离线 4K 重渲染回放器（配合 Unity Recorder）
│   │   └── SmoothSpectatorCamera.cs            # 实拍预览与备选录屏防抖副相机 + 震屏
│   ├── Intro_Staircase/
│   │   ├── MRBurningLetterPortal.cs            # v3 开场 MR 猫头鹰停手 + 读信 + 信纸自燃溶解传送门
│   │   └── RotatingStaircaseHallController.cs  # v3 旋转楼梯大厅（AI 串门壁画 + 磁吸摆画框 + 蹲起单次对接断梯）
│   ├── NPC/
│   │   ├── MagicPortraitController.cs          # 古典油画框 / 胖夫人 AI 视频控制器（支持串门切片播放）
│   │   └── NpcDirectorRig.cs                   # 教授、学生、马同学与扫帚同学通用 Mixamo 动作 + IK 盯人控制器
│   ├── Level1_Charms/
│   │   └── CharmsClassController.cs            # v3 关卡 1 魔咒课（1 教授 + 3~4 学生，掌心上抬全屋起飞 + 隔空归位 3 物件 + 挥手全归位）
│   ├── Level1_Alchemy/
│   │   └── MRAlchemyController.cs              # [归档保留] v2 旧版 MR 炼丹脚本（v3 已停用）
│   ├── Level2_Duel/
│   │   ├── DefenseDuelController.cs            # v3 关卡 2 黑魔法防御课两轮编排（双掌八卦盾反弹 + 天雷符破盾 + 捡魔杖还教授）
│   │   ├── AirTalismanDrawer.cs                # v3 升级：空中引导画符 + 推掌/捏推自动锁敌（支持锁定教授护盾）
│   │   ├── SkyThunderStrike.cs                 # 眼动/视线锁敌八卦阵 + 额前举剑指下劈引雷
│   │   └── EnemyDuelCaster.cs                  # 马同学 / 对手魔杖施法控制器
│   └── Level3_Flight/
│       └── FlyingSwordSplineRig.cs             # v3 升级：摊平召剑 + 迈步入剑阵起飞 + Spline 蹲起侧倾控飞 + 42cm 磁吸捏合抓飞球
└── Docs/
    ├── Video_Outline_v3_With_PICO_Story.md     # v3 完整视频制作大纲（融合 PICO Story 生产与创作点预算表）
    ├── Taoist_Magic_Academy_Plan_v3.md         # v3 工程落地方案（Unity 交互与防坑细则）
    ├── Outline_Feasibility_Review.md           # 钉钉大纲可行性评审与编导修改建议清单
    ├── Taoist_Magic_Academy_Plan_v2.md         # v2 归档方案（含旧版 MR 炼丹）
    ├── Taoist_Magic_Academy_Plan.md            # v1 归档方案
    ├── Asset_And_AI_Production_Guide.md        # 3D 资产采购、AI 视频与 4 步幕后录屏指南
    └── Video_Storyboard_And_Dialogue.md        # 历史分镜与台本参考
```

---

## 二、必装 Unity Package 清单

在 Unity 6 URP 项目（如 `TaoistXR_Project`）中确认安装以下包：

1. **Input System** (`com.unity.inputsystem`)
2. **XR Plugin Management** (`com.unity.xr.management`)
3. **OpenXR Plugin** (`com.unity.xr.openxr`)
4. **XR Hands** (`com.unity.xr.hands`)
5. **Splines** (`com.unity.splines`) —— 关卡 3 御剑轨道依赖
6. **Unity Recorder** (`com.unity.recorder`) —— 配合 `PoseReplayer` 导出 4K 60fps 大片素材
7. **PICO Unity SDK 6.3.2**（本地路径 `E:/PICO SPACE/SDK/PICO-Unity-SDK-6.3.2-20261202/XR`，用于开场 MR 彩色透视）

---

## 三、v3 实拍兜底热键速查表（`ShotTriggerBus` 面板可改）

| 默认键值 | 对应 `ShotAction` | 适用环节与作用 |
| :--- | :--- | :--- |
| `F9` | `ToggleRecording` | 开始 / 停止真机动作录制（含 PiP 同步白闪打点） |
| `1` (`Digit1`) | `OpenPortalLetter` | 开场 MR 推进（猫头鹰落手 → 烧信传送门 → 跨门） |
| `2` (`Digit2`) | `SquatStairAlign` | 旋转楼梯大厅：蹲起对接前方断梯 |
| `4` (`Digit4`) | `PalmLiftRise` | 关卡 1 魔咒课：“起！”全屋物品与教授尖帽起飞 |
| `5` (`Digit5`) | `PalmDownSettle` | 关卡 1 魔咒课：“收！”剩余悬浮物品一键归位 |
| `6` (`Digit6`) | `BaguaReflectShield` | 关卡 2 防御课第 1 轮：双掌展开八卦盾反弹缴械咒 |
| `F` / `G` | `ForceSpawnTalisman` / `EnemyCastSpell` | 关卡 2：凝结天雷符 / 马同学魔杖发波 |
| `Space` | `PalmPush` | 通用推掌：拍出天雷符 / 关卡 3 御剑剑气加速 |
| `3` (`Digit3`) | `ThunderSlash` | 关卡 2：直接降下天雷轰击 |
| `7` (`Digit7`) | `SummonFlyingSword` | 关卡 3 飞行课：双手摊平召唤本命飞剑 |
| `8` (`Digit8`) | `GrabGoldenSnitch` | 关卡 3 飞行课：兜底直接磁吸捕获金色飞球 |
| `9` (`Digit9`) | `AwardSStamp` | 调试 / 兜底手动盖下当前关卡 S 级印章 |
| `B` / `R` | `FlightBoost` / `ResetLevel` | 关卡 3 剑气加速 / 重置当前关卡 |
