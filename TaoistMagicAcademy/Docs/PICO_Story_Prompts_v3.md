# PICO Story Studio（Seedance Space 2.5）全流程提示词与角色卡生产手册 v3

> **适用项目**：《东方道士在西方魔法学院当交换生的一天》（v3 双引擎混合版）  
> **目标平台**：PICO Story Studio Web 端（`https://story.picoxr.com/studio/conversation?is_from_pico=1`，Seedance Space 2.5，180° 3D 立体沉浸视频） + 头显端 PICO Store **`Story`**（`v1.0.3`）  
> **配套基准文档**：[Video_Outline_v3_With_PICO_Story.md](./Video_Outline_v3_With_PICO_Story.md) · [Taoist_Magic_Academy_Plan_v3.md](./Taoist_Magic_Academy_Plan_v3.md)  
> **推荐总预算**：**35,000 ～ 40,000 创作点**（严格执行 `1080P 抽卡挑片 → 仅终稿 4K/8K 超分` 铁律）

---

## 一、开工前 5 分钟核对：双引擎边界与首测 SOP

### 1. 双引擎分工与“防穿帮”技术口径
- **PICO Story Studio（本手册负责）**：生成全部 **S1～S7** 共 **16 个 5 秒单元（约 80 秒）** 180° 3D 沉浸穿越、宏大建筑远景、角色卡动态串门油画/守门画框夫人、各关推门定场与结尾回归现实。
- **Unity 6 URP（`TaoistXR_Project` 负责）**：全部可自由交互的 6DoF 纯裸手 + 眼动 + 头部姿态玩法（摆画框、蹲起对接断梯、喊“起！”隔空归位、八卦盾反弹、虚空画符天雷、御剑压弯抓金色飞球）。
- **科技区口径红线**：成片与“创作思路”中必须清晰区分——**大场面过场与墙面动态油画由 PICO Story Studio + 角色卡生成，可上手玩的实时法术交互由 Unity + AI 辅助开发**，切勿混淆宣称“视频模型直接生成了可玩 3D 关卡”。

### 2. 拿到点数后 5 分钟首测 SOP（确认衔接模式 A / B）
在批量抽卡前，先花 **1 次 `1080P / 5s`（425 点）** 跑通以下验证：
1. 在 `https://story.picoxr.com/studio/conversation?is_from_pico=1` 随便用 **S4-A** 生成 1 条 `1080P / 5s` 样片，同时登录 PICO Space Pro 头显内的 **`Story` App（v1.0.3）** 戴机实看 180° 立体纵深。
2. 立刻确认平台导出权限，决定后续资产接入路径：
   - **模式 A（Web 端支持下载本地 `.mp4`）**：
     - `S3` 全部 4 条油画/守门夫人成片直接裁剪并存入 `E:\PICO SPACE\TaoistXR_Project\Assets\Art\Portrait_Video\`，挂入已下载的 5 套 Poly Haven 古典画框 `MagicPortraitController`（支持 `0.45s` 错帧串门）。
     - `S2` 旋转楼梯中庭与 `S6` 古堡落日全景可直接作为 Unity `Stereo180Dome` 立体球幕或与 Unity 4K 交互段剪辑衔接。
   - **模式 B（仅支持在头显 `Story` App 内观看、不可下载原片）**：
     - `S1 / S2 / S4 / S5 / S6 / S7` 全部在 PICO Space Pro 头显内播放并用系统高码率录屏输出，在剪辑软件中与 Unity 4K 交互高潮段无缝转场拼接；
     - `S3` 串门壁画通过头显近景平视录屏裁切画框区域，再导入 Unity `Assets/Art/Portrait_Video/` 挂载播放。

---

## 二、创作点精确预算表与省钱铁律（35,000 ～ 40,000 点）

### 1. 官方已核实单价与成本对比
| 生成 / 处理模式 | 单价（创作点 / 5s 单元） | 对比直出 4K（995 点） | 执行策略 |
| :--- | :---: | :---: | :--- |
| **`1080P / 5s` 基础抽卡** | **425** | 基准抽卡价 | **唯一允许的抽卡档位**，每单元严格限抽 **≤ 4 次** |
| **`4K / 5s` 直接盲抽** | **995** | 基准 | **❌ 严禁使用！** 盲抽 4 次就要烧掉 3,980 点 |
| **`1080P` 选定 + `4K 视频超分（65）`** | **425 + 65 = 490** | **省 505 点（-50.8%）** | 专用于 `S3` 画框人物、`S4/S5` 5s 教室定场 |
| **`1080P` 选定 + `8K 视频超分（260）`** | **425 + 260 = 685** | **省 310 点（-31.2%）且画质翻倍** | 专用于 `S1/S2/S6/S7` 全屏 180° 主视觉大场面 |

> **账目直观对比**：全片 S1～S7 共 16 个 5s 单元、按每单元抽 4 次（共 64 次抽卡）计算：  
> - 若盲抽 4K：`64 × 995 = 63,680` 点（连 8K 还没上就超支近一倍）；  
> - 按本手册铁律：`64 × 425（27,200）+ 10 × 260（2,600）+ 6 × 65（390）= 30,190` 点，**直接省下 33,490+ 创作点**，且主视觉全上 **8K 超分**！

### 2. S1 ～ S8 全片逐组预算核算表
| 镜头组 | 对应视频段落 | 细分单元（每单元 5s） | 成片时长 | 1080P 抽卡上限 | 1080P 抽卡费（×425） | 终稿超分规格 | 终稿超分费 | 组别小计（点） |
| :--- | :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **S1** | 开场穿越（收信 → 读信 → 烧信传送门） | `S1-A` / `S1-B` / `S1-C`（3 单元） | 15s | 12 次（4/单元） | 5,100 | **8K × 3**（×260） | 780 | **5,880** |
| **S2** | 旋转楼梯大厅宏大远景 | `S2-A` / `S2-B`（2 单元） | 10s | 8 次（4/单元） | 3,400 | **8K × 2**（×260） | 520 | **3,920** |
| **S3** | 串门壁画 & 守门画框夫人 | `S3-A` / `S3-B` / `S3-C` / `S3-D`（4 单元） | 20s | 16 次（4/单元） | 6,800 | **4K × 4**（×65） | 260 | **7,060** |
| **S4** | 魔咒课推门定场 | `S4-A`（1 单元） | 5s | 4 次 | 1,700 | **4K × 1**（×65） | 65 | **1,765** |
| **S5** | 黑魔法防御课礼堂定场 | `S5-A`（1 单元） | 5s | 4 次 | 1,700 | **4K × 1**（×65） | 65 | **1,765** |
| **S6** | 室外飞行课起飞全景 | `S6-A` / `S6-B` / `S6-C`（3 单元） | 15s | 12 次（4/单元） | 5,100 | **8K × 3**（×260） | 780 | **5,880** |
| **S7** | 结尾回归现实 | `S7-A` / `S7-B`（2 单元） | 10s | 8 次（4/单元） | 3,400 | **8K × 2**（×260） | 520 | **3,920** |
| **小计（S1–S7）** | **正片核心 16 单元** | **16 个 5s 单元** | **80s** | **64 次** | **27,200** | **10×8K + 6×4K** | **2,990** | **30,190** |
| **S8** | 返工冗余 + 角色卡定妆 / 2D 转 3D 测试 | 重点返工 6 次（2,550）+ 机动池 | 机动 | 6 次 + 机动 | 2,550 + 机动 | 机动 | 机动 | **4,810 ～ 9,810** |
| **总计** | **全片 PICO Story 生产总预算** | **11～13 条高光成片（16 单元）** | **约 80s** | **约 70 次** | — | **10 单元 8K + 6 单元 4K** | — | **35,000 ～ 40,000** |

### 3. 抽卡止损熔断规则（防止无底洞烧点）
1. **单卡 2 次改词法**：同一提示词连续抽 **2 次** 均出现构图漂移或动作违背要求时，**立刻停抽并微调提示词**（删减冲突形容词、锁定静态机位词），绝不原词硬抽第 3、4 次。
2. **见好就收原则**：如果第 1～2 次就抽到构图、立体感、动作都达标的片子，**立即停止该单元后续抽卡**，省下的 850～1,275 点直接划入 **S8 机动池** 补贴 `S1-C` 烧信门洞或 `S6-C` 起飞大场面。
3. **先戴头显验收、再点超分**：**任何片子在点 `4K / 8K 超分` 前，必须先戴 PICO Space Pro 在 `Story` App 里过一遍立体视差**！2D 屏幕看着美、但 VR 里出现双目重影/近景贴脸的废片，绝不花 65/260 点做超分。

---

## 三、VR 180° 立体生成铁律与商单合规规范

### 1. Seedance Space 2.5 180° 立体防晕三大法则（已内置进所有提示词）
| 维度 | 强制规范 | 提示词落地写法（中 / 英） |
| :--- | :--- | :--- |
| **运镜防晕** | 仅允许**固定机位**或**极缓匀速前推（< 0.2m/s）**；严禁快摇（whip pan）、急转镜头、俯仰扫镜、手持剧烈晃动、画面滚转（Dutch tilt） | `固定平视机位，画面稳如三脚架` / `极缓匀速向前推轨` · `locked-off eye-level VR180 camera, zero handheld shake, no rapid panning` / `ultra-slow steady forward dolly` |
| **三层纵深视差** | ① **近景锚点（0.8–1.5m）**：桌沿、石栏、门框、画框，稳住空间基准但**严禁物体贴近镜头 < 0.5m** 引发双目斗鸡眼；<br>② **核心主体区（1.5–4.0m 正前中心 60° 视野）**：猫头鹰、信纸、教授、学生、油画人物，立体视差最干净；<br>③ **远景环绕层（6–40m+）**：旋转石梯、哥特穹顶、落日云海古堡，拉满 180° 沉浸尺度 | `主体位于正前方2至3.5米中景中心区域，清晰的前中远三层立体纵深，画面左右边缘保持干净无贴脸遮挡` · `key subject centered at 2 to 3.5 meters for clean stereoscopic parallax, clear foreground-midground-background depth separation, clean peripheral edges` |
| **色调与 Unity 对齐** | 暖场景对齐 Unity 烛光暖金（`#FFB95C` + 深石冷阴影）；冷场景对齐防御课幽蓝体积雾（`#1E4D7A` + 银白光柱）；室外对齐已入库的 Poly Haven 4K 落日天空球（`belfast_sunset_puresky_4k.hdr` 琥珀金+暮紫云海） | 在每条镜头词中显式锁定色温与材质质感，确保剪辑切入 Unity 实时画面时**零色差跳戏** |

