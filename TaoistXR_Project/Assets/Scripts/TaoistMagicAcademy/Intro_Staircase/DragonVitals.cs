using TaoistMagicAcademy.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TaoistMagicAcademy.Intro
{
    internal sealed class DragonVitals
    {
        const float Width = 982f;
        static readonly Quaternion Elevation = Quaternion.Euler(-30, 0, 0);
        readonly Transform eye;
        readonly Canvas canvas;
        readonly CanvasGroup ink;
        readonly RectTransform health, trail;
        readonly Text status;
        float remaining = 1, delayed = 1, drainAt, defeatedAt = -1;

        internal DragonVitals(Transform parent, Transform eye)
        {
            this.eye = eye;
            var root = new GameObject("Rift · dragon health", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(parent, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eye.GetComponent<Camera>();
            canvas.sortingOrder = 490;
            ((RectTransform)root.transform).sizeDelta = new Vector2(1080, 154);
            root.transform.localScale = Vector3.one * .00089f;
            ink = root.AddComponent<CanvasGroup>();
            ink.interactable = ink.blocksRaycasts = false;
            ink.alpha = 0;

            var ebony = new Color32(22, 13, 15, 243);
            var gold = new Color32(218, 174, 105, 255);
            var light = new Color32(255, 230, 177, 255);
            // 1,060 units including the two finials spans 32 degrees at 1.65 m.
            Plate("Shadow", 0, -1, 1012, 29, ebony);
            Plate("Brass", 0, 0, 1006, 22, gold);
            Plate("Recess", 0, 0, 1006, 17, ebony);
            trail = Plate("Damage", 0, 0, Width, 13, new Color32(255, 242, 221, 255));
            health = Plate("Health", 0, 0, Width, 13, new Color32(193, 31, 20, 255));
            Plate("Upper edge", 0, 4, Width, 4, new Color32(255, 92, 50, 220), health);
            Plate("Lower edge", 0, -5, Width, 3, new Color32(103, 9, 12, 200), health);
            // Scale each fill about its left end, without relayout on every hit.
            health.pivot = trail.pivot = new Vector2(0, .5f);
            health.anchoredPosition = trail.anchoredPosition = new Vector2(-Width*.5f, 0);
            foreach (int side in new[] {-1, 1})
            {
                Diamond(side*504, 0, 34, ebony);
                Diamond(side*504, 0, 26, gold);
                Diamond(side*504, 0, 19, ebony);
                Diamond(side*504, 0, 10, light);
                Diamond(side*127, 44, 8, gold);
            }
            var font = TaoistVRHandHUD.CreateChineseSafeFont(49);
            Label("黑曜魔龙", 46, 49, font, new Color32(255, 239, 204, 255));
            status = Label("破防 · 龙心显露", -43, 39, font, light);
            status.enabled = false;
        }

        RectTransform Plate(string name, float x, float y, float w, float h, Color32 color,
                            RectTransform parent = null)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent ? parent : canvas.transform, false);
            image.raycastTarget = false;
            image.color = color;
            image.rectTransform.sizeDelta = new Vector2(w, h);
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            return image.rectTransform;
        }

        void Diamond(float x, float y, float size, Color32 color)
        {
            Plate("Inlay", x, y, size, size, color).localRotation = Quaternion.Euler(0, 0, 45);
        }

        Text Label(string caption, float y, int size, Font font, Color32 color)
        {
            var label = new GameObject(caption, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(canvas.transform, false);
            label.font = font;
            label.fontSize = size;
            label.text = caption;
            label.alignment = TextAnchor.MiddleCenter;
            label.supportRichText = label.raycastTarget = false;
            label.color = color;
            label.rectTransform.sizeDelta = new Vector2(500, 100);
            label.rectTransform.anchoredPosition = new Vector2(0, y);
            var border = label.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(19, 9, 8, 238);
            border.effectDistance = new Vector2(2.6f, -2.6f);
            return label;
        }

        internal void Tick(float t, float health01, bool exposed, bool defeated, float dt)
        {
            if (!canvas || !eye || !canvas.gameObject.activeSelf) return;
            if (defeated && defeatedAt < 0) defeatedAt = t;
            float sinceDefeat = defeatedAt < 0 ? -1 : t - defeatedAt;
            if (sinceDefeat >= .68f)
            {
                canvas.gameObject.SetActive(false);
                return;
            }
            var facing = eye.rotation * Elevation;
            canvas.transform.SetPositionAndRotation(eye.position + facing * (Vector3.forward * 1.65f), facing);
            ink.alpha = Mathf.SmoothStep(0, 1, (t - .35f) / .65f)
                      * Mathf.SmoothStep(1, 0, (sinceDefeat - .26f) / .42f);
            status.enabled = exposed && defeatedAt < 0;

            float hp = defeatedAt >= 0 ? 0 : Mathf.Clamp01(health01);
            // Repeated shots during a burst must not keep postponing the white bar.
            if (hp < remaining && delayed <= remaining) drainAt = t + .14f;
            remaining = hp;
            if (delayed < hp) delayed = hp;
            if (t >= drainAt)
                delayed = Mathf.MoveTowards(delayed, hp, dt * (defeatedAt >= 0 ? 3.4f : 1.12f));
            health.localScale = new Vector3(hp, 1, 1);
            trail.localScale = new Vector3(delayed, 1, 1);
        }
    }
}
