using UnityEngine;
using UnityEngine.UI;

namespace TaoistMagicAcademy.Core
{
    // Both layers live at a fixed binocular distance. Only the reading position changes.
    internal sealed class StoryCaptions
    {
        readonly Canvas canvas;
        readonly Text speech, action, speaker, continuation;
        float dialogueUntil;
        readonly RectTransform left, right, bar;
        readonly CanvasGroup ink;
        readonly Font font;
        SpellGuide guide;
        Material overlay;
        float began;
        bool isAction;
        public string Current { get; private set; } = "";
        internal bool IsAction => isAction && Current.Length > 0;

        public StoryCaptions(Camera camera)
        {
            canvas = new GameObject("Story prompts", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(camera.transform, false);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = 500;
            canvas.transform.localScale = Vector3.one * .00089f;
            ink = canvas.gameObject.AddComponent<CanvasGroup>();
            ink.interactable = ink.blocksRaycasts = false;
            font = TaoistVRHandHUD.CreateChineseSafeFont(54);
            if (font && font.dynamic && StoryFlow.Active && StoryFlow.Active.Chapter != 2)
            {
                string letters = StoryFlow.Active.Chapter switch
                {
                    0 => "看向蓝帽画像，捏合手指拇和食一下飞回框已挂好",
                    1 => "掌心朝上，托起古书手向下移动放回看捏合一次往点正在归位已",
                    _ => "捏合手指，召唤飞剑拇和食轻一已来原地推掌起飞左倾穿环右倾聚气成功入鞘捏合抓住金球到了！移到木盒松手重新冲刺破云凌空"
                };
                font.RequestCharactersInTexture(letters,55);
            }
            speech = Words("Dialogue", 53, new Color(1f,.973f,.898f));
            action = Words("Instruction", 55, new Color(1f,.868f,.493f));
            speaker = Words("Speaker", 36, new Color(1f,.862f,.586f));
            continuation = Words("Continuing dialogue", 53, speech.color);
            continuation.enabled = false;
            left = Gem("Left", 11,11);
            right = Gem("Right",11,11);
            left.localRotation = right.localRotation = Quaternion.Euler(0,0,45);
            bar = Gem("Choice",1,4);
            bar.anchoredPosition = new Vector2(0,-51);
            canvas.gameObject.SetActive(false);
        }

        Text Words(string title, int size, Color colour)
        {
            var t = new GameObject(title,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(canvas.transform,false);
            t.font = font;
            t.fontSize = size;
            t.supportRichText = false;
            t.color = colour;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(1210,252);
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.054f,.028f,.016f,.88f);
            outline.effectDistance = new Vector2(2.6f,-2.6f);
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.04f,.016f,.008f,.55f);
            shadow.effectDistance = new Vector2(0,-3.8f);
            return t;
        }

        RectTransform Gem(string name, float width, float height)
        {
            var gem = new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            gem.transform.SetParent(canvas.transform,false);
            gem.color = new Color(1f,.76f,.32f);
            gem.raycastTarget = false;
            gem.rectTransform.sizeDelta = new Vector2(width,height);
            return gem.rectTransform;
        }

        Material Overlay()
        {
            if (!overlay)
            {
                var shader = Resources.Load<Shader>("StoryProps/SpellHint");
                if (shader && shader.isSupported) overlay = new Material(shader);
            }
            return overlay;
        }

        internal void Guide(Vector3 target, SpellDemo demo, float seconds, bool enhanced)
        {
            if (!guide)
            {
                guide = new GameObject("Spell demonstration", typeof(RectTransform), typeof(SpellGuide)).GetComponent<SpellGuide>();
                guide.transform.SetParent(canvas.transform, false);
                guide.rectTransform.sizeDelta = new Vector2(1200, 1500);
                guide.material = Overlay();
                guide.raycastTarget = false;
            }
            guide.Present(canvas.worldCamera.transform.InverseTransformPoint(target), demo, seconds, enhanced);
        }

        internal void HideGuide() { if (guide) guide.enabled = false; }

        internal void Dispose()
        {
            if (!overlay) return;
            if (Application.isPlaying) Object.Destroy(overlay);
            else Object.DestroyImmediate(overlay);
        }

        public void Show(string text, bool dialogue, bool raised, string heading = null, bool keepSpeech = false)
        {
            if (string.IsNullOrEmpty(text))
            {
                Current = "";
                canvas.gameObject.SetActive(false);
                return;
            }
            bool spell = !dialogue && SpellGuide.IsHint(text);
            float actionY = spell ? SpellGuide.Height : text == "原地推掌起飞" ? .69f : text == "精准反弹" ? -.535f : raised ? .432f : -.425f;
            if (keepSpeech && speech.enabled && Current.Length>0)
            {
                continuation.text = speech.text;
                continuation.rectTransform.anchoredPosition = new Vector2(0, (-.528f - actionY)/.00089f);
                continuation.enabled = true;
                dialogueUntil = Time.unscaledTime + 4f;
            }
            else if (!keepSpeech) continuation.enabled = false;
            if (Current == text && isAction == !dialogue && heading == null) return;
            Current = text;
            began = Time.unscaledTime;
            isAction = !dialogue;
            canvas.gameObject.SetActive(true);
            speech.enabled = dialogue;
            action.enabled = isAction;
            left.gameObject.SetActive(isAction);
            right.gameObject.SetActive(isAction);
            bar.gameObject.SetActive(false);
            canvas.transform.localPosition = new Vector3(0, dialogue ? -.528f : actionY, 1.18f);
            action.material = spell ? Overlay() : null;
            if (dialogue)
            {
                int split = text.IndexOf('　');
                if (split > 0)
                {
                    heading = text.Substring(0, split);
                    text = text.Substring(split+1).Trim('“','”');
                }
                // Keep a line break near a pause instead of leaving one or two characters alone.
                if (text.Length>21 && !text.Contains("\n"))
                {
                    int mid = text.Length/2;
                    for (int i=0;i<6;i++)
                    {
                        int pos = mid + (i%2 == 0 ? i/2 : -(i+1)/2);
                        if ("，。！？、".IndexOf(text[pos])<0) continue;
                        mid=pos+1;
                        break;
                    }
                    text=text.Insert(mid,"\n");
                }
                speech.text=text;
            }
            else
            {
                action.text=text;
                float edge = Mathf.Min(action.preferredWidth*.5f+37,590);
                left.anchoredPosition=new Vector2(-edge,0);
                right.anchoredPosition=new Vector2(edge,0);
            }
            speaker.enabled=!string.IsNullOrEmpty(heading);
            speaker.text = heading ?? "";
            speaker.rectTransform.anchoredPosition = new Vector2(0,dialogue ? speech.preferredHeight*.5f + 29 : 64);
            Tick();
        }

        public void Progress(float t)
        {
            bar.gameObject.SetActive(t>0);
            if(t>0) bar.localScale = new Vector3(260*Mathf.Clamp01(t),1,1);
        }

        public void Tick()
        {
            if (Current.Length==0) return;
            float elapsed=Time.unscaledTime-began;
            if(elapsed<.22f || ink.alpha < 1f) ink.alpha=Mathf.SmoothStep(.12f,1,elapsed/.16f);
            if (continuation.enabled && (Time.unscaledTime>=dialogueUntil || !StoryAudio.IsVoicePlaying))
                continuation.enabled=false;
            if (!isAction) return;
            left.localScale=right.localScale=Vector3.one*(1+.22f*Mathf.Sin(elapsed*3.8f));
        }
    }
}