### 2. 商单法务合规视觉平替表（全手册零商标词）
> **严格自查**：本手册所有可复制的中/英提示词中**均已彻底剔除受版权保护的专有名词**，仅使用高度可视化、观众秒懂的古典西方奇幻视觉等价描述。

| ❌ 严禁写入提示词与成片字幕的原词 | ✅ 本手册采用的商单安全视觉平替写法 |
| :--- | :--- |
| Hogwarts / 霍格沃茨 | 西方哥特魔法古堡学院 / Ancient Gothic stone magic academy |
| Harry Potter / 学院徽章色系 | 深炭黑/藏蓝羊毛巫师长袍，配暗金或酒红编织滚边（无特定院徽） / dark charcoal wool wizard robes with subtle bronze or burgundy trim, no emblems |
| Fat Lady / 胖夫人 | 绯红天鹅绒礼服守门画框夫人 / Baroque noble matron in crimson velvet gown inside an ornate gilded frame |
| Draco Malfoy / 马尔福 | 傲娇银金发学院优等生 / aristocratic platinum-blonde rival student in tailored dark wizard robe |
| Expelliarmus / 除你武器 | 赤红缴械魔咒光弹 / crimson disarming spell bolt |
| Quidditch / 魁地奇 | 悬崖古堡高空竞速球场 / high-altitude gothic aerial racing stadium with tall golden hoop towers |
| Golden Snitch / 金色飞贼 | 机械金翼飞球 / tiny ornate winged golden mechanical orb |
| Dumbledore / 邓布利多等角色名 | 银白长须、圆框眼镜、古典尖顶巫师帽老教授 / venerable silver-bearded magic professor wearing round brass spectacles and a tall pointed felt wizard hat |

---

## 四、S3 专属：Seedance 角色卡（Character Cards）资产库

> **用途说明**：在 PICO Story Studio 节点画布左侧先建立以下 **4 张角色卡**，用于锁定 `S3` 旋转楼梯墙面油画人物的五官、衣着、复古油画笔触与华丽金框风格，确保跨画框“串门”及多段反应视频人物高度一致。  
> **与 Unity 资产一一对应**：项目 `TaoistXR_Project/Assets/Art/Props_Western/PolyHaven_CC0/` 下已入库 **5 套免费古典欧式画框**（`fancy_picture_frame_01/02`、`hanging_picture_frame_02/03`、`standing_picture_frame_02`），下方角色卡直接按对应画框形态设计。

### 角色卡 `CHAR-01`：古典油画骑士 — 巴托洛缪爵士（串门主角）
- **Unity 画框位**：起始于 `FrameA`（`fancy_picture_frame_01`），串门进入 `FrameB`（`fancy_picture_frame_02`）
- **锁定一致性关键词（每次引用角色卡必保留）**：`银灰卷胡须中年骑士` · `雕花古铜板甲配酒红绒布披肩` · `17世纪古典厚涂油画质感与微裂纹清漆` · `暖烛光侧逆打光`
- **中文定妆提示词（生成角色卡基准图）**：
```text
17世纪欧洲古典学院派油画肖像，半身正面构图，一位50岁左右幽默爽朗的欧洲中年骑士，略显圆润的脸庞，留着精心打理的银灰色翘尾八字胡，眼神灵动狡黠。身穿复古做旧的雕花古铜与冷钢骑士胸甲，左肩披着一条暗酒红色天鹅绒披风，胸前别着一枚铜制盾牌胸针。背景是深褐色暗调古典城堡走廊油画布景。画面呈现逼真的亚麻画布纹理、厚涂油画笔触、岁月泛黄清漆与细微龟裂纹，右侧暖金色烛光照亮面部立体轮廓。画面严格平整正对镜头，无外部环境穿帮，无现代元素，无文字水印。
```
- **English Character Card Prompt**:
```text
17th-century European Baroque oil painting portrait, medium chest-up front-facing view of a jovial 50-year-old European knight with rosy cheeks, expressive mischievous eyes, and a neatly curled silver-gray handlebar mustache. Wearing weathered antique engraved steel and bronze breastplate armor with a deep burgundy velvet half-cape draped over his left shoulder and a tarnished brass crest clasp. Dark warm umber painted castle corridor backdrop. Authentic thick impasto brushstrokes, woven linen canvas grain, aged amber varnish with subtle craquelure cracks, warm candlelight raking from the right. Flat frontal museum painting framing, no modern elements, no text, no watermarks.
```

---

### 角色卡 `CHAR-02`：老炼金学者 — 奥尔德里奇大师（背景互动/候补串门画框）
- **Unity 画框位**：`FrameC`（`hanging_picture_frame_02`，挂于楼梯转角作动态活画氛围）
- **锁定一致性关键词**：`银白乱发长须学者` · `墨绿织锦长袍与黄铜单边眼镜` · `手持古旧羊皮卷与玻璃瓶` · `伦勃朗暗调油画光影`
- **中文定妆提示词（生成角色卡基准图）**：
```text
17世纪荷兰大师风格古典油画肖像，半身正视构图，一位65岁慈祥而略带神经质的欧洲老学者，蓬松的银白色长发与修长白胡须，右眼戴着一枚黄铜单边眼镜，眉头微挑表情好奇。身穿深墨绿色暗花织锦宽袖长袍，领口露出一圈米白亚麻褶领，双手捧着一卷微泛金光的古老羊皮卷。背景是堆满古老皮革书架与黄铜星盘的暗调书房油画背景。浓郁的伦勃朗式明暗对比，厚重油画颜料堆积感与微旧裂纹画布质感，暖黄烛光勾勒脸部与胡须。正面平视构图，无文字水印。
```
- **English Character Card Prompt**:
```text
17th-century Dutch Master style classical oil painting portrait, chest-up front view of an eccentric kindly 65-year-old European scholar with wild silver-white hair, long flowing beard, brass monocle over his right eye, and curious raised eyebrows. Wearing a deep forest-green brocade robe with pleated ivory linen collar, holding a rolled antique parchment scroll. Painted dark study background with leather-bound tomes and a brass astrolabe. Dramatic Rembrandt chiaroscuro lighting, rich impasto oil paint texture, aged varnish craquelure on coarse canvas, warm amber candlelight. Straight-on frontal framing, no text, no watermarks.
```

---

### 角色卡 `CHAR-03`：巴洛克贵族夫人 — 维多利亚女伯爵（串门落点画框主人）
- **Unity 画框位**：`FrameB`（`fancy_picture_frame_02`，接待从左侧溜进来的 `CHAR-01` 骑士）
- **锁定一致性关键词**：`盘发珍珠发饰贵族女士` · `孔雀蓝织金束腰古典长裙` · `手持蕾丝折扇` · `古典宫廷油画笔触`
- **中文定妆提示词（生成角色卡基准图）**：
```text
18世纪欧洲古典巴洛克油画肖像，半身偏右侧构图（画面左侧预留三分之一空间），一位38岁高贵优雅又略带傲娇神态的欧洲贵族女士，盘起精致的栗棕色卷发并点缀细小珍珠发饰，眼神微斜表情生动。身穿深孔雀蓝与暗金丝线刺绣的复古束腰宫廷长裙，方领饰以手工象牙白蕾丝花边，右手轻握一把象牙色镂空折扇。背景是深琥珀色调的古典城堡阳台上垂挂的厚重丝绒帘幕。逼真的古典油画厚涂笔触、温润泛黄罩染光泽与细密画布肌理，暖烛光轻柔打亮面庞。平视正面视角，无现代物品，无文字。
```
- **English Character Card Prompt**:
```text
18th-century European Baroque oil painting portrait, medium chest-up framing positioned slightly to the right (leaving the left third of the painted background open), a poised 38-year-old European noblewoman with an expressive, slightly haughty gaze, upswept chestnut curls adorned with small pearls. Wearing a deep peacock-blue and antique gold brocade court gown with ivory lace square neckline, delicately holding a folding lace fan in her right hand. Painted dark amber velvet drapery and stone balustrade backdrop. Rich classical impasto brushwork, warm aged oil glaze, subtle canvas weave and fine craquelure, soft candlelit illumination. Flat straight-on composition, no modern objects, no text.
```

---

### 角色卡 `CHAR-04`：守门画框夫人 — 绯红天鹅绒油画女管家（关键对戏 NPC）
- **Unity 画框位**：`FatLadyFrame`（`standing_picture_frame_02` 或特写主画框，位于断梯路口核心机位）
- **锁定一致性关键词**：`丰腴富态红润圆脸女士` · `高耸卷发配羽毛发饰` · `绯红天鹅绒蓬袖古典大礼服` · `端庄却爱凑热闹的夸张微表情` · `古典油画质感`
- **中文定妆提示词（生成角色卡基准图）**：
```text
17世纪欧洲巴洛克风格古典油画肖像，正面半身居中构图，一位50岁左右丰腴富态、气质威严却表情极其生动夸张的欧洲油画女管家，圆润红润的脸颊，高耸蓬松的红棕色古典卷发上插着一朵象牙白羽毛发饰，双眼圆睁透着好奇与审视。身穿华丽的绯红色厚重天鹅绒蓬袖古典宫廷大礼服，领口与胸前点缀金色刺绣与白色荷叶蕾丝边，佩戴一对古典珍珠耳坠。背景是典雅的暗金色复古石拱门与红色流苏幕布油画底景。画面充满真实古典油画笔触、厚涂高光与微裂旧漆质感，暖金色烛火自左上方柔和照亮人物。正面居中构图，无现代物件，无文字水印。
```
- **English Character Card Prompt**:
```text
17th-century European Baroque oil painting portrait, centered chest-up frontal view of a plump, stately yet highly expressive 50-year-old European portrait gatekeeper lady with rosy round cheeks, towering auburn curled coiffure accented with an ivory feather ornament, and wide curious inquisitive eyes. Dressed in an opulent crimson velvet Renaissance court gown with puffed sleeves, gold embroidery, layered white lace ruff trim, and pearl drop earrings. Painted backdrop of a dark gilded stone archway and tasseled velvet curtains. Authentic museum-grade oil paint impasto texture, warm aged varnish, subtle canvas grain and craquelure, soft warm candlelight from upper left. Centered straight-on portrait framing, no modern elements, no text, no watermarks.
```

