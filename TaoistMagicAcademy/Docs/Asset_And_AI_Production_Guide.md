# Day 1–2 写实 3D 资产采购与 AI 生成执行手册

本手册针对**单人 12 天 + 高还原度写实画质 + 可小额采购现成资产**设计，帮你把建模与美术时间压缩到 2 天内，所有资产均对齐 **Unity URP** 管线。

---

## 一、Unity Asset Store 现成写实资产采购清单（优先购买）

> 选购铁律：优先筛选 **Universal Render Pipeline (URP)** 原生兼容包；若是 Built-in 材质，导入前先确认发行商提供官方 URP Upgrade 补丁。

### 1. 写实哥特城堡与大礼堂（第二、三关底座）
* **推荐搜索关键词 / 包名**：
  * `Gothic Horror Castle – Modular Kit (URP)`（AZIZ 3D ART）—— 适合拼装第二关宏大礼堂石柱、尖顶穹顶与第三关古堡塔楼外景
  * `Cathedral of Thorns - Gothic Horror Cathedral (URP)` —— 挑高哥特教堂大厅，开体积雾直接出映画感
  * `Victorian Gothic Library` / `Dark Gothic Castle Environment URP` —— 补充书架、长桌、吊灯细节
* **免费天空盒与石材补充**：[Poly Haven](https://polyhaven.com/hdris) 搜索 `overcast sunset`、`stormy clouds` 下载 **8K HDRI** 作为第三关古堡高空环境光与天空球。

### 2. 西式魔药教室道具（第一、二、三关西式道具）
* **推荐搜索关键词 / 包名**：
  * `Alchemy Lab Props`（Mana Station）或 `Alchemy Room - 3D Props`（DesertLab3D）—— 直接提取里面的**黑铁坩埚、玻璃魔药瓶、古书、蜡烛、木质魔杖**
  * **飞天扫帚补充**：若炼金包里不含扫帚，在 Unity Asset Store 或 Sketchfab 搜索 `Realistic Wooden Broom PBR` 单买或拿 CC0 免费写实扫帚模型（5～15 美元）。

### 3. 影视级体积雾与法术特效（决定成片是否廉价的关键！）
* **体积雾 / 耶稣光**：`HAZE - Volumetric Fog & Lighting for URP` 或 `Ethereal URP - Volumetric Lighting & Fog`（在哥特礼堂高窗打出丁达尔光束，瞬间压掉“3D 游戏塑料感”）。
* **写实雷电 / 火焰 / 爆炸 VFX（二选一）**：
  * **首选写实风**：`KriptoFX Realistic Effects Pack 4` 或 `KriptoFX Magic Effects Pack`（注意按包内说明进作者 Discord 下载 URP Shader 转换补丁，火焰与粗闪电极其逼真）
  * **备选省心 URP 原生**：`Hovl Studio RPG VFX Bundle`（开箱即用 URP，含魔法光束、护盾撞击爆裂、光圈法阵）。

### 4. v2 零恐怖谷 NPC 资产（油画教授 + 兜帽决斗者 + 远景扫帚同学）
> **v2 重大减负**：彻底移除 ARKit 52 Blendshapes、Reallusion CC4 与 `uLipSync` 口型调试，改用更贴合魔法学院大片质感的 3 种形态：

* **第一关：会动的魔法肖像画教授（AI 油画 + AI 视频）**
  * **画框模型**：从 `Alchemy Lab Props` 或免费哥特装饰包中拿一个古典雕花木画框（尺寸约 `0.55m × 0.75m`），中间放一个 `Quad` 挂载 Unity `VideoPlayer` + `MagicPortraitController.cs`。
  * **Gemini 油画底图 Prompt**：
    > A museum-grade dark Baroque oil painting portrait of a stern, elderly European gothic magic academy potions master in dark velvet robes, sharp cheekbones, silver beard, dramatic Rembrandt chiaroscuro lighting, rich craquelure oil canvas texture, moody deep emerald and charcoal background, looking directly forward at the viewer, front-facing composition, no picture frame.
  * **AI 视频生成（可灵 / 即梦 / Runway，图生视频 3 段短片，各 3～5 秒，1080p MP4）**：
    1. `Portrait_Idle.mp4`（严肃审视）：*Subtle lifelike breathing, slow skeptical eye blink, slight furrow of the brows looking down at the desk, dim candlelit oil painting texture preserved, loopable subtle motion.*
    2. `Portrait_Shocked.mp4`（成丹震惊）：*Sudden wide-eyed shock, leaning slightly forward inside the oil painting as warm golden light illuminates his face from below, dramatic expression.*
    3. `Portrait_Coughing.mp4`（黑烟呛咳后愣住）：*Waving hand through dark green smoke drifting across the painting, coughing briefly in disbelief, then freezing in stunned silence with soot-smudged face.*
* **第二关：黑袍兜帽决斗者（无面部需求）**
  * Unity Asset Store 搜索 `Dark Fantasy Mage URP` / `Hooded Cultist`（或用 Mixamo 免费角色套深色兜帽长袍，面部用暗影或金属半面具遮挡），彻底避免近景 3D 人脸穿帮。
* **第三关：远景扫帚同学**
  * 任意学院长袍人形 + 飞行护目镜/围巾遮脸。
* **动作全免费拿 [Adobe Mixamo](https://www.mixamo.com/)**：上传角色（Humanoid T-Pose）免费下载以下 5 个动作（勾选 *Without Skin* 省体积）：
  1. `Standing Idle` / `Combat Idle`（黑袍对手冷峻待机）
  2. `Magic Spell Casting`（对手干脆挥魔杖发波）
  3. `Flying Back Death` / `Knockback`（被五雷正法劈飞倒地）
  4. `Sitting`（微调成骑扫帚姿势）
  5. `Look Over Shoulder` / `Taunt`（扫帚同学回头瞥一眼加速）

---

## 二、中式写实道教道具：Gemini 生三视图 + 混元3D / Tripo 流水线

市面上现成商店极难买到高质量写实道教道具。**强烈建议用“Gemini 先出纯白底三视图 → 再丢进腾讯混元 3D (PolyGen 3.0) / Tripo / Meshy 图生 3D”**，质感远超直接文生 3D。

### 道具 1：青铜八卦三足炼丹炉（第一关主角道具）
* **Gemini 生图 Prompt（直接复制）**：
  > A photorealistic 3D game asset turnaround sheet showing front view, side view, and 45-degree view of an ancient Chinese Taoist bronze alchemy pill furnace (Lian Dan Lu). Ornate tripod legs, embossed Eight Trigrams (Bagua) and Taoist cloud patterns carved in dark aged bronze with subtle verdigris patina and glowing golden runes inside the crevices, removable ornate dome lid with a dragon-phoenix finial. Studio neutral lighting, pure solid white background, ultra-sharp PBR material detail, no shadows on floor, game-ready prop concept.
* **Blender 5 分钟处理要点**：在 Blender 里把**炉盖**拆成独立子物体（命名 `FurnaceLid`），以便第一关成丹时代码把炉盖顶飞；炉口正中央放一个空物体 `FurnaceMouthPoint`；导出 `.fbx`（Scale 保持 1，炉身高度设为现实桌面的 `0.32m`）。

### 道具 2：玄铁刻纹古飞剑（第三关脚下主角道具）
* **Gemini 生图 Prompt（直接复制）**：
  > A photorealistic 3D game prop turnaround (front and side orthographic views) of an ancient Chinese Taoist flying sword (Taiji / Seven-Star Jian). Double-edged dark Damascus steel blade with intricate glowing pale-gold Seven-Star (Beidou) constellation engravings down the fuller, aged brass lotus-shaped crossguard, wrapped black silk hilt with jade pommel. High-end dark fantasy realism, studio flat lighting, pure white background, crisp PBR metallic texture.
* **Blender / Unity 处理要点**：总长设为 `1.65m`（刻意做宽厚一点，穿进第三关相机下沿才有视觉冲击力），剑尖朝向 `+Z`（Unity Forward），贴图开启 Emission 通道让北斗七星纹路微发光。

### 道具 3：朱砂镇魂黄符（第一关投炉 + 第二关空中画符拍出）
* **做法（比 3D 生成更清晰！）**：直接用 Gemini 生成 **1024×2048 写实竖版黄符贴图**，贴在 Unity 的双面薄长方形 Mesh（尺寸 `0.09m × 0.28m`，带轻微 S 型弯曲）上，边缘加一点透明 Alpha 裁切毛边。
* **Gemini 生图 Prompt**：
  > Flat top-down orthographic texture scan of a single authentic weathered Chinese Taoist yellow paper talisman (Fu). Aged fibrous handmade bamboo paper texture with slightly frayed edges, bold calligraphic vermilion red cinnabar ink mystical Taoist sigils and cloud swirls in the center, subtle golden foil glow along ink strokes. Completely flat, no perspective distortion, no background shadow, high-resolution game texture.

### 道具 4：发光筑基丹 & 写实灵芝/朱砂瓶（第一关药材）
* **药材小件**：分别用 Gemini 生成纯白底正视图（`ancient glowing Chinese cinnabar porcelain bottle with red wax seal`、`dried mystical crimson Lingzhi mushroom with golden spores`），丢入 **混元 3D (PolyGen 3.0)** 勾选“低模四边面（5,000～10,000 面）”导出 `.glb`，真实尺寸控制在 `0.08m～0.12m` 方便裸手捏合抓取。
* **筑基丹**：直接在 Unity 里用高细分球体 + 金色玉石噪点 Emission 材质 + 环形旋转粒子光晕即可，10 秒搞定且泛光最美。

### 道具 5：地面发光八卦锁敌阵贴花（第二关五雷正法锁敌）
* **Gemini 生图 Prompt**：
  > Top-down flat 2D VFX alpha mask texture of an ancient Chinese Taoist Bagua (Eight Trigrams) magic formation circle, glowing golden runes and Taiji lines on a pure pitch-black background (#000000), crisp symmetrical vector-like calligraphy, suitable for Unity Additive shader decal.
* 导入 Unity 后材质选 `Universal Render Pipeline/Particles/Unlit`（Blending 设为 **Additive**），黑底自动透明，瞬间变成发光八卦法阵！

---

## 三、PICO Space Pro 原生 AI 卖点素材：Seedance Space 180° 穿越开场 Prompt

在 PICO Space Pro 的 **Seedance Space / PICO Story** 中生成 1 段 8～12 秒的 180° 立体沉浸视频，作为“戴上设备穿越到魔法学院”的震撼开场：

* **英文 Prompt（推荐，空间构图更稳）**：
  > First-person POV 180-degree stereoscopic immersive video. Slowly pushing open heavy ancient Chinese wooden Taoist temple doors shrouded in incense mist. Beyond the doorway, reality seamlessly transforms into a grand misty European gothic magic academy courtyard at twilight, towering stone spires, glowing floating candles in the archway, dramatic purple-gold thunderclouds swirling overhead, cinematic volumetric lighting, photorealistic, ultra-detailed, smooth slow forward dolly movement.
* **中文参考 Prompt**：
  > 第一视角 180 度立体沉浸画面。一双穿着道袍袖口的手缓缓推开香烟缭绕的古旧中式道观木门，门外赫然是暮色薄雾中的宏伟欧洲哥特式魔法古堡庭院，高耸尖塔直入紫金色雷云，拱门下漂浮着无数微光蜡烛，电影级体积光与写实质感，镜头缓慢平稳向前推进。

---

## 四、暗黑水墨毛笔字章节卡 & 4 步 AI 幕后录屏清单（对标参考视频）

### 1. 暗黑水墨章节卡底图（1 张复用 3 关，剪辑叠毛笔字）
* **Gemini 生图 Prompt**：
  > Minimalist cinematic dark Chinese ink wash background (16:9), deep obsidian black with subtle drifting charcoal ink mist and faint ember gold dust particles on the edges, atmospheric dark fantasy aesthetic, clean dark center space for calligraphy title overlay, no text.
* 剪辑软件中直接叠加粗犷毛笔字体（如站酷/方正可商用狂草或行楷），白字 + 朱砂红印章点缀：`壹 · 炼丹` / `贰 · 引雷` / `叁 · 御剑`，以及招式定格大字：`破`、`五雷正法`、`御剑破风`。

### 2. Day 1–3 必录的 4 段 AI 幕后画面（OBS 暗黑界面录屏，供成片 `0:15–0:40` 快剪）
1. **生图**：Gemini 输出青铜丹炉、玄铁古剑三视图的生成瞬间；
2. **生 3D**：混元 3D / Tripo 网页端 360° 旋转预览已生成的丹炉与古剑低模；
3. **写代码**：IDE 暗黑主题下 AI 补全/生成 `TaoistHandPoseDetector.cs` 与 `SkyThunderStrike.cs` 的过程；
4. **肖像活化**：静态油画教授图一键生成会眨眼/咳嗽视频的前后对比。

---

## 五、Blender → Unity 导前 5 分钟防踩坑清单

1. **单位与缩放**：Blender 中 `Ctrl + A` → Apply `All Transforms`（确保 Scale = `1, 1, 1`），防止进 Unity 后丹炉变成 10 米高或手抓偏位。
2. **轴心点（Pivot）**：炼丹炉轴心放底座中心（方便平放真实桌面）；飞剑轴心放剑身中前部；药材轴心放几何中心（方便裸手捏合对齐指尖）。
3. **法线与材质检查**：在 Unity 导入模型后，将贴图 `Normal Map` 类型设为 Normal Map；金属度/粗糙度如果太油亮，把材质 Smoothness 调低至 `0.35～0.55`，暗黑写实感会立刻高级起来。
