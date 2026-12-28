using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Intro
{
    // The portrait wall, measured in the 1440 x 1440 HallArrival tail.
    // Intersect each VR180 ray with the same wall so the frames get smaller
    // towards the right and their bases line up with the receding mouldings.
    internal sealed class HallGallery : MonoBehaviour
    {
        // Red and stag GLBs share the same outer dimensions in metres.
        internal const float FrameWidth = .90828f, FrameHeight = 1.18826f;
        internal const float SmallScale = .59f;
        private const float LadyScale = .76f;
        private const float Wall = 1.85f;
        private const float Mount = Wall - .08f;
        private static readonly int Reveal = Shader.PropertyToID("_Reveal");
        private static readonly int ImageWidth = Shader.PropertyToID("_ImageWidth");
        private readonly List<Material> fades = new List<Material>();
        private readonly List<Material> blueFrame = new List<Material>();
        private readonly List<Material> stagFrame = new List<Material>();
        private static readonly int Guide = Shader.PropertyToID("_Guide");
        private readonly List<Object> owned = new List<Object>();
        private Transform head, count, tilted;
        private Shader shader;
        private Texture tail;
        private Vector3 floorCentre;
        private Material ground, left, right, blueImage;
        private float visibility;
        private Vector3 firstSeat, hook;

        private static Vector3 Point(float x, float y, float depth)
        {
            float yaw = (x - 720) * Mathf.PI / 1440f;
            float elevation = (720 - y) * Mathf.PI / 1440f;
            return new Vector3(depth * Mathf.Tan(yaw), depth * Mathf.Tan(elevation) / Mathf.Cos(yaw), depth);
        }

        internal void Place(Transform eye, Texture plate, RotatingStaircaseHallController hall, Transform oval)
        {
            head = eye;
            tail = plate;
            shader = Resources.Load<Shader>("StoryProps/HallGallery");
            transform.SetPositionAndRotation(head.position, Quaternion.identity);
            count = oval;
            tilted = hall.Frame;
            // Leave a visible gap even when the deep sapphire frame is above the oval.
            firstSeat = Point(1165, 624, Mount);
            hook = Point(1168, 745, Mount);
            var facing = Quaternion.LookRotation(Vector3.back);
            if (count)
            {
                count.SetPositionAndRotation(head.position + firstSeat, facing);
                count.localScale = Vector3.one * (count.name.EndsWith("_Fallback") ? .64f : SmallScale);
            }
            if (tilted && hall.Snap)
            {
                tilted.SetParent(transform, true);
                tilted.localScale = Vector3.one * SmallScale;
                hall.Snap.SetParent(transform, true);
                hall.Snap.SetPositionAndRotation(head.position + hook, facing);
                if (hall.Guide)
                {
                    hall.Guide.transform.SetParent(transform, true);
                    hall.Guide.transform.SetPositionAndRotation(hall.Snap.position, facing);
                }
                // The clear floor in the plate lies on the near side of the balustrade.
                Vector3 outward = Quaternion.Euler(0, 78, 0) * Vector3.forward;
                float eyeHeight = Mathf.Clamp(eye.position.y, 1.2f, 2f);
                tilted.SetPositionAndRotation(head.position + outward * (eyeHeight * .87f),
                    Quaternion.LookRotation(-outward) * Quaternion.Euler(-15, 0, 0));
                float bottom = float.PositiveInfinity;
                foreach (var r in tilted.GetComponentsInChildren<MeshRenderer>())
                    bottom = Mathf.Min(bottom, r.bounds.min.y);
                if (!float.IsInfinity(bottom)) tilted.position += Vector3.up * (head.position.y - eyeHeight - bottom);
                floorCentre = tilted.localPosition;
            }

            // Use the actual Gothic surround and its prefab canvas. Only the
            // photographed frame beneath it is patched out of the VR180 tail.
            var lady = hall.Gatekeeper;
            if (lady)
            {
                var root = lady.transform.parent;
                root.gameObject.SetActive(true);
                root.SetLocalPositionAndRotation(Point(1086, 679, Mount), facing);
                root.localScale = Vector3.one * LadyScale;
            }

            if (!shader || !shader.isSupported || !plate) return;
            if (lady)
            {
                WallDetail("Gothic hanging spot", new Color(.97f,.93f,.89f),
                    new Vector2(1028,830), new Vector2(1134,784),
                    new Vector2(1135,549), new Vector2(1028,540));
                Shadow("Gothic contact", lady.transform.parent.localPosition, out var shade);
                shade.localScale *= LadyScale / SmallScale;
            }
            WallDetail("Upper hanging spot", new Color(.91f,.87f,.83f),
                new Vector2(1119,690),new Vector2(1181,670),new Vector2(1181,561),new Vector2(1119,554));
            var lower = WallDetail("Lower hanging spot", new Color(.89f,.87f,.86f),
                new Vector2(1144,858),new Vector2(1197,817),new Vector2(1192,666),new Vector2(1144,678));
            lower.SetVector("_Plaster", new Vector4(1095,794,38,36));
            if (!tilted || !count) return;
            left = Shadow("Upper contact", firstSeat, out _);
            right = Shadow("Lower contact", hook, out _);
            ground = Shadow("Frame foot", floorCentre, out var floorShade, true);
            floorShade.localPosition = new Vector3(floorCentre.x, -Mathf.Clamp(eye.position.y,1.2f,2f)+.008f, floorCentre.z);
            floorShade.localRotation = Quaternion.Euler(90,78,0);
            floorShade.localScale = new Vector3(.78f,.38f,1);
        }

        private Mesh Patch(Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl)
        {
            Vector3 Corner(Vector2 p) => Point(p.x, p.y, Wall);
            var mesh = new Mesh { name = "HallArrival wall" };
            mesh.vertices = new[] {Corner(bl), Corner(br), Corner(tr), Corner(tl)};
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.triangles = new[] {0,2,1, 0,3,2};
            mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }

        private Material Surface(int kind, int queue)
        {
            var m = new Material(shader) { renderQueue = queue };
            m.SetFloat("_Kind", kind);
            // The transparent borders of contact shadows must never occlude a neighbour.
            if (kind >= 2) m.SetFloat("_ZWrite", 0);
            owned.Add(m);
            fades.Add(m);
            return m;
        }

        private Material WallDetail(string label, Color tint, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl)
        {
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = Patch(bl,br,tr,tl);
            var m = Surface(2, 2930);
            m.mainTexture = tail;
            m.color = tint;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.sharedMaterial = m;
            return m;
        }

        private Material Shadow(string label, Vector3 centre, out Transform target, bool oval = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = label;
            Destroy(go.GetComponent<Collider>());
            target = go.transform;
            target.SetParent(transform, false);
            // Project to the wall behind the frame along the sightline.
            target.localPosition = centre * ((Wall-.01f)/Mount) + new Vector3(-.016f,-.035f,0);
            target.localScale = new Vector3(.77f,.96f,1);
            var m = Surface(oval ? 4 : 3, 2940);
            m.color = new Color(1,1,1,.78f);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.sharedMaterial = m;
            return m;
        }

        // Keep the live video materials owned by MagicPortraitController so
        // the decoder can switch between the poster and its render texture.
        internal void Bind(Transform root)
        {
            if (!root || !shader || !shader.isSupported) return;
            var controller = root.GetComponentInChildren<MagicPortraitController>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i=0; i<slots.Length; i++)
                {
                    var original = slots[i];
                    if (!original) continue;
                    string map = original.HasProperty("baseColorTexture") ? "baseColorTexture" :
                        original.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                    if (!original.HasProperty(map)) continue;
                    var image = original.GetTexture(map);
                    var scale = original.GetTextureScale(map);
                    var offset = original.GetTextureOffset(map);
                    Material m;
                    if (controller && controller.CanvasMaterial == original)
                    {
                        m = original;
                        m.shader = shader;
                        m.renderQueue = 2960;
                        m.color = new Color(.94f,.87f,.79f);
                        // Keep the facial proportions of the front-on clips on the oblique wall.
                        m.SetFloat(ImageWidth, root == tilted ? 1f : root == count ? .64f : .72f);
                        if (root == tilted) blueImage = m;
                        fades.Add(m);
                    }
                    else
                    {
                        // Use the same gallery lighting during the fade and at full
                        // opacity. Swapping back to glTF here changed the gilt to
                        // blue with the speaker light and compiled a second shader.
                        m = Surface(1, 2950);
                        if (root == tilted) blueFrame.Add(m);
                        else if (root == count) stagFrame.Add(m);
                        else m.SetFloat("_Gilt", 1);
                        m.color = original.HasProperty("baseColorFactor")
                            ? original.GetColor("baseColorFactor") : original.color;
                        if (original.HasProperty("metallicFactor"))
                            m.SetFloat("_Metallic", original.GetFloat("metallicFactor"));
                        else if (original.HasProperty("_Metallic"))
                            m.SetFloat("_Metallic", original.GetFloat("_Metallic"));
                        if (!image) image = Texture2D.whiteTexture;
                    }
                    m.mainTexture = image;
                    m.mainTextureScale = scale;
                    m.mainTextureOffset = offset;
                    slots[i] = m;
                }
                renderer.sharedMaterials = slots;
            }
        }

        internal void Highlight(float blue, float stag = 0)
        {
            foreach (var m in blueFrame) m.SetFloat(Guide, blue);
            foreach (var m in stagFrame) m.SetFloat(Guide, stag);
        }

        internal void Beckon(Material outline, float seconds, bool enhanced)
        {
            float breath = .5f + .5f * Mathf.Sin(seconds * 3.4f);
            float light = (enhanced ? .72f : .48f) + .28f * breath;
            Highlight(light);
            if (outline)
            {
                outline.SetFloat(Reveal, .65f + .35f * light);
                outline.color = Color.Lerp(new Color(1, .64f, .12f), new Color(1, .92f, .45f), breath);
            }
            // Two rising streams outside the frame. Keep the portrait's face clear.
            Vector3 side = tilted.right * (FrameWidth * SmallScale * .5f + .036f);
            Vector3 height = tilted.up * (FrameHeight * SmallScale * .49f);
            Vector3 centre = tilted.position + tilted.forward * .05f;
            float glow = enhanced ? 1 : .72f;
            HandMagic.Link(centre - height - side, centre + height - side, glow);
            HandMagic.Link(centre - height + side, centre + height + side, glow);
        }

        internal void FlightTrail(Material outline, Pose start, Pose end, float t)
        {
            Highlight(1);
            if (outline) outline.SetFloat(Reveal, 1 - Mathf.InverseLerp(.76f, .94f, t));
            // Sample the actual flight rather than a straight ray from hand to hook.
            Vector3 point = tilted.position + tilted.forward * .065f;
            Vector3 behind = transform.TransformPoint(PortraitSpell.Flight(start, end, t - .36f).position);
            Vector3 ahead = transform.TransformPoint(PortraitSpell.Flight(start, end, t + .36f).position);
            HandMagic.Link(behind, point);
            HandMagic.Link(point, ahead, 1 - Mathf.InverseLerp(.67f, .93f, t));
        }

        internal void Show(float amount)
        {
            visibility = amount;
            foreach (var m in fades) m.SetFloat(Reveal,amount);
        }

        private void LateUpdate()
        {
            // Translate with the VR180 dome but never follow head rotation.
            transform.position = head.position;
            if (!ground) return;
            if (blueImage)
            {
                float view = Mathf.Abs(Vector3.Dot(tilted.forward, tilted.localPosition.normalized));
                blueImage.SetFloat(ImageWidth, Mathf.Lerp(.63f, 1f, Mathf.InverseLerp(.55f, .9f, view)));
            }
            float Near(Vector3 point) => Mathf.Clamp01(1 - Mathf.Min(
                Vector3.Distance(point,count.localPosition),Vector3.Distance(point,tilted.localPosition)) / .26f);
            ground.SetFloat(Reveal,visibility * Near(floorCentre));
            left.SetFloat(Reveal,visibility * Near(firstSeat));
            right.SetFloat(Reveal,visibility * Near(hook));
        }

        private void OnDestroy()
        {
            foreach (var asset in owned) if (asset) Destroy(asset);
        }
    }
}