---

## 五、S1 ～ S7 逐镜头生产手册（一键复制中/英双语提示词）

> **使用说明**：每条镜头均按 **5 秒（1 单元）** 拆分，直接在 PICO Story Studio 中选择 **`1080P` / `5s` / `180° 3D 沉浸视频`** 抽卡；戴头显确认立体视差无穿帮后，仅对最终胜出的一条执行指定规格的 **`4K` 或 `8K` 视频超分**。

---

### 【S1】开场穿越（15s = 3 单元｜8K 超分｜预算 5,880 点）
- **全组职责**：对应正片“开场（10%）”，完成从**现代书房现实世界 → 猫头鹰送信展开特写（凸显双眼 8K 清晰度） → 魔法信悬浮自燃撕开金色传送门露出旋转楼梯**的空间幻化三连击。
- **衔接策略**：`S1-A` 接开场真人戴机镜头；`S1-B` 特写信纸文字后衔接 `S1-C` 悬浮自燃；`S1-C` 镜头最后 0.5 秒向前踏入金色光圈时，以火焰暖光叠化无缝切入 **S2-A 旋转楼梯宏大远景**。

---

#### `S1-A` 猫头鹰携魔法信飞入现代书房（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S1A_OwlDelivery_180_8K.mp4` |
| **空间视差设计** | 近景（1.0m）：实木书桌边缘与温润台灯；核心主体（1.8–3.0m）：雪白谷仓猫头鹰振翅飞入并稳落于桌前悬停/木架；远景（4–10m）：微开木窗与暮色城市夜空 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称沉浸视角，固定平视机位，画面极度稳定无抖动。现代温馨的中国年轻创作者书房夜晚实景，前景1米处是深胡桃木书桌边缘与一盏暖黄色护眼台灯。正前方3.5米处一扇微开的窗户透出深蓝色暮夜微风，一只羽毛蓬松细腻的雪白色谷仓猫头鹰优雅地振翅穿窗飞入房间，爪中紧抓一封厚重泛黄的复古羊皮纸信封，信封正面封着一枚醒目的深红色火漆印章。猫头鹰在正前方1.8米处缓缓收拢翅膀，平稳降落在书桌前端的木质笔架旁，轻轻低头放下信封并歪头直视镜头，细小的金色魔法微尘随羽毛轻轻飘散。电影级真实写实摄影质感，清晰的前中远三层立体纵深，柔和的室内暖光与窗外冷蓝夜光交织，主体始终居中且不贴近镜头，画面左右边缘干净无畸变。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person POV, locked-off eye-level camera, rock-steady tripod stability with zero handheld shake. Cozy modern creator's study room at night; foreground at 1 meter shows a dark walnut desk edge and a warm amber desk lamp. Centered 3.5 meters ahead, an open window frames a deep twilight blue sky as a majestic snowy barn owl gracefully glides inside, clutching a thick antique parchment envelope sealed with a vivid crimson wax emblem in its talons. The owl slows its wingbeats and lands smoothly at 1.8 meters on the desk front, gently releasing the envelope and tilting its head curiously toward the viewer while faint golden dust motes drift from its feathers. Photorealistic cinematic lighting blending warm interior tungsten with cool moonlight, clean foreground-midground-background stereoscopic depth, subject kept safely beyond 1.5 meters to avoid stereo eye strain, clean peripheral edges.
```
- **抽卡验收 & 返工核对**：
  - [ ] 猫头鹰双翼展开对称、爪部未出现多趾或穿模书桌；
  - [ ] 降落距离严格停在约 1.5～2.0m（若直扑摄像头 <0.8m，VR 必斗鸡眼，立刻淘汰重抽）；
  - [ ] 红色火漆信封在桌面上清晰醒目，方便衔接下一镜 `S1-B`。

---

#### `S1-B` 魔法羊皮纸信缓缓展开与烫金纹理特写（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S1B_MagicLetterOpen_180_8K.mp4` |
| **空间视差设计** | 核心主体（1.3–1.8m 正中心）：悬浮微微展开的复古厚羊皮纸信笺（避免过近），四周漂浮柔和金色微粒；背景（3–6m）：暗化柔焦的现代书房墙壁 |

> **实操小贴士**：AI 视频原生生成大段工整中文小字较易出现笔画粘连，因此本镜提示词重点生成**极致锐利的烫金卷草花纹、羊皮纸纤维、火漆裂开瞬间的魔法金光与古典花体字氛围**；剪辑时如需精确露出大纲原句「亲爱的东方法师，欢迎来到魔法学院交流学习」，可在后期平面跟踪叠一层微发光羊皮纸烫金字幕，兼顾 **8K 纹理震撼度 + 100% 汉字零错字**！

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称视角，固定平视机位无晃动。延续夜晚温馨现代书房环境，背景灯光微微压暗。在正前方1.5米正中心半空中，那封复古厚羊皮纸魔法信件散发着温润的金色光晕自主悬浮。深红色火漆印章咔嚓绽开一缕柔和金光，羊皮纸信笺在空中优雅地左右缓缓舒展摊平。特写可见极其细腻锐利的羊皮纸粗纤维纹理、精致华丽的古典欧式烫金卷草边框与微微闪烁的古老金色书法线条，纸面泛起如星尘般的微弱魔法流光，几粒金色光点围绕信笺缓慢旋转漂浮。电影级超清微距光学质感，极致锐利的细节层次，背景书房柔和虚化营造深邃180度空间感，无快速运镜，无手部穿帮。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person POV, locked-off eye-level camera, zero camera shake. Inside the softly dimmed modern study at night. Floating effortlessly at 1.5 meters dead center in mid-air, the thick antique parchment letter glows with warm golden magic. Its crimson wax seal fractures with a delicate burst of golden light, and the folded parchment gracefully unfurls flat toward the viewer. Ultra-crisp visible details of fibrous handmade parchment grain, ornate antique gold-leaf filigree borders, and softly shimmering classical calligraphic lines radiating faint stardust sparks. Tiny golden embers orbit slowly around the suspended letter. Cinema-grade optical sharpness, clean stereoscopic separation between the centered floating parchment and the softly defocused study room behind it, steady framing, no hands entering frame, no motion blur.
```
- **抽卡验收 & 返工核对**：
  - [ ] 信纸展开动作顺滑、纸面平整不严重扭曲成“塑料布”；
  - [ ] 烫金边框与纸张纤维在 1080P 下已具备清晰骨架（8K 超分后会极度锐利，完美配合口播卖点“双眼 8K 级显示”）；
  - [ ] 信纸停在约 1.4～1.6m，双眼看无重影。

---

#### `S1-C` 信纸自燃撕开金色墙面传送门露出旋转楼梯（5s｜全片最高光）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点；若前两镜省出次数，优先倾注给本镜） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S1C_BurningPortalStaircase_180_8K.mp4` |
| **空间视差设计** | 近景（1.2–2.2m）：现实书房墙壁与旋转燃烧的金色火花圆环门框；远景（4–35m 门洞内部深处）：深邃高耸、缓慢移动的哥特魔法旋转楼梯大厅，营造震撼的“一门两世界”双目景深反差 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称沉浸镜头，机位在前3秒保持平稳，后2秒极缓匀速向前推进0.5米，严禁晃动与旋转。夜晚安静的现代书房内，悬浮在正前方2.2米处的古老羊皮纸魔法信件从纸张正中心骤然点亮一簇金色火花，火焰顺着纸面以完美圆形向四周快速燃烧扩散。燃烧的金色炽烈火花圈迅速放大至整面墙壁高度，化作一道直径2.5米、边缘翻涌着金色火星与空间涟漪的圆形魔法传送门。透过燃开的金色传送门洞，现代书房后方赫然露出截然不同的宏伟异世界——高耸入云、烛火通明的古老哥特石砌魔法学院中庭，巨大的石质旋转楼梯在柔和暖光与悬浮尘埃中缓缓运转。现实冷暖书房墙面与门洞深处4至30米纵深的奇幻城堡形成强烈震撼的180度立体空间穿透感。电影级好莱坞奇幻特效质感，粒子细腻真实，无文字水印。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person POV, steady eye-level camera for the first 3 seconds followed by an ultra-slow smooth forward dolly of 0.5 meters, zero shake or rotation. Inside the quiet modern study room at night, the antique parchment letter hovering at 2.2 meters ahead ignites from its exact center with a bright golden spark. Luminous amber flames burn outward in an expanding ring, tearing open a 2.5-meter-tall circular magical portal ringed with swirling golden embers and shimmering heat distortion right across the room's wall. Directly through the blazing portal opening lies an awe-inspiring otherworldly vista: a colossal candlelit ancient Gothic stone magic academy atrium with towering interlocking moving stone staircases slowly shifting in warm golden haze 4 to 30 meters deep inside. Dramatic stereoscopic depth contrast between the dark modern room frame and the vast illuminated fantasy hall beyond. Feature-film VFX realism, crisp fiery sparks, no text, no watermarks.
```
- **抽卡验收 & 返工核对**：
  - [ ] 必须完整呈现出“**从信纸中心自燃 → 扩成墙面圆环传送门 → 门洞内出现哥特楼梯纵深**”三段演变；
  - [ ] 传送门边缘保留现实书房墙体作近景遮挡框，这样在 VR 180° 里才会产生“真的在墙上烧出一个洞”的炸裂立体感；
  - [ ] 门洞中心位置偏正中，方便剪辑时用暖金火光转场无缝推入 `S2-A`。

---

### 【S2】旋转楼梯大厅宏大远景（10s = 2 单元｜8K 超分｜预算 3,920 点）
- **全组职责**：对应“游戏体验 0 · 旋转楼梯大厅（10%）”开篇远景定场，解决单人建模无法搭建超高耸复杂哥特中庭的痛点，为随后进入 Unity 旋转楼梯大厅建立压迫感与史诗感。
- **衔接策略**：`S2-A` 承接跨门瞬间的抬头环顾惊叹感；`S2-B` 聚焦前方自行运转并缓缓对接的巨大石梯与两侧满墙金框油画，无缝切入 Unity `Scene0_StaircaseHall`。

---

#### `S2-A` 魔法学院旋转楼梯中庭宏伟全景（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S2A_GrandStaircaseAtrium_180_8K.mp4` |
| **空间视差设计** | 近景（1.2–2.0m）：雕刻精美的古旧石栏杆与跳动铁艺火把；中景（3–12m）：多座纵横交错、缓缓水平摆动的巨型石质楼梯；远景（15–45m）：直插高空的哥特尖拱穹顶与成排挂满油画的石壁 |

