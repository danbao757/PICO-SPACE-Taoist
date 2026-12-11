# Unity 6 一键生成 v3 四大可玩场景使用与换模指南

> **适用工程**：`E:\PICO SPACE\TaoistXR_Project`（Unity `6000.7.0f1` URP）  
> **生成器脚本**：[TaoistV3SceneBuilder.cs](file:///E:/PICO%20SPACE/TaoistXR_Project/Assets/Editor/TaoistV3SceneBuilder.cs)

---

## 一、一键生成全部 4 个 v3 可玩场景

1. 用 **Unity `6000.7.0f1`** 打开工程 `E:\PICO SPACE\TaoistXR_Project`（首次打开时等待 `glTFast` 自动完成 `Assets/Art/Props_Western/PolyHaven_CC0/` 下 10 套 `.gltf` 道具的重新导入，约 10–30 秒）。
2. 在 Unity 顶部菜单栏点击：
   - **`TaoistMagicAcademy` → `一键生成全部 4 个 v3 可玩场景`**
   - 如需单独重建某个场景，也可选择菜单中的单独入口：
     - `生成 Scene 0：旋转楼梯大厅 (Scene0_StaircaseHall)`
     - `生成 Scene 1：魔咒课 (Scene1_CharmsClass)`
     - `生成 Scene 2：黑魔法防御课 (Scene2_DefenseDuel)`
     - `生成 Scene 3：室外飞行课 (Scene3_FlyingClass)`
3. 生成器会自动完成以下全部工作（零手动拖拽连线）：
   - 在 `Assets/Scenes/` 下生成 4 个完整场景并自动注册至 `Build Settings`（`EditorBuildSettings`）：
     1. `Assets/Scenes/Scene0_StaircaseHall.unity`
     2. `Assets/Scenes/Scene1_CharmsClass.unity`
     3. `Assets/Scenes/Scene2_DefenseDuel.unity`
     4. `Assets/Scenes/Scene3_FlyingClass.unity`
   - 在 `Assets/Prefabs/` 下自动生成第 2 关所需 4 个投射物/特效 Prefab：
     - `TalismanProjectile.prefab`、`WesternSpellProjectile.prefab`、`ThunderBreakVfx.prefab`、`SkyThunderBolt.prefab`
   - 在 `Assets/Art/GeneratedMaterials/` 下自动生成全套 URP Lit / Transparent / Particle / Skybox 材质（包含 `qwantani_dusk_2_puresky_4k.hdr` 与 `belfast_sunset_puresky_4k.hdr` 天空球）。
   - 自动实例化已下载的 Poly Haven CC0 `.gltf` 画框、哥特吊灯、烛台、高脚杯与提灯（若某模型尚未导入为 Prefab，会自动降级生成白盒占位并保留层级，待重导入后再次运行菜单即可刷新为真模型）。
   - 自动完整连线全部 17 个脚本中的 `[SerializeField]` 引用，包含 `XR Origin (VR)`、`Main Camera`（已配 `TrackedPoseDriver`）、`SmoothSpectatorCamera`、`ShotTriggerBus`、`TaoistHandPoseDetector`、`TaoistVRHandHUD`（26 关节裸手可视化 + 准星 + 裸手直戳面板）、`SGradeReportCard`（含 3 枚 S 章）、`PoseRecorder` 与 `PoseReplayer`。

---

## 二、VR 内纯裸手可视化 & 裸手直戳浮动控制面板（`TaoistVRHandHUD`）

全部 4 个场景已自动挂载并连线 [TaoistVRHandHUD.cs](file:///E:/PICO%20SPACE/TaoistXR_Project/Assets/Scripts/TaoistMagicAcademy/Core/TaoistVRHandHUD.cs)，**戴上 PICO Space Pro 进入任意场景即可全程免手柄、免键鼠操作**：

- **26 关节发光裸手可视化**：左手显示翠绿关节球、右手显示青蓝关节球；**拇指食指捏合**时指尖切换为金白高亮放大，**右手竖剑指**时食指与中指亮起青金色，实时反馈手势识别是否命中。
- **中央视线准星**：眼前 2 米处显示轻微半透明光环（捏合时变金），方便魔咒课隔空锁物与防御课天雷锁敌。
- **裸手直戳浮动控制面板**（零 `EventSystem` 依赖，直接用左右食指尖触碰即可触发，带悬停高亮、按压下沉与轻脆提示音）：
  - 悬浮在左前方一臂可及处，随转身/御剑缓慢惰性跟随；
  - **第一排（4 大场景一键切换）**：`楼梯大厅` / `魔咒课` / `防御课` / `飞行课`；
  - **第二排（当前场景专属快捷触发）**：自动按当前场景显示 `对接断梯`、`起!全屋飞`/`收!全归位`、`对手发咒`/`八卦盾`/`天雷破盾`、`召飞剑`/`起飞/加速`/`抓飞球`；
  - **第三排（实用工具）**：`重置本关`、`盖S章`、`录制动作` / `● 停止录制`（一体机免键盘直接启停 `PoseRecorder` 动作录制）、`隐藏面板`（折叠为左下角微光小圆球，再戳圆球即可重新展开，正式录屏零遮挡）；
  - **顶部实时状态栏**：显示当前关卡操作指引 + 左/右手追踪/捏合/剑指状态与头显蹲起高度差（自动探测 Android / PICO OS / Windows 中文字体，一体机中文清晰显示）；
  - **离线 4K 重渲染自动隐身**：默认开启 `hideDuringReplay = true`，使用 `PoseReplayer` 导出 4K 画面时会自动隐藏全部调试手球、准星与面板。

---

## 三、逐场景裸手交互 & 键鼠/脚踏兜底测试速查

所有 4 个场景均内置 `ShotTriggerBus`（Unity 6 新版 Input System），**无需佩戴头显也可直接在 Unity Editor 点 Play 用键盘跑通完整流程**；佩戴 PICO Space Pro（PICO 互联 + SteamVR OpenXR）时直接用纯裸手与头部姿态触发，键盘/蓝牙脚踏随时可作为零卡机补发兜底。

### 通用热键（4 个场景通用）

| 按键 | 对应 `ShotAction` | 作用 |
| :--- | :--- | :--- |
| `R` | `ResetLevel` | 重置当前关卡状态（魔咒课/防御课/飞行课） |
| `9` (`Digit9`) | `AwardSStamp` | 手动弹出成绩单并盖下下一枚 S 级印章（集齐 3 枚自动触发化光飞走） |
| `F9` | `ToggleRecording` | 开始 / 停止 `PoseRecorder` 动作录制（开拍瞬间全屏白闪同步 PiP） |

### 1. Scene 0：`Scene0_StaircaseHall.unity`（旋转楼梯大厅）
- **场景看点**：黄昏天空球、防眩晕固定站立石台、可平移对接的断梯、5 个古典画框（`FrameA_Portrait`、`FrameB_Portrait`、`FatLady_Portrait` 已挂 `MagicPortraitController` + `VideoPlayer` 每 9 秒自动触发串门反应）。
- **测试流程**：
  1. **捏合捡物**：右手或左手拇指与食指捏合（`< 3.2cm`）触碰左侧石墩上的 `TutorialFloorProp` 捡起。
  2. **磁吸摆画框**：捏合右侧倾斜的 `TiltPaintingFrame`，拖向半透明青金虚影 `PaintingGhostGuide`（进入 `28cm` 自动磁吸摆正，胖夫人画框触发惊叹反应）。
  3. **蹲起对接断梯**：原地做一次**下蹲后起身**（`HeadHeightDelta <= -0.22m` 再回升至 `-0.09m`）——或直接按键盘 **`2` (`Digit2`)** 触发 `SquatStairAlign`：前方 `MovableStairBridge` 平稳旋转平移至 `StairDockedPose`，教室门发光引导点亮，并弹出 `SGradeReportCard` 展示今日三枚 S 章任务。

### 2. Scene 1：`Scene1_CharmsClass.unity`（魔咒课）
- **场景看点**：暖金色烛光哥特教室 + Poly Haven 吊灯/烛台/高脚杯 + 1 位胡须眼镜尖帽教授 + 4 名长袍学生 + 抖动演示羽毛 + 3 件代表归位物（飞书、课桌、教授巫师帽）+ 8 件随动悬浮杂物。
- **测试流程**：
  1. 开局可见桌上的 `DemoFeather` 随同学念咒轻微颤动。
  2. **“起！”全屋失重漂浮**：右手掌心朝上快速上抬——或按 **`4` (`Digit4`)** 触发 `PalmLiftRise`：全屋 3 件标志物（含教授头顶巫师帽）与 8 件杂物平滑漂浮微自转，同时显现 3 处金色发光归位虚影（教授头顶出现帽子虚影）。
  3. **视线/眼动锁物 + 隔空御物**：目光看向任意漂浮的标志物（`飞书` / `课桌` / `教授巫师帽`），捏合手势触发金色 `TelekinesisBeam` 光束牵引，拖进对应发光虚影自动磁吸归位。
  4. **“收！”一键收尾盖章**：3 件全部归位后自动触发，或右手掌心朝下快速下压 / 按 **`5` (`Digit5`)** 触发 `PalmDownSettle`：其余杂物“唰”地整齐落回原位，教授点头，自动弹出成绩单盖下**第 1 枚 S 级印章**。

### 3. Scene 2：`Scene2_DefenseDuel.unity`（黑魔法防御课）
- **场景看点**：复用哥特大礼堂切换为冷蓝暗调 + 决斗长台；金发傲娇同学 + 防御课教授；立体旋转金色八卦盾 + 空中画符引导轨 + 五雷正法天雷特效。
- **测试流程**：
  1. **第 1 轮（防守反弹）**：按 **`G`**（`EnemyCastSpell`）让金发同学挥杖发射翠绿魔咒光弹；主角双手胸前掌心向外画弧展开——或按 **`6` (`Digit6`)** 触发 `BaguaReflectShield`：身前展开旋转 3D 金色八卦盾，拦截并将魔咒光弹反弹击退对手，自动切入第 2 轮（教授开启蓝色护盾 + 空中显示金色画符引导轨 `TalismanGuideOverlay`）。
  2. **第 2 轮（画符天雷破盾）**：
     - **裸手**：右手竖起剑指（食指+中指伸直，无名指+小指弯曲）在空中划动凝结天雷符，再通过**推掌**或**捏合松手**向前射出自动锁敌天雷符劈碎教授护盾；
     - **键盘兜底**：按 **`F`**（`ForceSpawnTalisman`）凝符 → 按 **`Space`**（`PalmPush`）发射锁敌天雷符击碎护盾；或直接按 **`3` (`Digit3`)**（`ThunderSlash`）直接触发天雷破盾并震落教授魔杖！
  3. **还魔杖盖章**：魔杖弧线飞落至前方 `WandDropLandingSpot`，裸手捏合捡起递到教授手边 `ProfessorHandReceiveTarget`（`45cm` 宽容区自动交接），教授点头盖下**第 2 枚 S 级印章**（键盘测试可直接按 **`9`** 预览印章）。

### 4. Scene 3：`Scene3_FlyingClass.unity`（室外飞行课）
- **场景看点**：`belfast_sunset_puresky_4k.hdr` 4K 落日云海 + 哥特城堡塔楼阵列 + 40 秒防眩晕 `Spline` 空中航线 + 并行竞速扫帚同学 + 橡皮筋领飞金色飞球。
- **测试流程**：
  1. **双手摊平召剑**：双手在胸前向两侧摊平（双掌间距 `>= 0.92m`）——或按 **`7` (`Digit7`)** 触发 `SummonFlyingSword`：脚下显现玄铁古剑与前方地面青金发光剑阵 `GroundSwordFormationCircle`。
  2. **迈步安全起飞**：向前迈一步踏入前方剑阵（距中心 `<= 0.55m`，防室内起跳摔倒）——或按 **`Space`** / **`B`** 立刻起飞进入 40 秒高空航线。
  3. **防眩晕压弯与加速**：
     - 身体左右微倾（或举剑指左右摆）控制航线横移压弯，脚下飞剑自动倾斜 `±15°` 而相机保持水平防晕；下蹲/起身微调飞行高度；
     - 推掌或按 **`B`** / **`Space`** 触发 `FlightBoost` 剑气音爆加速超车左侧扫帚同学。
  4. **42cm 磁吸抓金色飞球**：航程推进至后半段金色飞球自动橡皮筋拉近至触手可及，伸手在 `42cm` 半径内捏合——或按 **`8` (`Digit8`)** 触发 `GrabGoldenSnitch` 稳稳抓住飞球，弹出成绩单盖下**第 3 枚 S 级印章**。

---

## 四、白盒资产替换指南（零断链换模规范）

生成器在所有角色、场景壳体与关键道具上均采用 **“逻辑根节点 + `VisualRoot` 视觉子节点”** 结构，替换外部精细模型（Fab / Sketchfab / Mixamo / Tripo / 混元 3D）时**切勿删除挂有脚本的根节点**，只需替换其子级网格即可保持全部脚本连线 100% 完好：

| 替换目标 | 场景对象路径 | 换模操作要点 |
| :--- | :--- | :--- |
| **哥特大礼堂壳体**（Scene 1 & 2 复用） | `Environment_GothicClassroom` / `Environment_DuelingHall` | 将 Fab/Sketchfab 下载的哥特大礼堂 `.glb`/`.fbx` 拖入此根节点，对齐地面 `Y=0` 与中轴 `Z=0~10`，然后隐藏或删除白盒 `Hall_Floor/Wall/Ceiling/Buttress` 即可（保留 `DuelingStage` 与 `Lighting`）。 |
| **教授 & 学生 NPC**（Mixamo） | `Professor_*`、`Student_*`、`Classmate_Duelist`、`BroomRival_Student` | 1. 保留根节点上的 `NpcDirectorRig`、`Animator`、`AudioSource`；<br>2. 删除或隐藏子节点 `VisualRoot_SwapMixamoHere`，将 Mixamo 绑骨模型拖入根节点下归零；<br>3. 把 Mixamo 角色的 `Avatar` 与 `AnimatorController` 赋给根节点 `Animator`，并在 **Animator Controller 的 Base Layer 齿轮菜单勾选 `IK Pass`**（开启头眼自动盯人）；<br>4. 调整子锚点位置对齐新模型：`HatSnapTarget_ProfessorHead`（教授头顶）、`WandTipPoint`（同学魔杖尖）、`RightHandAnchor` / `ProfessorHandReceiveTarget`（教授伸手处）。<br>5. 动作 Trigger 名称需对应：`AngryHatLost`、`ApproveAndStamp`、`ShockedLookUp`、`ClapCheer`、`CastSpell`、`Knockback`、`RaiseShield`、`WandDisarmed`、`ReceiveWandAndStamp`、`Taunt`。 |
| **3 件魔咒课代表物** | `Iconic_FlyingBook`、`Iconic_ClassDesk`、`Iconic_ProfessorHat` | 保留各根节点 Transform（已绑定在 `CharmsClassController.iconicItems`），替换其子网格，并同步微调对应 `Ghost_*` 虚影缩放即可。 |
| **玄铁飞剑 / 魔杖 / 金色飞球 / 扫帚** | `FlyingSwordVisual`、`DroppedProfessorWand`、`GoldenWingedOrb`、`RidingBroomstick` | 将 Tripo / 混元 3D 生成的 `.glb` 作为子节点拖入对应根节点下归零（确保飞剑剑尖朝向 `+Z`），隐藏原白盒几何体。 |
| **串门壁画 & 胖夫人 AI 视频** | Scene 0：`FrameA_Portrait` / `FrameB_Portrait` / `FatLady_Portrait` → `PortraitVideoCanvas` | 将 PICO Story Studio 导出的 `.mp4` 放入 `Assets/Art/Portrait_Video/`，拖入 `MagicPortraitController` 的 `idleClip`、`shockedClip`、`coughingClip` 三个槽位即可；如 Poly Haven 画框导入后与 `PortraitVideoCanvas` 前后略偏，微调 `PortraitVideoCanvas` 的 `Local Position Z` 与 `Local Scale`。 |
| **古堡塔楼阵列**（Scene 3） | `Environment_CastleFlightCourse/CastleTowers` | 可用 Fab 哥特塔楼模型替换各 `GothicTower_XX` 的子几何体，或直接调整 `FlightSplines/PlayerFlightSpline` 节点微调飞行航线。 |

---

## 五、Standalone PICO Space Pro Android APK（零 SteamVR）打包与体验步骤

本工程已针对 **PICO Space Pro 一体机原生运行（完全脱离 SteamVR 串流）** 完成专项适配：
- `OpenXR Package Settings`（Android）已开启 `Hand Tracking Subsystem`（自动启动）、`PICO XR Support`、`PICO OpenXR Features`、`OpenXR Passthrough` 与刷新率/注视点渲染；
- `SmoothSpectatorCamera` 在 Android 真机构建中自动禁用，避免移动端 GPU 渲染双相机掉帧或干扰双眼立体输出；
- `TaoistVRHandHUD` 自动匹配 PICO OS 6 / Android CJK 中文字体，并内置裸手直戳 **`录制动作` / `● 停止录制`** 按钮，无需外接键盘即可在一体机内录制全套动作数据。

### 1. 一键出包与安装到 PICO Space Pro
1. 在 Unity 中先运行一次 **`TaoistMagicAcademy → 一键生成全部 4 个 v3 可玩场景`**，确认 `File → Build Profiles`（或 `Build Settings`）中 **Android** 平台下场景列表前 4 项已勾选且顺序为：
   - `[0] Scene0_StaircaseHall`（启动即直接进入旋转楼梯大厅）
   - `[1] Scene1_CharmsClass`
   - `[2] Scene2_DefenseDuel`
   - `[3] Scene3_FlyingClass`
   - （`SampleScene` 自动取消勾选，不打入 APK）
2. 核对 `Edit → Project Settings → XR Plug-in Management → Android`：勾选 **`OpenXR`**，并确认 `OpenXR → Android` 中 **`Hand Tracking Subsystem`** 与 **`PICO XR Support`** 保持启用。
3. 用 USB-C 连接 PICO Space Pro（开启开发者模式与 USB 调试），点击 **`Build And Run`** 即可直接编译安装并启动 APK（当前默认包名为 `com.UnityTechnologies.URPBlank`，如需自定义可在 `Project Settings → Player → Android → Package Name` 修改）。

### 2. 一体机纯裸手体验与动作采集
1. 在头显系统设置中开启 **手势追踪（纯裸手）**，放下手柄打开应用，直接进入 `Scene0_StaircaseHall` 并看到发光的 26 关节双手与左前方浮动面板。
2. 用左右手食指直接戳面板即可在 4 大关卡间无缝切换，或触发各关动作；正式开拍录制动作前，面向外部固定 PiP 机位，裸手戳面板上的 **`录制动作`**（按钮变红显示 `● 停止录制` 并全屏白闪 1 帧，此时合掌同步），演完后再戳 **`● 停止录制`** 即可将 JSON 保存至头显本地。

### 3. 拉取头显动作 JSON 回电脑端离线 4K 重渲染（`PoseRecorder` → `PoseReplayer`）
1. 用 USB-C 将 PICO Space Pro 接回电脑，在 PowerShell / 终端执行 `adb pull` 拉取全部录制文件（如修改过包名，请将 `<package>` 替换为你的 Android Package Name，当前默认为 `com.UnityTechnologies.URPBlank`）：
   ```powershell
   adb pull /sdcard/Android/data/com.UnityTechnologies.URPBlank/files/Recordings/ "E:\PICO SPACE\Recordings_FromPICO\"
   ```
   > 也可在电脑文件管理器直接浏览 `PICO Space Pro\内部共享存储空间\Android\data\<package>\files\Recordings\` 复制 `.json` 文件。
2. 回到电脑端 Unity Editor 打开对应场景（`SmoothSpectatorCamera` 在 Editor 下自动保持开启，且 `TaoistVRHandHUD` 在回放期间自动隐身），在 `TaoistCoreSystems` 的 **`PoseReplayer`** 中填入该 `.json` 完整路径并勾选 `playOnStart`。
3. 打开 `Window → General → Recorder` 设置 **4K 60fps MP4**（采集源选 `SmoothSpectatorCamera` 渲染的 Game View），点 Play + Start Recording 即可离线导出零抖动影视级 4K 画面。
