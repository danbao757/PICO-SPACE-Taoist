using System.Collections;
using UnityEngine;
using UnityEngine.XR;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TaoistMagicAcademy.Intro
{
    // Head direction is measured in the levelled space established on entry.
    // The two sides may be visited in either order. A fast pass through centre
    // or turning all the way round the back must not start the shot.
    public sealed class HallLookAround
    {
        private const float SideAngle = 30f, CentreAngle = 10f;
        private float leftTime, rightTime, centredTime;
        private bool left, right;
        public bool Both => left && right;
        public string Hint => Both ? (centredTime > 0 ? "" : "回看正前方") :
            left ? "再向右看看" : right ? "再向左看看" : "左右看看";

        public bool Sample(Vector3 forward, float dt)
        {
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            bool valid = forward.sqrMagnitude > .5f && Mathf.Abs(forward.y) < .82f && Mathf.Abs(yaw) < 110f;
            leftTime = valid && yaw <= -SideAngle ? leftTime + dt : 0;
            rightTime = valid && yaw >= SideAngle ? rightTime + dt : 0;
            left |= leftTime >= .10f;
            right |= rightTime >= .10f;
            bool centred = valid && Mathf.Abs(yaw) <= CentreAngle && Mathf.Abs(forward.y) < .45f;
            centredTime = Both && centred ? centredTime + dt : 0f;
            return centredTime >= .35f;
        }
    }

    // One down/up cycle in headset tracking space. The tracking origin can be
    // the floor or the eyes, so only relative travel counts.
    public sealed class HallSquat
    {
        private bool initialised;
        private float previous, filtered, standing, lowest, downTime, lost;
        public bool Down { get; private set; }
        public float Rise { get; private set; }

        public bool Sample(float height, Quaternion orientation, float dt, bool tracked)
        {
            if (!tracked || !float.IsFinite(height))
            {
                lost += dt;
                if (lost > .25f) { initialised = Down = false; Rise = 0; }
                return false;
            }
            // Approximate the pivot below and behind the eyes to discount a nod.
            float y = height - .09f * (orientation * Vector3.forward).y
                + .07f * (1f - (orientation * Vector3.up).y);
            bool jump = Mathf.Abs(y - previous) > Mathf.Max(.16f, 2.8f * (dt + lost));
            previous = y;
            lost = 0;
            if (!initialised || jump || dt > .35f)
            {
                initialised = true;
                standing = filtered = y;
                Down = false;
                Rise = 0;
                downTime = 0;
                return false;
            }
            filtered = Mathf.Lerp(filtered, y, 1f - Mathf.Exp(-dt / .032f));
            if (!Down)
            {
                // Recover immediately if the prompt appeared while the player was leaning.
                standing = Mathf.Max(filtered, standing - .006f * dt);
                float drop = standing - filtered;
                downTime = drop > .065f ? downTime + Mathf.Min(dt, .04f) : 0;
                if (drop >= .105f && downTime >= .065f)
                {
                    Down = true;
                    Rise = 0;
                    lowest = filtered;
                }
                return false;
            }
            lowest = Mathf.Min(lowest, filtered);
            Rise = Mathf.InverseLerp(lowest,standing,filtered);
            // Accept a clear rise from the actual low point without requiring the
            // player to reproduce the exact starting posture.
            if (filtered - lowest < (standing - lowest) * .62f) return false;
            Down = false;
            standing = filtered;
            downTime = 0;
            return true;
        }
    }

    /// <summary>环顾中庭，播放一镜到底的楼梯和画像，再交给玩家挂画。</summary>
    public sealed class HallStoryDirector : MonoBehaviour
    {
        public const string ArrivalShot = "HallArrival";
        public DragonOpening Dragon { get; private set; }
        public bool InArrival { get; private set; } = true;
        public bool LookingAround { get; private set; }
        private Texture2D landing;
        private RotatingStaircaseHallController hall;
        private StoryPlayback story;
        private Transform Head => story.Head;
        private TaoistHandPoseDetector Hands => hall.Hands;
        private Transform count;
        private HallGallery wall;
        private Material hookOutline;
        private AudioSource frameClick;
        private MagicPortraitController elizabeth, earl;
        private bool assist;
        private readonly HallSquat squat = new HallSquat();
        private PortraitSpell.Cast cast;
        public bool PortraitHung { get; private set; }
        public bool PalmHung => cast == PortraitSpell.Cast.Palm;
        public bool PinchHung => cast == PortraitSpell.Cast.Pinch;
        public bool AssistedHang => cast == PortraitSpell.Cast.Timeout;
        public bool WokeEarl { get; private set; }
        public bool HelpedStairs { get; private set; }
        private bool Pinching => Hands != null && ((Hands.IsLeftHandTracked && Hands.IsLeftPinching) ||
                                                   (Hands.IsRightHandTracked && Hands.IsRightPinching));

        public IEnumerator Run(StoryPlayback player)
        {
            story = player;
            hall = FindAnyObjectByType<RotatingStaircaseHallController>();
            if (hall == null || hall.HallRoot == null || hall.Bus == null || Head == null)
            {
                Debug.LogError("[大厅] 旋转楼梯控制器、楼梯、触发器或相机缺失。");
                yield break;
            }
            hall.BeginStory();
            hall.Bus.OnActionTriggered += InputAction;
            hall.HallRoot.gameObject.SetActive(false);
            yield return Intro();
            InArrival = false;
            yield return Gallery();
            yield return ExitHall();
            hall.Bus.OnActionTriggered -= InputAction;
        }

        private void OnDestroy()
        {
            Dragon?.Dispose();
            if (hookOutline) Destroy(hookOutline);
            if (hall != null && hall.Bus != null) hall.Bus.OnActionTriggered -= InputAction;
        }

        private void InputAction(ShotAction action, string source)
        {
            if (Dragon != null && Dragon.Active)
            {
                if (action == ShotAction.PalmPush && source != "Gesture") Dragon.Press();
                return;
            }
            // 面板和键盘是拍摄时的替代操作。真人伸手产生的推掌不可误过挂画、换画。
            if (action == ShotAction.PalmPush && source != "Gesture") assist = true;
        }

        private IEnumerator Intro()
        {
            var landingRequest = Resources.LoadAsync<Texture2D>("StoryProps/HallLanding");
            yield return StoryFlow.AlignHallView(Head);
#if UNITY_EDITOR
            if (!XRSettings.isDeviceActive && Head.TryGetComponent<Camera>(out var lens))
                lens.fieldOfView = Mathf.Max(lens.fieldOfView, 82f);
#endif
            if (story.Has(DragonOpening.Shot))
            {
                Dragon = new DragonOpening();
                yield return Dragon.Run(story, Hands);
            }
            if (!story.Has(ArrivalShot) || !story.HoldPoster(ArrivalShot))
            {
                Debug.LogError("[大厅] 缺少旋转楼梯开场或首帧，请检查 StoryCatalog。");
                yield return story.Fade(false);
                yield break;
            }
            story.SetHallLighting();
#if UNITY_EDITOR
            bool desktop = !UnityEngine.XR.XRSettings.isDeviceActive;
            var initial = Head.rotation;
            float previewYaw = 0f, turnSpeed = 0f;
#endif
            yield return story.Fade(false, .18f);
            StoryAudio.PlayVoice("V00_WorldBroadcast");
            var look = new HallLookAround();
            float quietUntil = Time.unscaledTime + 3.5f;
            LookingAround = true;
            while (true)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
#if UNITY_EDITOR
                if (desktop)
                {
#if ENABLE_INPUT_SYSTEM
                    bool left = Keyboard.current?.leftArrowKey.isPressed == true;
                    bool right = Keyboard.current?.rightArrowKey.isPressed == true;
#else
                    bool left = Input.GetKey(KeyCode.LeftArrow);
                    bool right = Input.GetKey(KeyCode.RightArrow);
#endif
                    float target = left == right ? 0 : left ? -40f : 40f;
                    previewYaw = Mathf.SmoothDamp(previewYaw, target, ref turnSpeed, .22f, 90f, dt);
                    Head.rotation = Quaternion.AngleAxis(previewYaw, Vector3.up) * initial;
                }
#endif
                Vector3 forward = Head.forward;
                if (UnityEngine.XR.XRSettings.isDeviceActive)
                {
                    var headset = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
                    if (headset.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked) && !tracked)
                        forward = Vector3.zero;
                }
                if (look.Sample(forward, dt)) break;
                string prompt = Time.unscaledTime < quietUntil ? "" : look.Hint;
#if UNITY_EDITOR
                if (desktop && prompt.Length > 0)
                    prompt = look.Both ? "松键回正" : "按 ← → 环顾";
#endif
                if (story.Prompt != prompt) story.Hint(prompt);
                yield return null;
            }
            LookingAround = false;
            story.Hint("");
            // The film carries the footsteps, left pan and both voices. No XR camera animation.
            yield return story.Play(ArrivalShot);
            if (!landingRequest.isDone) yield return landingRequest;
            landing = landingRequest.asset as Texture2D;
        }

        private IEnumerator Receive(string prompt)
        {
            assist = false;
            story.Hint(prompt);
            float start = Time.time;
            bool open = !Pinching;
            bool wasReaching = Hands && ((Hands.IsRightHandTracked && Reached(Hands.RightPalmPose)) ||
                                         (Hands.IsLeftHandTracked && Reached(Hands.LeftPalmPose)));
            while (!assist)
            {
                open |= !Pinching;
                bool reaching = Hands && ((Hands.IsRightHandTracked && Reached(Hands.RightPalmPose)) ||
                                          (Hands.IsLeftHandTracked && Reached(Hands.LeftPalmPose)));
                if ((open && Pinching) || (reaching && (!wasReaching || Time.time - start > 1.25f))) break;
                wasReaching = reaching;
                yield return null;
            }
            if (Hands && Hands.IsRightHandTracked) HandMagic.Burst(Hands.RightPalmPose.position);
            else if (Hands && Hands.IsLeftHandTracked) HandMagic.Burst(Hands.LeftPalmPose.position);
            story.Hint("");
        }

        private bool Reached(Pose palm)
        {
            var offset = Head.InverseTransformPoint(palm.position);
            return Mathf.Abs(offset.x) < .32f && offset.y > -.36f && offset.y < .15f && offset.z > .40f;
        }

        private IEnumerator Gallery()
        {
            var env = hall.HallRoot;
            env.position = new Vector3(Head.position.x, 0, Head.position.z);
            // 画中两人已在影片结尾说过话。留住此时的栏杆、灯光和墙面。
            if (story.HoldTail(ArrivalShot, landing) || (story.Visible && story.ShotId == ArrivalShot))
            {
                foreach (Transform child in env)
                    child.gameObject.SetActive(child.name == "MagicPortraits" || child.name == "TutorialInteractions");
            }
            else story.Hide();
            env.gameObject.SetActive(true);
            // 校准场景内原有灯具，避免在镀金画框上留下白色过曝反射。
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Lighting") continue;
                foreach (var light in root.GetComponentsInChildren<Light>())
                {
                    light.intensity *= light.type == LightType.Point ? .16f : .48f;
                    light.color = new Color(1, .74f, .49f);
                    light.shadows = LightShadows.None;
                }
            }
            RenderSettings.ambientLight = new Color(.22f, .15f, .105f);
            Transform gallery = env.Find("MagicPortraits");
            var pedestal = env.Find("TutorialInteractions/TutorialPropPedestal");
            if (pedestal != null) pedestal.gameObject.SetActive(false);
            count = env.Find("MagicPortraits/DecorFrame_Hanging03");
            if (count == null) count = env.Find("MagicPortraits/DecorFrame_Hanging03_Fallback");
            if (count != null) count.gameObject.SetActive(false);
            if (hall.Frame != null) hall.Frame.gameObject.SetActive(false);
            if (hall.Gatekeeper != null) hall.Gatekeeper.transform.parent.gameObject.SetActive(false);

            if (hall.Visitor != null) hall.Visitor.transform.parent.gameObject.SetActive(false);
            if (hall.Host != null) hall.Host.transform.parent.gameObject.SetActive(false);
            PrepareSmallFrames();
            wall = gallery.gameObject.AddComponent<HallGallery>();
            wall.Place(Head, story.Tail(ArrivalShot), hall, count);
            hall.Gatekeeper?.SetPoster(story.Poster("LadyIdle"));
            earl?.SetPoster(story.Poster("CountSleep"));
            elizabeth?.SetPoster(story.Poster("ElizabethHint"));
            if (hall.Gatekeeper) wall.Bind(hall.Gatekeeper.transform.parent);
            wall.Bind(count);
            wall.Bind(hall.Frame);
            frameClick = new GameObject("Gallery · hook").AddComponent<AudioSource>();
            frameClick.transform.SetParent(gallery, false);
            frameClick.spatialBlend = 1;
            frameClick.dopplerLevel = 0;
            frameClick.minDistance = 3;
            frameClick.clip = StoryAudio.LoadSfx("Sfx_PortraitSnap");
            if (hall.Gatekeeper) hall.Gatekeeper.PreparePortrait(story.Clip("LadyIdle"));
            yield return Present(true);
            story.RaisedHint = true;
            yield return Speak(hall.Gatekeeper, "LadyIdle", "东方交换生，劳驾把地上那位戴蓝帽子的挂回去吧！", "V03_FatLady_AskHang");
            // Start in the pause before Elizabeth's second sentence. The original
            // opening directs the player towards a fixed side of the gallery.
            yield return Speak(elizabeth, "ElizabethHint", "我在这儿躺了半个早上了。", "V04_Elizabeth_Hint", 2.08f);
            story.RaisedHint = false;
            if (hall.Frame != null && hall.Snap != null) yield return HangPortrait();
            yield return Speak(hall.Gatekeeper, "LadyApprove", "能把我和朋友挂在一块儿吗？挨近些，才好讲悄悄话呀。", "V05_FatLady_AskSwap");
            if (hall.Frame != null && count != null)
            {
                yield return SwapPortraits();
            }
            yield return Speak(elizabeth, "ElizabethThanks", "谢谢你！我总算能挨着她坐了。", "V06_Elizabeth_Thanks");
            yield return Speak(hall.Gatekeeper, "LadyReport", "多谢你，亲爱的。来，这是你的成绩单。", "V07_FatLady_ReportCard");
            yield return Receive("伸手接过");
            StoryAudio.PlaySfx("Sfx_QuestUnlock");
            hall.Report?.ShowQuestScrollBrief(3.5f);
            story.Dialogue("放学钟响前，记得拿到三位教授的 S 章。");
            yield return new WaitForSeconds(3.55f);
            story.Hint("");
        }

        // Fade the canvases in place. The filmed wall and the player's view stay still.
        private IEnumerator Present(bool show, HallBridge bridge = null)
        {
            const float duration = .58f;
            if (!show && landing) StartCoroutine(story.ReturnToLanding(landing, duration));
            for (float t = 0; t < 1; t += Time.deltaTime / duration)
            {
                float u = Mathf.SmoothStep(0, 1, t);
                if (!show) SampleSquat(); // Learn the standing height before the prompt appears.
                wall.Show(show ? u : 1 - u);
                if (bridge) bridge.ShowLanding(u);
                yield return null;
            }
            wall.Show(show ? 1 : 0);
        }

        private IEnumerator Speak(MagicPortraitController portrait, string clip, string line, string voiceId = null,
            float startSeconds = 0)
        {
            story.Dialogue(line);
            float remaining = string.IsNullOrEmpty(voiceId) ? 0 :
                StoryAudio.PlayVoiceAt(voiceId, portrait ? portrait.transform : null, startSeconds: startSeconds);
            float finish = Time.time + remaining;
            if (portrait != null && story.Has(clip)) yield return portrait.Show(story.Clip(clip));
            else yield return new WaitForSeconds(2.4f);
            // New voice takes can outlast the animated canvas. Hold its last frame.
            while (Time.time < finish) yield return null;
            story.Hint("");
        }

        private void PrepareSmallFrames()
        {
            if (count != null)
            {
                count.gameObject.SetActive(true);
                // 伯爵翻身后仍在画面偏左处，取景中心对准帽檐下的脸。
                earl = MagicPortraitController.Inset(count, .404f);
            }
            if (hall.Frame == null || hall.Snap == null) return;
            var frame = hall.Frame;
            frame.gameObject.SetActive(true);
            var model = frame.Find("FrameModel");
            if (model != null)
            {
                // 蓝宝石框的长边为 26.157 cm。将倾斜的支架坐标转到画心中心，
                // 与金鹿框共用同一挂点、外接尺寸和换位轨迹。
                const float scale = HallGallery.FrameHeight / .26157f;
                model.localScale = Vector3.one * scale;
                model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(-.989f, .149f, 0)));
                model.localPosition = (model.localRotation * new Vector3(.01f, -.1314f, 0)
                    - Vector3.up * .012725f) * scale;
            }
            if (hall.Guide != null)
            {
                var guide = hall.Guide.transform;
                // 保持中央通透，完整勾出自动归位的目标。
                guide.Find("GhostFrameBacking")?.gameObject.SetActive(false);
                var top = guide.Find("GhostBorderTop");
                if (top != null)
                {
                    const float line = .026f;
                    const float width = HallGallery.FrameWidth * HallGallery.SmallScale;
                    const float height = HallGallery.FrameHeight * HallGallery.SmallScale;
                    top.localPosition = Vector3.up * ((height + line) * .5f);
                    top.localScale = new Vector3(width + 2 * line, line, .015f);
                    var bottom = guide.Find("GhostBorderBottom");
                    if (bottom != null)
                    {
                        bottom.localPosition = -top.localPosition;
                        bottom.localScale = top.localScale;
                    }
                    foreach (float x in new[] { -1f, 1f })
                    {
                        var side = Instantiate(top, guide);
                        side.localPosition = Vector3.right * (x * (width + line) * .5f);
                        side.localScale = new Vector3(line, height, .015f);
                    }
                    // Use the same unlit pass as the canvases. Showing the hook should
                    // not be the first use of a lit/transparent shader variant.
                    var shader = Resources.Load<Shader>("StoryProps/HallGallery");
                    if (shader && shader.isSupported)
                    {
                        hookOutline = new Material(shader) { color = new Color(1f, .68f, .23f, 1f) };
                        hookOutline.SetFloat("_Reveal", .82f);
                        foreach (var border in guide.GetComponentsInChildren<MeshRenderer>(true))
                            if (border.name.StartsWith("GhostBorder")) border.sharedMaterial = hookOutline;
                    }
                }
            }
            elizabeth = MagicPortraitController.OnGlass(frame);
        }

        private void ClickAt(Transform frame, float offset = 0)
        {
            HandMagic.Burst(frame.position + frame.forward * offset);
            frameClick.transform.position = frame.position;
            if (frameClick.clip) frameClick.Play();
        }

        private IEnumerator HangPortrait()
        {
            var frame = hall.Frame;
            var snap = hall.Snap;
            var spell = new PortraitSpell();
            var guide = new SpellAssist(story, Hands);
            assist = false;
            story.RaisedHint = true;
            if (hall.Guide) hall.Guide.SetActive(true);
            while (true)
            {
                if (guide.Tick(frame.position, SpellDemo.Pinch))
                {
                    wall.Beckon(hookOutline, guide.Seconds, guide.Enhanced);
                    string instruction = guide.Strong ? "拇指和食指捏一下" :
                        guide.Relaxed ? "看向蓝帽画像，拇指和食指捏一下" : "看向蓝帽画像，捏合手指";
                    if (story.Prompt != instruction) story.Hint(instruction);
                    cast = spell.Read(guide);
                    if (cast != PortraitSpell.Cast.Waiting || assist) break;
                }
                yield return null;
            }

            guide.Hide();
            story.Hint("画像飞回画框");
            var start = new Pose(frame.localPosition, frame.localRotation);
            var end = new Pose(snap.localPosition, snap.localRotation);
            HandMagic.Burst(frame.position + frame.forward * .08f);
            StoryAudio.PlaySfx("Sfx_AllSettleWhoosh", .32f);
            const float flightSeconds = 1.46f;
            for (float t = 0; t < 1; t += Time.deltaTime / flightSeconds)
            {
                var pose = PortraitSpell.Flight(start, end, t);
                frame.SetLocalPositionAndRotation(pose.position, pose.rotation);
                wall.FlightTrail(hookOutline, start, end, t);
                yield return null;
            }

            frame.SetLocalPositionAndRotation(end.position, end.rotation);
            if (hall.Guide) hall.Guide.SetActive(false);
            PortraitHung = true;
            ClickAt(frame, .12f);
            story.Hint("画像已挂好");
            Debug.Log($"[Gallery] Portrait seated by {(assist ? "preview" : cast.ToString())} after {guide.Seconds:F2}s.");
            for (float t = 0; t < 1; t += Time.deltaTime / .68f)
            {
                wall.Highlight(1 - t);
                yield return null;
            }
            wall.Highlight(0);
            story.Hint("");
            story.RaisedHint = false;
        }
        private IEnumerator SwapPortraits()
        {
            story.Hint("双手捏合");
            // 把伯爵翻身镜头放在等待手势期间，捏合成功即开始换位。
            if (earl != null) StartCoroutine(earl.Show(story.Clip("CountSleep")));
            assist = false;
            float span = 0;
            bool open = !Pinching;
            Quaternion resting = count.localRotation;
            float arm = 0, lastDepth = 0, comment = 0;
            bool crowded = false;
            while (!assist)
            {
                if (!WokeEarl && !Pinching && Hands && Hands.Right.Fresh &&
                    Vector3.Angle(story.Aim.forward,count.position-Head.position)<17)
                {
                    Vector3 finger = Hands.RightIndexTipPose.position - Head.position;
                    float depth = Vector3.Dot(finger,Head.forward);
                    if (Vector3.Angle(finger,count.position-Head.position)<14)
                    {
                        HandMagic.Link(Hands.RightIndexTipPose.position,count.position,.36f);
                        if (arm>0 && depth-lastDepth>.082f && depth>.36f)
                        {
                            WokeEarl = true;
                            ClickAt(count);
                            comment = Time.time + 1.35f;
                            story.Dialogue("睡伯爵　“谁在敲门？我才刚睡着……”");
                        }
                        if (arm<=0 || depth<lastDepth) { arm=.58f; lastDepth=depth; }
                    }
                    else arm=0;
                }
                else arm=0;
                arm-=Time.deltaTime;
                float rattle = Mathf.Clamp01((comment-Time.time-.58f)*1.3f);
                count.localRotation = resting * Quaternion.AngleAxis(rattle*6*Mathf.Sin(Time.time*24),Vector3.forward);
                open |= !Pinching;
                float pulse = .56f + .35f * Mathf.Sin(4.8f * Time.time);
                wall.Highlight(pulse,pulse);
                if (open && Hands != null && Hands.IsLeftHandTracked && Hands.IsRightHandTracked &&
                    Hands.IsLeftPinching && Hands.IsRightPinching)
                {
                    HandMagic.Link(Hands.LeftPinchPoint, count.position);
                    HandMagic.Link(Hands.RightPinchPoint, hall.Frame.position);
                    float width = Vector3.Dot(Hands.RightPinchPoint - Hands.LeftPinchPoint, Head.right);
                    span = Mathf.Max(span, width);
                    string hint = span > .13f ? "向中间合拢" : "先拉开双手";
                    if (story.Prompt != hint) story.Hint(hint);
                    if (!crowded && span <= .13f && width < .095f)
                    {
                        crowded = true;
                        story.Dialogue("睡伯爵　“挤死了！各退半步吧。”");
                        yield return new WaitForSeconds(.85f);
                        span = 0;
                        continue;
                    }
                    if (span > .13f && span - width > .09f) break;
                }
                else
                {
                    span = 0;
                    if (Time.time>=comment && story.Prompt != "双手捏合") story.Hint("双手捏合");
                }
                yield return null;
            }
            count.localRotation = resting;
            wall.Highlight(0);
            story.Hint("");
            var left = count.localPosition;
            var right = hall.Frame.localPosition;
            for (float t = 0; t < 1f; t += Time.deltaTime / .86f)
            {
                // 先让伯爵离墙，避开蓝帽框背面的支架，再上下交换挂点。
                float u = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.14f, .86f, t));
                float arc = Mathf.Sin(Mathf.PI * t);
                count.localPosition = Vector3.Lerp(left, right, u) + new Vector3(.08f, 0, -.24f) * arc;
                hall.Frame.localPosition = Vector3.Lerp(right, left, u) + Vector3.back * (.06f * arc);
                yield return null;
            }
            count.localPosition = right;
            hall.Frame.localPosition = left;
            ClickAt(hall.Frame);
            HandMagic.Burst(count.position);
            while (earl != null && earl.Busy) yield return null;
        }

        private bool SampleSquat()
        {
            if (hall.Bus.IsReplayMode) return false;
            bool tracked = true;
            if (XRSettings.isDeviceActive)
            {
                var hmd = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if (!hmd.isValid) tracked = false;
                else if (hmd.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trackingState, out var state))
                    tracked = (state & InputTrackingState.Position) != 0;
                else if (hmd.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool valid))
                    tracked = valid;
            }
            return squat.Sample(Head.localPosition.y, Head.localRotation, Time.unscaledDeltaTime, tracked);
        }

        private IEnumerator ExitHall()
        {
            var env = hall.HallRoot;
            HallBridge bridge = null;
            if (story.Visible && landing && story.Poster("C01_C02"))
            {
                bridge = gameObject.AddComponent<HallBridge>();
                bridge.Build(story, hall, landing);
            }
            // The flight is already at the landing when the gallery recedes.
            yield return Present(false, bridge);
            env.Find("MagicPortraits")?.gameObject.SetActive(false);
            env.Find("TutorialInteractions")?.gameObject.SetActive(false);
            if (bridge) bridge.ShowLanding(1f);
            else
            {
                env.Find("ClassroomLanding")?.gameObject.SetActive(true);
                env.Find("MovableStairBridge")?.gameObject.SetActive(true);
            }
            story.RaisedHint = true;
            const string instruction = "双掌朝下 · 轻蹲";
            story.Hint(instruction);
            StoryAudio.PlayVoice("V08_FatLady_StairHint");
            hall.AwaitingSquat = true;
            bool down = false;
            bool palmsReady = false;
            float lowHands = 0, pullBack = 0;
            float PalmHeight() => (Hands.RightPalmPose.position.y+Hands.LeftPalmPose.position.y)*.5f-Head.position.y;
            float Reach() => Vector3.Dot((Hands.RightPalmPose.position+Hands.LeftPalmPose.position)*.5f-Head.position,
                Vector3.ProjectOnPlane(Head.forward,Vector3.up).normalized);
            bool Both() => Hands && Hands.Left.Fresh && Hands.Right.Fresh && !Pinching;
            while (!hall.Docking)
            {
                bool rose = SampleSquat();
                if (Both() && Hands.LeftPalmNormal.y<-.35f && Hands.RightPalmNormal.y<-.35f && Reach()>.18f)
                {
                    if (!palmsReady || squat.Down)
                    {
                        lowHands = palmsReady ? Mathf.Min(lowHands,PalmHeight()) : PalmHeight();
                        pullBack = Reach();
                    }
                    palmsReady = true;
                }
                if (bridge)
                {
                    float lift = Both() && palmsReady ? Mathf.InverseLerp(.025f,.15f,PalmHeight()-lowHands) : 0;
                    bridge.Gather(squat.Down || rose ? squat.Rise : 0, lift,
                        palmsReady && Both() ? Hands : null, squat.Down || rose);
                }
                if (rose)
                {
                    hall.Bus.TriggerFromGesture(ShotAction.SquatStairAlign);
                    if (hall.Docking) break;
                }
                if (down != squat.Down)
                {
                    down = squat.Down;
                    story.Hint(down ? "站起抬梯 · 抬掌" : instruction);
                }
                yield return null;
            }
            hall.AwaitingSquat = false;
            story.Hint("");
            story.RaisedHint = false;
            float liftPeak = 0;
            float promptUntil = 0;
            while (!hall.Docked)
            {
                if (palmsReady && Both() && bridge)
                {
                    liftPeak = Mathf.Max(liftPeak,Mathf.InverseLerp(.03f,.17f,PalmHeight()-lowHands));
                    bridge.Gather(1, liftPeak, Hands,true);
                    if (liftPeak>.38f && promptUntil==0)
                    {
                        promptUntil = Time.time+1.15f;
                        story.Hint("推掌助力");
                    }
                    if (!HelpedStairs && liftPeak>.38f && Reach()-pullBack>.085f)
                    {
                        HelpedStairs = true;
                        bridge.Seal();
                        story.Hint("石梯合拢");
                        Debug.Log("[Gallery] Raised and pushed with two palms during one squat.");
                    }
                }
                if (promptUntil>0 && Time.time>=promptUntil && story.Prompt.Length>0) story.Hint("");
                yield return null;
            }
            story.Hint("");
            if (bridge) bridge.Gather(0,0,null,false);
            if (bridge)
            {
                yield return bridge.Open();
                yield break;
            }
            yield return new WaitForSeconds(.4f);

            // 沿用影片的拱廊纵深，不移动台阶或强制推镜。
            var door = env.Find("ClassroomLanding/ClassroomDoorPanel");
            if (door == null) yield break;
            var glow = env.Find("ClassroomLanding/ClassroomDoorGlowGuide");
            if (glow != null) glow.position = door.position + Vector3.forward * .15f;
            Vector3 center = door.position;
            Vector3 width = Vector3.right * door.localScale.x;
            door.localScale = Vector3.Scale(door.localScale, new Vector3(.5f, 1, 1));
            door.position = center - width * .25f;
            var other = Instantiate(door, door.parent);
            other.position = center + width * .25f;
            for (float t = 0; t < 1; t += Time.deltaTime / 1.2f)
            {
                Vector3 slide = width * Mathf.SmoothStep(.25f, .75f, t);
                door.position = center - slide;
                other.position = center + slide;
                yield return null;
            }
        }
    }
}