- **中文提示词（直接复制）**：
```text
180度VR立体全景第一人称视角，固定平视微微仰角机位，极缓平稳几乎静止，杜绝任何摇晃。置身于一座宏伟壮观的西方暗黑哥特风魔法学院旋转楼梯中庭。前景1.5米处是带有岁月刻痕的古老石质护栏与一盏暖金色铁艺烛台。正前方3至40米开阔纵深空间内，数十座宏大厚重的哥特石砌楼梯在半空中纵横交错，其中两座位于中景的巨型石梯正伴随细微石尘，极其缓慢、平稳而优雅地水平摆动切换方向。左右两侧高耸入云的古老青石墙壁上，密密麻麻悬挂着数百幅尺寸各异的华丽雕花镀金画框油画。高空哥特尖拱彩窗透进清冷的蓝紫色月光，与走廊间数百根悬浮蜡烛的温暖琥珀火光交织出清晰的丁达尔光柱，空中漂浮着金色微尘。极致细腻的石雕纹理与史诗级180度空间纵深感，电影级摄影写实风格，无现代人物，无文字。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person wide shot, locked-off eye-level camera with a very slight upward tilt, ultra-steady with zero shake. Standing inside a breathtakingly vast dark Gothic magic academy grand staircase atrium. Foreground at 1.5 meters features a weathered carved stone balustrade and a warm flickering wrought-iron sconce. Across a colossal 3 to 40-meter vertical and horizontal expanse, dozens of massive interlocking Gothic stone staircases crisscross the soaring space, with two grand mid-ground staircases gliding and pivoting slowly, smoothly, and majestically on unseen mechanisms while fine stone dust drifts through the air. Towering ancient limestone walls on both sides are densely lined with ornate gilded oil paintings. Cool moonlit blue shafts stream through high stained-glass lancet windows, contrasting with warm amber glow from hundreds of floating candles and volumetric god rays. Hyper-detailed carved masonry, sweeping 180-degree stereoscopic scale, photorealistic dark-fantasy cinematography, no modern elements, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 建筑结构笔直稳重，楼梯转动必须缓慢且保持刚体石质结构（绝不能像橡皮泥一样融化变形）；
  - [ ] 墙上出现成片金色古典画框，与下一段 `S3` 串门壁画和 Unity 5 套 Poly Haven 画框自然呼应；
  - [ ] 冷蓝高窗光 + 暖金烛光色温准确，便于衔接 Unity 场景灯光。

---

#### `S2-B` 石梯平稳对接与画廊走廊近景过渡（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S2B_StaircaseDockingGallery_180_8K.mp4` |
| **空间视差设计** | 近景（1.2m）：脚下宽阔石平台边缘；核心主体（2.2–5.0m）：一座厚重石梯平稳平移靠拢并与平台严丝合缝对接，两侧石墙悬挂 3～4 幅精致金框油画；远景（6–20m）：石梯尽头散发出温暖微光的哥特木门 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称视角，固定平视机位稳如三脚架，无视角旋转。站在哥特魔法学院旋转楼梯大厅的一座宽阔石质平台上，正前方2.5米处，一座带有精美石雕扶手的古老石梯正从右前方极其平稳地水平滑移过来，在镜头前精准稳稳对接到当前平台边缘，对接瞬间缝隙处激起一缕极轻的金色微尘光晕。左右两旁约2米处的暗青色石墙上，挂着几幅华丽的雕花鎏金古典油画框，画框被壁灯暖光照亮。石梯正前方尽头是一扇厚重的哥特拱形橡木大门，门缝透出柔和暖金光芒。高耸宏伟的哥特大厅背景依旧充满层次丰富的立体纵深与漂浮微尘。写实电影级光影，石材与鎏金材质高度锐利，180度边缘干净自然，无现代物体。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person POV, completely locked-off eye-level camera, zero rotation or wobble. Standing on a wide stone landing inside the Gothic magic academy staircase hall. Centered 2.5 meters ahead, a heavy carved stone staircase with gothic balustrades glides smoothly and horizontally from the right, docking flush and seamlessly against the edge of the player's landing with a faint whisper of sunlit golden dust along the seam. Flanking dark stone walls at 2 meters left and right display ornate gilded Baroque portrait frames illuminated by warm wall sconces. At the top of the docked staircase stands a tall arched oak classroom doorway glowing softly with warm golden light. Towering atmospheric hall receding 6 to 20 meters behind with soft volumetric dust beams. Photorealistic stone and gilded metal textures, crisp stereoscopic depth, clean edges, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 摄像机脚下站立平台绝对静止（防 VR 眩晕，同时呼应 Unity“只移动前方断梯、绝不旋转脚下平台”的设计）；
  - [ ] 两侧金框油画清晰有质感，为立刻切入 `S3` 串门壁画与 Unity 实机交互铺平视觉桥梁。

---

### 【S3】串门壁画 & 守门画框夫人（20s = 4 单元｜4K 超分｜预算 7,060 点）
- **全组职责**：这是 PICO Story Studio **Seedance 角色卡** 在整期视频里最吸睛、最“科技区实锤”的杀手锏应用！
  - `S3-A` + `S3-B` 组成**“跨画框串门双联组”**：在 Unity `Scene0_StaircaseHall` 中，将 `S3-A` 贴在左侧 `FrameA`（`fancy_picture_frame_01`），将 `S3-B` 贴在右侧 `FrameB`（`fancy_picture_frame_02`），利用脚本 `MagicPortraitController` 错开 **`0.45s`** 触发播放，完美呈现“骑士从左画框右缘鬼鬼祟祟溜出去 → 0.45 秒后从右画框左缘探头钻进贵族夫人画框打招呼”的魔法奇观！
  - `S3-C` + `S3-D` 构成**守门画框夫人**两段核心状态（常态询问/对白 + 惊叹放行），挂在路口主画框上与东方道士实时对戏。
- **操作提醒**：生成下列 4 条视频时，务必在 PICO Story Studio 节点画布中**直接连线引用第四章建好的 `CHAR-01` / `CHAR-03` / `CHAR-04` 角色卡作为参考节点**！

---

#### `S3-A` 串门起点 · 画框 A（巴托洛缪骑士向右侧边缘溜出画框，5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **绑定角色卡** | **`CHAR-01`（古典油画骑士 · 巴托洛缪爵士）** |
| **生成规格** | `1080P / 5s`（`4K 超分` 终稿即可完美贴合 Unity 画框） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **4K 视频超分（+65 点）** → 小计 ≤ **1,765 点** |
| **建议文件名** | `S3A_Portrait_FrameA_ExitRight_4K.mp4`（Unity 路径：`Assets/Art/Portrait_Video/`） |
| **跨画框时间轴卡点** | `0.0s–1.8s` 居中张望并向右侧挑眉示意 → `1.8s–3.6s` 提披风侧身向右迈步走至画框最右边缘 → `3.6s–5.0s` 完全走出右侧画框外，仅留空荡温暖的古典油画走廊底景（供 `FrameB` 于 `3.15s` 左右无缝接棒入画） |

- **中文提示词（直接复制，配合 `CHAR-01` 角色卡）**：
```text
固定正面平视机位，严禁任何镜头移动与缩放，模拟挂在城堡石墙上的一幅17世纪欧洲古典厚涂油画内部画面。画面主角为角色卡CHAR-01中留银灰卷胡须、穿雕花古铜板甲与酒红绒布披风的幽默中年骑士。第1秒至第2秒，骑士站在油画中央微微转头看向画外右侧，脸上露出调皮神秘的微笑，仿佛听到了隔壁画框的呼唤并向观众俏皮眨眼。第2秒至第4秒，骑士轻轻拢起酒红披风，轻手轻脚侧身向右方迈步走去，身体流畅自然地穿过画面最右侧边界彻底离开画幅。最后1秒画面中仅保留温暖烛光照亮的空荡暗褐色古典城堡走廊油画背景。全程严格保持17世纪古典油画厚涂笔触、亚麻画布纹理与泛黄龟裂清漆质感，人物动作自然生动如活过来的名画，无现代元素，无文字。
```
- **English Prompt (Copy-Paste, linked to `CHAR-01`)**:
```text
Completely static straight-on front camera, zero zoom or pan, framing the flat interior of a living 17th-century European Baroque oil painting. Subject is the jovial silver-mustached knight from character card CHAR-01 wearing antique engraved bronze armor and a burgundy velvet half-cape. From 0 to 2 seconds, the knight stands centered, glances playfully toward the right edge off-frame with a mischievous grin, and gives a quick subtle wink toward the viewer. From 2 to 4 seconds, he gathers his burgundy cape and tiptoes briskly to the right, walking smoothly completely out past the right edge of the frame. For the final second, only the empty warm candlelit painted castle corridor backdrop remains. Maintain authentic thick oil-paint impasto brushwork, linen canvas grain, and aged amber varnish throughout every frame; living-painting motion, no modern objects, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 画面外框与机位**绝对静止**（若镜头跟着骑士向右摇，贴到 Unity 墙上画框时会直接穿帮，必淘汰）；
  - [ ] 骑士必须在 **第 3.5～4.2 秒前完全走出右侧画缘**，给结尾留出约 1 秒纯油画空背景；
  - [ ] 全程保持油画笔触一致性，不中途突然变成真人摄影皮肤。

---

#### `S3-B` 串门落点 · 画框 B（骑士从左侧边缘溜入并与贵族夫人互动，5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **绑定角色卡** | **`CHAR-01`（油画骑士） + `CHAR-03`（孔雀蓝贵族夫人 · 维多利亚女伯爵）** |
| **生成规格** | `1080P / 5s`（`4K 超分` 终稿） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **4K 视频超分（+65 点）** → 小计 ≤ **1,765 点** |
| **建议文件名** | `S3B_Portrait_FrameB_EnterLeft_4K.mp4`（Unity 路径：`Assets/Art/Portrait_Video/`） |
| **跨画框时间轴卡点** | `0.0s–1.0s` 贵族夫人独自在画面偏右侧摇扇张望 → `1.0s–2.6s` 骑士从**画面最左侧边缘**探头并完整溜进左侧空位 → `2.6s–5.0s` 骑士躬身行礼致意，贵族夫人先是一愣随即掩扇轻笑点头 |

- **中文提示词（直接复制，配合 `CHAR-01` + `CHAR-03` 角色卡）**：
```text
固定正面平视机位，严禁任何镜头移动与推拉，呈现一幅挂在墙上的18世纪欧洲巴洛克活体油画内部。开场第1秒，角色卡CHAR-03中穿孔雀蓝织金复古长裙、手持象牙蕾丝折扇的高贵贵族夫人端立在画面偏右侧，神情优雅地轻摇折扇，画面左侧三分之一为空荡的深琥珀色丝绒帘幕油画背景。第1秒至第2.5秒，角色卡CHAR-01中留银灰卷胡须、穿古铜板甲配酒红披风的骑士突然从画面最左侧边缘鬼鬼祟祟探出半个身子，随后轻快地完全走入画框左侧空间。第2.5秒至第5秒，骑士潇洒摘帽或单手抚胸向贵族夫人微微鞠躬打招呼，贵族夫人先是惊讶挑眉，随即优雅地用折扇半掩红唇含笑回礼。全程严格统一古典厚涂油画颜料肌理、暖烛光光影与岁月裂纹画布质感，无镜头抖动，无文字水印。
```
- **English Prompt (Copy-Paste, linked to `CHAR-01` + `CHAR-03`)**:
```text
Completely static straight-on front camera, zero pan or zoom, framing the flat interior of a living 18th-century Baroque oil painting. From 0 to 1 second, the poised noblewoman from character card CHAR-03 in her peacock-blue gold-embroidered gown gently fans herself with an ivory lace fan on the right side of the canvas, leaving the left third open dark amber velvet drapery. From 1 to 2.5 seconds, the silver-mustached knight from character card CHAR-01 in antique bronze armor and burgundy velvet cape peeks slyly in from the far left edge of the frame and steps completely into the left side of the painting. From 2.5 to 5 seconds, the knight bows gallantly with one hand over his chestplate; the noblewoman raises an amused eyebrow and chuckles gracefully behind her lace fan. Strict classical oil-painting impasto texture, aged canvas varnish, warm candlelight consistency throughout, zero camera motion, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 骑士**必须是从画面最左侧边缘进入**（如果凭空从背景淡入或从右侧进入，串门方向就穿帮了，立刻重抽）；
  - [ ] 与 `S3-A` 并排预览时，骑士的身高比例、银灰八字胡、古铜甲色泽和油画暖色调高度一致；
  - [ ] 两人互动自然幽默，在 Unity 里贴到左右相邻画框上极易引爆弹幕。

---

#### `S3-C` 守门画框夫人 · 常态迎宾询问口令与生动对白（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **绑定角色卡** | **`CHAR-04`（守门画框夫人 · 绯红天鹅绒女管家）** |
| **生成规格** | `1080P / 5s`（`4K 超分` 终稿） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **4K 视频超分（+65 点）** → 小计 ≤ **1,765 点** |
| **建议文件名** | `S3C_GatekeeperLady_TalkIdle_4K.mp4`（Unity 路径：`Assets/Art/Portrait_Video/`） |
| **用途与衔接** | 玩家走近旋转楼梯大厅路口时循环或触发播放，配合配音台词“哟，从东方来的道士交换生？先把歪了的画框摆正再说口令！” |

- **中文提示词（直接复制，配合 `CHAR-04` 角色卡）**：
```text
固定正面平视机位，绝对静止无推拉摇移，模拟一幅华丽活体巴洛克肖像油画的画心区域。画面居中为角色卡CHAR-04中丰腴富态、头戴羽毛卷发、身穿绯红天鹅绒蓬袖古典大礼服的守门画框夫人。她身体微微前倾，好奇地上下打量镜头前的来客，随即抬起一只戴着珍珠手链的圆润手掌优雅地轻摆手势，口型自然张合仿佛在饶有兴致地询问通关口令，眼神灵动、眉毛微扬，最后双手优雅交叉在身前带着期待的微笑注视前方。背景是暗金色古典石拱门与红色流苏丝绒幕布。全程保持浓郁真实的17世纪欧洲古典厚涂油画质感、细腻画布纹与暖金色烛火照明，面部五官清晰稳定不崩坏，无现代物件，无文字。
```
- **English Prompt (Copy-Paste, linked to `CHAR-04`)**:
```text
Completely static straight-on front camera, zero camera motion or zoom, capturing the flat canvas interior of a living Baroque portrait painting. Centered is the plump, expressive gatekeeper lady from character card CHAR-04 with towering auburn curls, ivory feather headpiece, and an opulent crimson velvet Renaissance gown. She leans slightly forward, glancing up and down with lively curiosity at the visitor before her, lifts one graceful hand in an animated conversational gesture, speaks with natural mouth movement as if playfully demanding a password, eyebrows lifted expressively, then folds her hands serenely with an expectant smile. Dark gilded stone arch and tasseled crimson velvet backdrop. Rich 17th-century impasto oil painting brushwork, warm candlelit glow, aged canvas craquelure, stable facial anatomy, no text, no watermarks.
```
- **抽卡验收 & 返工核对**：
  - [ ] 嘴型开合自然、手指数量正常、不出现鬼畜抖脸；
  - [ ] 首尾姿态尽量接近居中微笑，方便在 Unity `VideoPlayer` 里循环播放不生硬跳帧。

---

#### `S3-D` 守门画框夫人 · 惊讶赞叹与挥手放行反应（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **绑定角色卡** | **`CHAR-04`（守门画框夫人 · 绯红天鹅绒女管家）** |
| **生成规格** | `1080P / 5s`（`4K 超分` 终稿） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **4K 视频超分（+65 点）** → 小计 ≤ **1,765 点** |
| **建议文件名** | `S3D_GatekeeperLady_ShockedApprove_4K.mp4`（Unity 路径：`Assets/Art/Portrait_Video/`） |
| **用途与衔接** | 当玩家在 Unity 中用裸手捏合摆正歪斜画框 / 蹲起对接断梯时，触发 `MagicPortraitController` 切入本段反应视频，形成极强的沉浸互动感。 |

- **中文提示词（直接复制，配合 `CHAR-04` 角色卡）**：
```text
固定正面平视机位，严禁任何机位移动，呈现活体古典油画肖像内部。主角为角色卡CHAR-04中身穿绯红天鹅绒蓬袖大礼服的丰腴守门画框夫人。开场瞬间她瞪大双眼、嘴巴微张，双手惊讶地轻捂胸口并身体微向后仰，仿佛刚目睹不可思议的神奇东方道法；第2秒后她的惊讶迅速化作满脸惊喜与赞许，笑逐颜开地轻轻鼓掌两下，随后大方地向左侧优雅挥手做出“请进”的放行手势，并满怀赞赏地颔首微笑。背景为暖烛光照耀下的古典暗金石拱门油画景深。全程严格维持17世纪古典厚涂油画笔触、画布裂纹质感与一致的暖金色光影，面部神态生动连贯，无现代元素，无文字。
```
- **English Prompt (Copy-Paste, linked to `CHAR-04`)**:
```text
Completely static straight-on front camera, zero camera movement, framing the flat interior of a living classical oil painting. Centered is the plump crimson-gowned gatekeeper lady from character card CHAR-04. At the start, her eyes widen in delighted astonishment and her mouth opens in a gasp as she raises both hands to her chest and leans slightly back, reacting to an extraordinary display of magic. After 2 seconds, her shock melts into beaming admiration; she claps twice joyfully and sweeps one arm gracefully to the side in an inviting "please enter" gesture, nodding warmly with a proud smile. Warm candlelit dark gilded arch backdrop. Consistent 17th-century impasto oil painting texture, fine canvas grain and aged varnish throughout, expressive coherent facial animation, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] “惊讶捂胸 → 惊喜鼓掌 → 挥手请进”情绪递进清楚，时长控制在 5 秒内刚好收完动作；
  - [ ] 与 `S3-C` 切换瞬间服装、发饰、背景色温完全统一。

---

### 【S4】魔咒课推门定场（5s = 1 单元｜4K 超分｜预算 1,765 点）
- **全组职责**：对应“第一节：魔咒课（15%）”推门定场，瞬间定调温暖烛光哥特教室氛围，并精准对位 Unity `Scene1_CharmsClass` 中的 **1 位大胡子戴眼镜尖帽教授 + 3～4 名长袍学生 + 桌上白色羽毛**，剪辑切入 Unity 裸手喊“起！”全屋起飞时毫无割裂感。

---

#### `S4-A` 暖烛光哥特魔咒教室推门全景与挥杖氛围（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **4K 视频超分（+65 点）** → 小计 ≤ **1,765 点** |
| **建议文件名** | `S4A_CharmsClassroomEstablish_180_4K.mp4` |
| **空间视差设计** | 近景（1.0–1.5m）：两侧缓缓敞开的厚重哥特雕花橡木门框；中景核心（2.5–4.5m）：3～4 名长袍同学在橡木课桌前专注挥杖对着洁白羽毛念咒；远景焦点（5.5–8m）：温暖烛光讲台上的银须眼镜尖帽老教授正在抬杖示范 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称推门入室视角，机位沿直线极缓匀速向前推进0.6米后平稳定住，零晃动、严禁左右摇镜。前景1.2米处两扇古老的哥特拱形厚重橡木教室大门向左右缓缓敞开，展现出一间极其温暖华丽的古典哥特魔法教室。挑高石拱天花板下悬挂着复古典雅的黄铜吊灯与数十根缓缓悬浮燃烧的暖金色蜡烛，木质书架上塞满皮革精装魔法古籍，课桌上摆放着复古黄铜烛台、高脚杯与洁白鹅毛。正前方3米中景处，4名身穿深炭黑羊毛巫师长袍（配简洁暗红/银灰滚边、无特定徽章）的年轻学生坐在木桌前，正全神贯注地挥动木质魔杖对着桌上的洁白羽毛练习念咒，羽毛只微微颤动并泛起极细微的金色星点。正前方6米高台讲桌后，1位留着蓬松银白大胡子、佩戴复古圆框黄铜眼镜与经典高耸尖顶毡布巫师帽的慈祥老教授正手持魔杖从容示范。浓郁温暖的琥珀烛光、细腻的浮尘丁达尔光束、清晰的三层立体纵深，写实电影级奇幻摄影质感，无文字水印。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person entrance POV, ultra-slow steady forward dolly of 0.6 meters then settling smoothly, zero shake and zero horizontal panning. At 1.2 meters foreground, heavy carved Gothic oak double doors swing gently open to reveal a warm, cozy ancient Gothic magic classroom. High vaulted stone ceilings hold ornate brass lantern chandeliers and dozens of softly hovering lit candles; tall wooden bookshelves overflow with leather-bound grimoires, while wooden desks hold antique brass candleholders, goblets, and white quills. Centered at 3 meters midground, four young robed students wearing dark charcoal wool wizard robes with subtle burgundy and silver trim (no emblems) earnestly flick wooden wands at white feathers resting on their desks, making the feathers merely quiver with tiny golden sparks. At 6 meters behind the lectern stands one venerable silver-bearded magic professor wearing round brass spectacles and a tall pointed felt wizard hat, calmly demonstrating a wand movement. Rich warm amber candlelight, soft floating dust shafts, clean stereoscopic layering, cinematic live-action fantasy realism, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 画面人数必须严格贴合大纲：**1 位胡须眼镜尖帽教授 + 3～4 名学生**（若生成挤满几十人的超大礼堂，切入 Unity 时会露馅，须重抽）；
  - [ ] 教室内包含黄铜吊灯、烛台、高脚杯等元素，完美呼应项目里已下载的 Poly Haven 哥特灯具资产；
  - [ ] 推进速度极缓且方向笔直，VR 观看零眩晕。

---

### 【S5】黑魔法防御课礼堂定场（5s = 1 单元｜4K 超分｜预算 1,765 点）
- **全组职责**：对应“第二节：黑魔法防御课（25%）”冷调变景定场。注意本关在 Unity 中**复用关卡 1 的同一座哥特大厅壳体**（撤掉课桌改为长条决斗台 + 切换冷蓝暗调灯光与体积雾），因此提示词特意维持相似的哥特拱顶比例，只把氛围转为肃杀压迫的冷蓝暗影与丁达尔雾气。

---

#### `S5-A` 冷蓝暗调哥特决斗大礼堂与体积雾压迫感全景（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **4K 视频超分（+65 点）** → 小计 ≤ **1,765 点** |
| **建议文件名** | `S5A_DefenseDuelingHall_180_4K.mp4` |
| **空间视差设计** | 近景（1.2–2.0m）：冷石地面与决斗长台前缘微弱符文边线；中景核心（3.0–6.0m）：居中延伸的深色石木决斗高台，银蓝冷月光束斜切穿过低空流动的体积薄雾；远景（7–18m）：高耸哥特彩窗、肃立的暗影长袍身影与冷冽铁艺吊灯 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称沉浸定场镜头，固定平视机位或极缓向前推进0.3米，稳如三脚架，零抖动。置身于一座氛围肃杀、极具戏剧张力的冷蓝暗调哥特魔法决斗大礼堂。高耸的深灰色哥特石拱大厅内，原本的课桌已全部撤空，正前方2至10米处是一座笔直延伸的暗橡木与青石材质狭长决斗高台，台面边缘微弱泛着冷冽反光。高处尖拱彩窗倾泻下数道清冷凌厉的月白色与深海蓝丁达尔体积光柱，低矮的银蓝色薄雾如流水般贴着决斗台与冰冷石地板缓缓弥漫流动。决斗台远端约6米阴影与逆光交界处，一名身着剪裁利落深色巫师长袍的傲娇金发学生正手持魔杖侧身蓄势，旁边高台上戴尖帽的教授神情肃穆背手而立，周围点缀着微弱幽蓝火焰的古老铁艺吊灯。强烈的冷暗对比光影、厚重空气体积感、清晰的前中远180度立体纵深，好莱坞奇幻大片摄影写实质感，无文字水印。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person establishing shot, locked-off eye-level camera with at most a whisper-slow 0.3-meter forward creep, rock-steady with zero shake. Standing inside a dramatic, moody Gothic magic dueling hall bathed in cool dark-blue shadows. Beneath soaring dark-gray stone vaults, classroom desks are gone; stretching straight ahead from 2 to 10 meters is a long elevated dark oak and slate dueling stage with subtle polished reflections. Piercing shafts of silver-blue moonlight cut diagonally from tall arched windows through thick volumetric fog drifting slowly along the stone floor and stage surface. Near the far end of the dueling platform at 6 meters in dramatic rim lighting, an aristocratic platinum-blonde rival student in a tailored dark wizard robe stands poised with a raised wand, while the pointed-hat professor watches gravely beside wrought-iron chandeliers burning with faint pale-blue flames. High-contrast cool cinematic lighting, heavy atmospheric depth, crisp stereoscopic layering, live-action dark fantasy realism, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 色调必须明显区别于 `S4` 的暖金色——整体呈**冷深蓝 + 银白体积光柱**，一秒建立决斗压迫感；
  - [ ] 决斗台正对中心线延伸，直接对齐 Unity `Scene2_DefenseDuel` 的玩家站位与对手方向；
  - [ ] 人物位于中远景 5～7m 逆光剪影氛围区，避免 AI 远景人脸细节崩坏。

---

### 【S6】室外飞行课起飞全景（15s = 3 单元｜8K 超分｜预算 5,880 点）
- **全组职责**：对应“第三节：室外飞行课（20%）”室外大场面定场与高空云海震撼，彻底弥补 Unity 单人搭不出庞大古堡全景与连绵山谷云海的局限，并与已入库的 Poly Haven 4K 落日天空球（`belfast_sunset_puresky_4k.hdr`）保持完美的**琥珀落日金 + 紫红暮云**统一色温！
- **衔接策略**：`S6-A` 走出城堡石拱门豁然开朗看日落云海与尖顶塔楼群 → `S6-B` 扫帚同学们在古堡空中竞速球场整齐腾空升起 → `S6-C` 高空穿梭尖塔与金色光环竞速赛道俯瞰（直接无缝切入 Unity `Scene3_FlyingClass` 脚踩本命飞剑压弯夺金色飞球）。

---

#### `S6-A` 落日云海与哥特古堡尖顶群豁然开朗全景（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S6A_SunsetCastleSpireVista_180_8K.mp4` |
| **空间视差设计** | 近景（1.5m）：古堡石草坪边缘与飘动彩旗柱；中景（5–18m）：开阔悬崖草地训练场与高耸鎏金圆环门柱；远景（25–150m+）：沐浴在晚霞中的壮丽哥特城堡尖塔群与翻涌的琥珀色壮阔云海 |

- **中文提示词（直接复制）**：
```text
180度VR立体全景第一人称视角，固定平视机位伴随极缓平滑向前微推0.4米，绝对平稳零抖动。黄昏日落时分，站在悬崖之巅的西方哥特魔法古堡室外草坪飞行训练场上，眼前豁然开朗。前景1.5米处是微风轻拂的青绿草坪边缘与一根挂着暗金酒红丝绸旌旗的古老石柱。中景6至20米是宽阔的露天古堡飞行球场，远处矗立着三座高耸典雅的黄铜鎏金圆环竞速门柱。远景25米至极远处，壮丽巍峨的哥特石砌城堡尖顶塔楼群与连绵飞扶壁沐浴在灿烂的夕阳余晖中，脚下峡谷间翻涌着无边无际的金色与暮紫色壮阔云海。炽热的落日低悬在天际线，整片天空呈现出温暖的琥珀金、橘红与紫罗兰晚霞层次，柔和晚风吹动草叶与远方飘扬的旗帜，几只飞鸟掠过塔尖。史诗级电影实拍广角写实质感，极致通透的8K级建筑与云海纵深细节，180度左右边缘开阔舒适无畸变，无文字水印。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person wide vista, ultra-steady eye-level camera with a gentle 0.4-meter forward glide, zero shake or tilt. Golden hour sunset standing on a clifftop grass flying training lawn beside an ancient Western Gothic magic castle. Foreground at 1.5 meters features wind-brushed emerald grass edge and a weathered stone banner pillar with a fluttering crimson-and-gold silk pennant. Midground from 6 to 20 meters opens onto an expansive open-air aerial racing stadium with three tall ornate gilded brass hoop towers. Beyond 25 meters into vast distance, majestic Gothic stone castle spires, turrets, and flying buttresses glow in warm sunset light above a boundless rolling sea of amber and twilight-violet clouds filling the valley below. Glowing sunset sky rich with burnt orange, warm gold, and lavender hues; distant birds glide past the spires. Epic photorealistic IMAX-grade cinematography, breathtaking 180-degree stereoscopic depth, crisp architectural stonework, clean horizons, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 晚霞色温务必呈现**琥珀金 + 暖橘 + 紫灰暮云**，直接匹配 Unity `belfast_sunset_puresky_4k.hdr`；
  - [ ] 地平线完全水平（严禁倾斜，防 VR 眩晕）；
  - [ ] 哥特尖塔与云海层次通透，能充分展现双眼 8K 清晰度卖点。

---

#### `S6-B` 扫帚同学们在古堡球场腾空起飞（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S6B_BroomstickLiftoff_180_8K.mp4` |
| **空间视差设计** | 近景（1.5m）：草坪地面与被气浪掀起的细碎草叶微光；核心主体（3.0–6.5m）：4～5 名黑袍同学骑乘复古木质飞天扫帚齐刷刷离地升空，长袍衣摆迎风猎猎翻飞；远景（15–60m）：夕阳下的古堡塔楼与高空竞速门环 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称沉浸视角，固定平视机位稳如三脚架，绝不仰头甩镜。黄昏夕阳笼罩的哥特古堡室外飞行草坪球场，延续琥珀金与暮紫云海晚霞光照。在正前方3.5至7米中景草坪上，5名身穿深炭黑羊毛巫师长袍与飘逸披风的年轻学生整齐跨坐上古老的手工雕刻木质飞天扫帚。随着一声无形号令，他们同时双脚轻蹬草地，伴随着草叶飞扬与温暖逆光尘埃，5名学生骑着飞天扫帚流畅优雅地垂直升空至3至6米半空，随后轻轻压低扫帚前端，呈弧线朝着右前方高耸的古堡尖塔与鎏金空中竞速圆环呼啸加速飞去，长袍衣摆在金色夕阳逆光下猎猎飘动。电影级真实写实摄影质感，人物与扫帚物理比例严谨自然，清晰的近中远立体纵深，无快速镜头移动，无文字。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person POV, locked-off eye-level camera with tripod stability, no upward whip pan. On the sunset-lit Gothic castle clifftop grass stadium under warm amber-gold and twilight-purple clouds. Centered at 3.5 to 7 meters across the lawn, five young students in dark charcoal wool wizard robes and flowing cloaks mount antique hand-carved wooden flying broomsticks. In unison, they push off the turf—kicking up sunlit grass blades and golden dust—and smoothly rise 3 to 6 meters into the evening air before leaning forward and accelerating gracefully along an arc toward the distant gilded aerial hoops and castle spires, robes billowing dramatically in golden rim light. Photorealistic live-action fantasy cinematography, coherent human and broomstick proportions, crisp stereoscopic parallax, no camera shake, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] 学生与扫帚的起飞轨迹流畅连贯，不出现人物悬空脱离扫帚或肢体扭曲；
  - [ ] 5 名同学离地高度在 3～6m 仍处于 180° 舒适平视视野内，无需剧烈仰头；
  - [ ] 画面完美引出主角下一秒在 Unity 里“双手摊平召唤东方本命飞剑”的霸气反差！

---

#### `S6-C` 云海尖塔高空巡航与金色飞球划过全景（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S6C_AerialSpireFlightOrb_180_8K.mp4` |
| **空间视差设计** | 运镜特别保护：**保持绝对水平视野平稳匀速前滑**（零俯仰、零侧滚，防高空 VR 眩晕）；中景（3–10m）：一颗璀璨的机械金翼飞球拖曳星光在前方灵巧划弧；远景（15–100m）：两侧宏伟哥特尖塔与翻腾落日云海平稳后退 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称高空平稳飞行视角，镜头始终保持绝对水平、极度丝滑匀速向前飞行，严禁左右翻滚、剧烈晃动或急速转向（防眩晕航拍轨道）。置身于黄昏哥特魔法古堡高空云海之上，两侧15至30米处巍峨古老的哥特石砌尖顶塔楼、飞扶壁与高耸鎏金圆环门柱在温暖夕阳中平稳掠过，脚下深处是灿烂翻涌的金色与紫红暮色云海。正前方3至8米中景空中，一颗核桃大小、工艺极其精致的机械金翼飞球扇动着一对细密闪烁的半透明黄金机械羽翼，划出一条优美璀璨的金色星尘流光弧线灵巧领飞；右后方远景约12米处可见两名骑着飞天扫帚的黑袍学生紧追其后。空气中流淌着温暖的夕阳丁达尔光晕与极轻微的气流光丝，史诗级电影写实画质，极致清晰的180度立体空间层次，无文字水印。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person steady aerial flight POV, perfectly level horizon, ultra-smooth constant-velocity forward glide with zero camera roll, zero shake, and no abrupt turns (VR comfort motion). Soaring high above a sea of sunset clouds around a colossal Gothic magic castle; at 15 to 30 meters to left and right, ancient carved stone spires, flying buttresses, and tall gilded aerial hoop towers glide steadily past while boundless amber and twilight-violet clouds billow far below. Centered 3 to 8 meters ahead in clear stereoscopic view, a walnut-sized ornate golden mechanical orb flutters delicate shimmering golden filigree wings, darting gracefully along a gentle luminous stardust arc; at 12 meters to the right rear, two dark-robed students on flying broomsticks give chase. Warm sunset volumetric sunbeams, subtle golden wind streaks, IMAX-level photorealism, breathtaking depth, no text.
```
- **抽卡验收 & 返工核对**：
  - [ ] **防晕核心检查**：戴头显预览时地平线必须绝对水平、前进速度平稳不骤停骤加速；
  - [ ] 金色机械飞球在前方 3～8m 位置明确且拖尾优雅，完美衔接 Unity 飞行课的“追逐 + 42cm 磁吸抓球”高潮！

---

### 【S7】结尾回归现实（10s = 2 单元｜8K 超分｜预算 3,920 点）
- **全组职责**：对应“第三节结尾回归 + 过渡至创作思路（20%）”，完成整部作品的情感闭环——下课铃声响起，盖满 **3 枚醒目金红 S 级印章** 的羊皮纸成绩单在夕阳古堡中化光飞走，整个宏伟魔法世界如光幕粒子般温柔消散，无缝回到开场的现代温暖书房。

---

#### `S7-A` 盖满三枚金红 S 级印章的成绩单发光升空（5s）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S7A_ThreeSSealsAscend_180_8K.mp4` |
| **空间视差设计** | 核心主体（1.6–2.8m 正中）：悬浮的精致复古羊皮纸成绩单，并排三枚璀璨金红火漆/朱印“S”章亮起光芒；背景（5–40m）：夕阳余晖下的哥特古堡钟楼与落日云海 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称视角，固定平视机位稳如三脚架，无抖动与旋转。黄昏柔和金光洒满哥特魔法学院的古老石砌庭院与远处尖顶钟楼，仿佛悠扬的下课钟声在晚风中回荡。正前方1.7米正中心半空中，一张厚重复古、饰有烫金花边的古老羊皮纸成绩单优雅悬浮，纸面横向整齐盖着三枚清晰醒目、散发温暖炽烈光晕的金红色古典火漆印章，每枚印章中央都雕刻着立体华丽的金色字母“S”。第2秒起，三枚金红S印章同时绽放出温暖璀璨的金色流光与漫天星尘，整张羊皮纸成绩单轻轻卷起，化作一道温暖辉煌的金色流光光带，优美地向正前方高远的夕阳天际线缓缓盘旋飞升，留下一片如梦似幻、缓缓漂浮的金色光羽与微尘。温暖动人的电影级奇幻收尾质感，极致清晰的三层立体纵深，无手部穿帮，无多余水印。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person POV, locked-off eye-level camera, zero shake or rotation. Warm golden twilight bathes the ancient Gothic stone courtyard and distant bell tower as if a resonant school bell echoes in the evening breeze. Hovering effortlessly dead center at 1.7 meters ahead, a thick antique gold-bordered parchment report card displays three crisp, radiant crimson-and-gold embossed wax seals arranged horizontally, each gleaming with an ornate sculpted golden letter "S". Starting at 2 seconds, all three crimson-gold S seals flare with luminous warm magic, showering sparkling golden stardust as the parchment gently curls and transforms into a graceful ribbon of glowing golden light, soaring smoothly upward toward the distant sunset horizon and leaving shimmering golden motes drifting in the air. Heartwarming feature-film fantasy finale, ultra-sharp stereoscopic depth, no hands in frame, no watermarks.
```
- **抽卡验收 & 返工核对**：
  - [ ] 3 枚金红印章清晰成排且辨识度高（哪怕字母“S”略有装饰化，只要 3 枚红金发光印章形状饱满即可；若印章畸变成 4 个或乱码涂抹则重抽）；
  - [ ] 化光飞向远方的金色粒子流连贯唯美，方便无缝接 `S7-B` 的全空间光幕溶解。

---

#### `S7-B` 魔法世界化光消散回归现代现实书房（5s｜首尾呼应）
| 参数项 | 配置值 |
| :--- | :--- |
| **生成规格** | `1080P / 5s`（Seedance Space 2.5，180° 3D） |
| **抽卡上限** | ≤ 4 次（预估 ≤ 1,700 点） |
| **终稿超分** | **8K 视频超分（+260 点）** → 小计 ≤ **1,960 点** |
| **建议文件名** | `S7B_MagicDissolveToReality_180_8K.mp4` |
| **空间视差设计** | 空间转场核心：保持完全一致的平视静态机位，让前景→中景→远景的哥特石拱与夕阳云海逐层化作温润金色细沙光尘飘散，平滑显露出与 `S1-A` 首尾呼应的夜晚现代温馨书房与书桌台灯 |

- **中文提示词（直接复制）**：
```text
180度VR立体第一人称沉浸转场镜头，固定平视机位绝对静止，零抖动、零旋转。画面开场置身于黄昏夕阳余晖与漫天金色漂浮星尘中的哥特魔法古堡石拱廊与落日云海。第1秒至第3.5秒，一阵温暖的金色星光波纹从画面正中心柔和地向180度四周空间扩散，宏伟的哥特石柱、古堡尖塔与晚霞云海如轻盈的金色光幕和细密星沙般由近及远温柔消散飘飞。随着魔法世界化作流光缓缓褪去，后方逐渐清晰浮现出与开场一致的安静现代中国创作者书房夜晚实景——前景1米处深胡桃木书桌、温暖柔和的护眼台灯、整洁的电脑桌面与窗外宁静深蓝的都市夜空。第4秒至第5秒，最后一缕细微的金色魔法微尘在书桌台灯暖光下轻轻熄灭，现实世界彻底凝实清晰，留下意犹未尽的梦幻余韵。电影级无缝空间融合特效，丝滑自然不突兀，180度舒适立体景深，无文字水印。
```
- **English Prompt (Copy-Paste)**:
```text
180-degree stereoscopic VR first-person spatial transition shot, completely locked-off eye-level camera with zero shake or rotation. Opening inside the sunset-lit Gothic magic castle stone archway overlooking golden clouds filled with floating stardust. From 1 to 3.5 seconds, a gentle ripple of warm golden light expands outward from dead center across the full 180-degree space; the grand Gothic stone arches, distant castle spires, and glowing clouds gracefully dissolve into swirling ribbons of delicate golden light-dust and drifting embers. As the magical realm fades away like translucent silk, it seamlessly reveals the quiet modern creator's study room at night matching the opening scene—foreground walnut desk at 1 meter, warm amber desk lamp, tidy desk setup, and calm deep-blue night sky outside the window. From 4 to 5 seconds, the final few golden sparks softly fade beneath the warm desk lamp as reality becomes completely solid and crisp. Seamless cinematic VFX morph, soothing stereoscopic depth transition, no text, no watermarks.
```
- **抽卡验收 & 返工核对**：
  - [ ] 空间消散是从“哥特城堡 → 金色粒子光幕 → 现代书房”的自然过渡，而非生硬的黑屏硬切；
  - [ ] 结尾显露的书房木桌与暖台灯色调尽量贴近 `S1-A` 开场书房，形成电影级“梦回现实”首尾闭环，顺滑切出真人摘下 PICO Space Pro 的“创作思路”口播！

---

## 六、S8 机动池管理与 2D 转 3D 立体测试建议（4,810 ～ 9,810 点）

### 1. 6 次重点镜头返工抽卡（2,550 点）优先倾斜顺序
按技术复杂度与全片视觉权重，若常规 4 次抽卡未出神图，按以下优先级动用 S8 返工额度：
1. **第一优先 · `S1-C` 烧信撕开墙面传送门**（全片前 15 秒留存核心，决定观众是否继续看下去）；
2. **第二优先 · `S3-A` + `S3-B` 串门壁画双联组**（必须严丝合缝左出右进，且机位绝对纹丝不动）；
3. **第三优先 · `S7-B` 魔法世界溶解回现实书房**（全片高情绪闭环）；
4. **第四优先 · `S6-C` 云海高空飞球巡航**（VR 水平防晕门槛最高，若带轻微倾斜必须返工）。

### 2. 机动余额（2,260 ～ 7,260 点）的高价值玩法
- **角色卡精修定妆**：为 `CHAR-01` ～ `CHAR-04` 多备 1～2 轮选型，确保 4 位油画人物画风像出自同一位 17 世纪画师之手。
- **2D 转 3D 立体测试**：可将开场实拍的“真人书房窗外猫头鹰实景照片”或“高清中文烫金魔法信静帧”投入 PICO Story Studio 的 **2D 转 3D** 节点测试，用于低成本补充 180° 立体特写空镜，并顺手作为“创作思路”中展示平台多元能力的加分素材！

---

## 七、PICO Story Studio 节点画布排布 & 「创作思路（20%）」幕后录屏实战指南

> **为什么专门排版画布？** 正片「三、创作思路与制作揭秘（20%）」需要展示真实的 `story.picoxr.com` 节点式画布录屏。如果画布一团乱麻，观众看不懂工作流；按下方 **三栏工业化排布** 搭好后，哪怕只扫过 5 秒录屏，科技区观众也会一眼看懂“角色卡一致性 + 1080P 低成本抽卡对比 + 仅终稿 4K/8K 超分”的硬核省钱逻辑！

### 1. 节点画布标准三栏排版结构
```mermaid
flowchart LR
    subgraph Col1["左栏：角色卡与美术锚点区（定型）"]
        C1["角色卡 CHAR-01\n古典油画骑士"]
        C2["角色卡 CHAR-03\n巴洛克贵族夫人"]
        C3["角色卡 CHAR-04\n守门画框夫人"]
        C4["风格锚点参考图\n暖烛光/冷蓝雾/落日云海"]
    end

    subgraph Col2["中栏：1080P 低成本抽卡对比区（425点/次）"]
        D1["S3-A 抽卡 #1 (弃)"]
        D2["S3-A 抽卡 #2 ★精选"]
        D3["S3-B 抽卡 #1 ★精选"]
        D4["S1-C 烧信门洞 #1~#3 ★精选"]
    end

    subgraph Col3["右栏：精选终稿视频超分输出链（仅终稿）"]
        U1["4K 超分 (+65点)\nS3-A / S3-B / S4 / S5"]
        U2["8K 超分 (+260点)\nS1 / S2 / S6 / S7"]
        U3["头显 Story App 实看验片\n导出 / 录屏进剪辑与 Unity"]
    end

    C1 --> D1
    C1 --> D2
    C1 --> D3
    C2 --> D3
    C4 --> D4
    D2 --> U1
    D3 --> U1
    D4 --> U2
    U1 --> U3
    U2 --> U3
```

### 2. 「创作思路（20%）」4 段高能幕后录屏拍摄清单（建议 1080P/4K 60fps 录屏）
| 录屏编号 | 录屏操作内容（每段 6～8 秒） | 对应口播同步点 | 视觉爽点 / 卖点 |
| :---: | :--- | :--- | :--- |
| **B-Roll 1** | 鼠标从左向右缓慢平移整个 PICO Story Studio 节点画布全景，展示井然有序的三栏节点连线 | “换做以前，一个人想搭出宏伟旋转楼梯、会串门的油画和高空古堡完全不敢想——好在这次有了 PICO Story Studio（Seedance Space 2.5）。” | 一眼建立“单人小型工业化 AI 管线”的专业信任感 |
| **B-Roll 2** | 放大左栏 `CHAR-01` 骑士与 `CHAR-04` 守门夫人角色卡，顺着连线滑到 `S3-A`/`S3-B` 视频预览，并排播放“左框溜出、右框钻入” | “用角色卡把人物画风和五官锁死，生成旋转楼梯里会动、会说话、甚至会跨框串门的魔法油画和守门画框夫人。” | 直观实锤 Seedance 角色卡一致性，零 3D 恐怖谷 |
| **B-Roll 3** | 框选中栏 3 条 `1080P（425点）` 抽卡分支，特写鼠标只把标星最佳那一条连进右栏 `8K 视频超分（260点）` 节点 | “教大家一个省一半预算的实战技巧：千万别直接盲抽 4K，先用 1080P 抽卡挑出最好的一条，最后只对终稿跑 4K 或 8K 超分！” | 科技区最爱干货秘籍，顺带自然露出 8K 超清能力 |
| **B-Roll 4** | 实拍真人戴上 **PICO Space Pro**，画中画同步展示头显 `Story` App 里的 180° 立体旋转楼梯预览，再切到 Unity 编辑器里的 26 关节裸手骨架与八卦特效 | “大场面和动态油画交给 PICO Story Studio，真正能上手捏合画符、御剑抓球的部分交给 Unity 实机裸手交互。” | 坦诚透明的双引擎分工，硬核观众零质疑、好感度拉满 |

---

## 八、超分前终极 VR 验片 Checklist（每条终稿必过 5 关）

在 PICO Story Studio 点击 **`4K（65点）`** 或 **`8K（260点）`** 超分前，必须戴上 **PICO Space Pro** 打开 **`Story`（v1.0.3）** 过完以下 5 项，全部勾选后再付超分点数：

1. **双目舒适度（零斗鸡眼）**：核心主体位于 1.5–4.0m 舒适视差带，无任何物体突然贴脸 `< 0.8m` 导致双眼无法合焦。
2. **地平线与防晕检查**：全片 5 秒内无突发急转、无画面侧倾滚转（Dutch tilt）、无剧烈手持抖动；静态镜头（`S1-A`/`S1-B`/`S3` 全部）画面锁死纹丝不动。
3. **物理与结构完整性**：石梯转动不软化变形、猫头鹰双翼与魔杖不变弯、油画人物手指与五官在动作中保持稳定、火焰与烟雾无贴图切边。
4. **商单合规清零复查**：画面中未意外生成受版权保护的校徽/院徽文字、无莫名英文水印、无现代杂物穿帮进古堡场景。
5. **剪辑/Unity 衔接对位**：色温与相邻 Unity 场景匹配（`S4` 暖金、`S5` 冷蓝、`S6` 琥珀落日、`S3-A/B` 出入画边缘与 `0.45s` 错帧完美对齐）。
