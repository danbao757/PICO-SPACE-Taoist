using System.Collections.Generic;
using TaoistMagicAcademy.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaoistMagicAcademy.Level1_Charms
{
    /// <summary>The three movable C08 objects and their receiving points.</summary>
    public sealed class CharmsForeground : MonoBehaviour
    {
        private readonly List<Object> _owned = new List<Object>();
        private Transform _head;
        private AudioSource _impact;
        private Transform _book, _hat;
        private GameObject _restingPlate;
        private Material _contact, _temple, _brow;
        private Transform _deskShadow;
        private Transform _wig;
        private Vector3 _wigSeat, _wigScale, _hatSeat;
        private Material _airborneHair, _wornHair;
        private MeshRenderer _looseCurls, _fittedCurls;
        private CharmsClassController _lesson;
        private Transform _feather;
        private Material _vane;
        private float _keptAt;
#if UNITY_EDITOR
        private Quaternion _straightAhead;
        private float _deskView, _landedAt;
#endif

        public void Bind(CharmsClassController lesson, StoryPlayback player, GameObject bookPrefab, Shader bookFinish)
        {
            _head = player.Head;
            transform.position = _head.position;
            _lesson = lesson;
            BuildFeather();
            Transform hat = null;
            foreach (var item in lesson.Items)
            {
                if (item.itemTransform != null && item.itemTransform.name == "Iconic_ProfessorHat")
                    hat = item.itemTransform;
            }
            var tail = player.Visible ? player.Tail("C04_C07") : null;
            var seated = player.Visible ? player.Tail("C09_C11") : null;
            bool filmHat = tail && seated && player.Tail("C03");
            if (filmHat)
            {
                var felt = new GameObject("C08_BlackHat", typeof(MeshFilter), typeof(MeshRenderer));
                hat = felt.transform;
                hat.SetParent(transform, false);
                hat.localRotation = FilmedHat.Pose(1054, 472, 33, -14);
                felt.GetComponent<MeshFilter>().sharedMesh = Own(FilmedHat.Build());
                var mr = felt.GetComponent<MeshRenderer>();
                var feltShader = bookFinish && bookFinish.isSupported ? bookFinish : player.Catalog.unlit.shader;
                Material Felt(Texture sample)
                {
                    var cloth = Own(new Material(feltShader) { mainTexture = sample });
                    if (feltShader == bookFinish)
                    {
                        cloth.SetFloat("_FilmSurface", sample == tail ? 3 : 2);
                        // Draw the crown before the antialiased rim, so the
                        // rim feathers into felt rather than the lit wall.
                        cloth.renderQueue = sample == tail ? 2997 : 2996;
                    }
                    return cloth;
                }
                mr.sharedMaterials = new[] { Felt(tail), Felt(seated) };
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            else
            {
                if (hat == null)
                    hat = Part("Hat brim", PrimitiveType.Cylinder, Lit(new Color(.05f, .025f, .07f)),
                        Vector3.zero, new Vector3(.44f, .015f, .44f));
                hat.SetParent(transform, true);
                hat.localScale *= .84f;
                hat.localRotation = Quaternion.Euler(0, 220, -7);
            }

            // Measurements use the supplied 1440-square C04 tail, +Z at the centre.
            // C03 shows the same wall before the wig and hat rise. Feather those
            // two small areas over C04 so picking an object up leaves no duplicate.
            if (player.Visible && player.Tail("C03") != null)
            {
                var plate = Overlay(player.Tail("C03"), 2990);
                Patch(plate, 776, 451, 63, 49, .79f);
                Patch(plate, 1067, 453, 113, 84, .81f);
            }

            Vector3 wigSeat = Point(780, 527, 2.35f);
            var wig = tail ? FilmedWig(Overlay(tail, 3000), false) : BuildWig();
            if (tail && player.Tail("C03"))
            {
                _looseCurls = wig.GetComponent<MeshRenderer>();
                _airborneHair = _looseCurls.sharedMaterial;
                _wornHair = Overlay(player.Tail("C03"), 3001);
                var curls = FilmedWig(_wornHair, true);
                curls.SetParent(wig, false);
                _fittedCurls = curls.GetComponent<MeshRenderer>();
                _temple = Overlay(Texture2D.whiteTexture, 2995);
                Patch(_temple, 778, 524, 15, 7, .12f);
            }
            bool projectedBook = tail && seated && bookFinish && bookFinish.isSupported;
            _book = projectedBook ? FilmedBook(tail, bookFinish) : CreateBook(bookPrefab, bookFinish);
            AddBookSound(_book);
            if (tail)
            {
                // Keep the newly revealed side cabinet clear of the filmed orb.
                if (player.Tail("C01_C02"))
                    Patch(Overlay(player.Tail("C01_C02"), 2990), 1236, 612, 44, 86);
                DeskPlate(seated ? seated : tail, true);
                DeskPlate(tail, false);
                _contact = Overlay(Texture2D.whiteTexture, 2993);
                _deskShadow = Patch(_contact, 1325, 1053, 243, 40, .22f, -.205f);
                _brow = Overlay(Texture2D.whiteTexture, 2995);
                Patch(_brow, 1066, 593, 41, 16, .15f, .54f);
            }

            _wig = wig;
            _wigSeat = wigSeat;
            _wigScale = wig.localScale;
            _hat = hat;
            _hatSeat = filmHat ? Point(1068, 586, 1.65f)
                : Point(1050, 565, 1.65f) + new Vector3(.124f, -.071f, 0);
            var hatItem = Item("黑尖帽", hat, Point(1054, 472, 1.65f), _hatSeat);
            hatItem.snapTargetOverride.localRotation = filmHat ? FilmedHat.Pose(1068, 586, 9, -29)
                : Quaternion.AngleAxis(-46, _hatSeat.normalized) * Quaternion.Euler(17, 222, -8);
            lesson.SetStoryItems(
                Item("银白假发", wig, Point(776, 454, 2.35f), wigSeat),
                hatItem,
                Item("棕皮古书", _book, BookHover, BookHome));
        }

        private void LateUpdate()
        {
            // Match the translation-only motion of StoryPlayback's dome.
            if (_head != null) transform.position = _head.position;
            if (_feather && _feather.gameObject.activeSelf) FloatFeather();
            if (_contact)
            {
                Vector3 lifted = _book.localPosition - BookHome;
                float proximity = Mathf.SmoothStep(1, 0, lifted.y/.14f);
                // Throw a softer, wider shadow across the wood as the book
                // rises. Follow the palm laterally without moving the desktop.
                float x = Vector3.Dot(lifted,BookRestRotation * Vector3.right);
                _deskShadow.localRotation = Quaternion.Euler(0,x * 58f,0);
                _contact.SetColor("_BaseColor", new Color(.009f, .004f, .002f, .11f + .69f*proximity));
                float brim = Mathf.SmoothStep(1, 0, Vector3.Distance(_hat.localPosition, _hatSeat)/.18f);
                _brow.SetColor("_BaseColor", new Color(.055f, .015f, .009f, .49f * brim));
            }
            // The airborne wig spreads out. Gather it as the curls settle so
            // they fit the professor's head without covering his eyes.
            if (_wig != null)
            {
                float distance = Vector3.Distance(_wig.localPosition, _wigSeat);
                if (_wornHair)
                {
                    // Start exposing the hairline before the lining reaches the eyes.
                    float t = Mathf.SmoothStep(0, 1, (distance - .028f) / .14f);
                    _looseCurls.enabled = t > .001f;
                    _fittedCurls.enabled = t < .999f;
                    _temple.SetColor("_BaseColor", new Color(.085f, .023f, .012f, .28f * (1 - t)));
                    _airborneHair.SetColor("_BaseColor", new Color(1, 1, 1, t));
                    _wornHair.SetColor("_BaseColor", new Color(1, 1, 1, 1 - t*t));
                }
                else _wig.localScale = _wigScale * Mathf.SmoothStep(.64f, 1, distance / .22f);
            }
#if UNITY_EDITOR
            // The desk is 70 degrees to the right, outside a fixed desktop view.
            // Never steer a tracked camera.
            if (!_head || !_lesson || UnityEngine.XR.XRSettings.isDeviceActive) return;
            bool lookDesk = (_lesson.Restored == 2 && _lesson.BookFocus)
                || (_deskView > 0 && _landedAt > 0 && Time.time < _landedAt + .60f);
            if (_deskView <= 0)
            {
                if (!lookDesk || Vector3.Angle(_head.forward, BookHover) < 18f) return;
                _straightAhead = _head.localRotation;
            }
            _deskView = Mathf.MoveTowards(_deskView, lookDesk ? 1 : 0, Time.deltaTime / .92f);
            var desk = Quaternion.LookRotation(BookHover, Vector3.up);
            if (_head.parent) desk = Quaternion.Inverse(_head.parent.rotation) * desk;
            _head.localRotation = Quaternion.Slerp(_straightAhead, desk, Mathf.SmoothStep(0, 1, _deskView));
#endif
        }

#if UNITY_EDITOR
        private void OnDisable()
        {
            if (_deskView > 0 && _head && !UnityEngine.XR.XRSettings.isDeviceActive)
                _head.localRotation = _straightAhead;
            _deskView = 0;
        }
#endif

        private static Vector3 Point(float x, float y, float radius) =>
            Quaternion.Euler((y - 720f) / 8f, (x - 720f) / 8f, 0) * Vector3.forward * radius;

        // One two-sided mesh with swept barbs and a tapered, slightly bowed shaft.
        // The gaps between vanes stay transparent even over the amber hand glow.
        private void BuildFeather()
        {
            var vertices = new List<Vector3>(600);
            var indices = new List<int>(900);
            var colors = new List<Color>(600);
            Vector3 Stem(float u) => new Vector3(.018f*u*u, .183f*(u-.5f), -.014f*u*(1-u));
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color root, Color tip)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                colors.Add(root); colors.Add(root); colors.Add(tip); colors.Add(tip);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
            const int n = 56;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float v = (i + 1) / (float)n;
                if (u > .16f)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 Tip(float x)
                        {
                            float taper = Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI*(x-.16f)/.84f)), .78f);
                            float cut = .94f + .06f * Mathf.Sin(i * 17f + side);
                            if ((i + side * 3) % 11 == 0) cut *= .68f;
                            return Stem(x) + new Vector3((side > 0 ? .020f : -.026f) * cut,
                                .033f * (1 - x * .44f), .006f) * taper;
                        }
                        Color edge = side > 0 ? new Color(.84f,.77f,.67f,.95f) : new Color(1,.976f,.90f,.97f);
                        Quad(Stem(u),Stem(v),Tip(v),Tip(u),new Color(1,.93f,.76f),edge);
                    }
                }
                Vector3 w = Vector3.right * Mathf.Lerp(.0017f,.00029f,u);
                Vector3 z = Vector3.back * .0007f;
                Quad(Stem(u)-w+z,Stem(v)-w+z,Stem(v)+w+z,Stem(u)+w+z,
                    new Color(.64f,.39f,.14f), new Color(1,.93f,.71f));
            }
            Mesh mesh = Own(new Mesh { name = "C08 · white feather" });
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            _feather = new GameObject("C08_KeptFeather",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            _feather.SetParent(transform,false);
            _feather.GetComponent<MeshFilter>().sharedMesh = mesh;
            _vane = Overlay(Texture2D.whiteTexture, 3003);
            _vane.SetInt("_Cull", (int)CullMode.Off);
            var renderer = _feather.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _vane;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _feather.gameObject.SetActive(false);
        }

        internal void ShowFeather()
        {
            _feather.localPosition = new Vector3(-.22f, .14f, .89f);
            _feather.gameObject.SetActive(true);
            HandMagic.Burst(_feather.position);
        }

        internal void KeepFeather()
        {
            _keptAt = Time.time;
            HandMagic.Burst(_feather.position);
        }

        private void FloatFeather()
        {
            float t = Time.time;
            float lift = _lesson.FeatherLift;
            Vector3 target = _head.position + new Vector3(-.167f,-.038f,.66f);
            if (_keptAt > 0)
            {
                target += Vector3.up * Mathf.SmoothStep(.03f,.16f,(t-_keptAt)/.7f);
            }
            else if (lift > 0)
            {
                Vector3 palm = _lesson.FeatherPalm;
                target = Vector3.Lerp(target, palm + Vector3.up*.132f + _head.forward*.04f,lift);
                HandMagic.Link(palm, _feather.position, lift);
            }
            target += Vector3.up * (.009f * Mathf.Sin(t * 3.4f));
            float approach = 1 - Mathf.Exp(-12f * Time.deltaTime);
            _feather.position = Vector3.Lerp(_feather.position,target,approach);
            var face = Quaternion.LookRotation(_feather.position-_head.position);
            _feather.rotation = face * Quaternion.Euler(12*Mathf.Sin(t*2.1f), 15*Mathf.Sin(t*1.7f),
                48f + 10*Mathf.Sin(t*2.9f) + 22f*lift);
            _vane.SetColor("_BaseColor", Color.Lerp(Color.white, new Color(1.3f,1.05f,.71f),lift));
        }

        private IconicRestoreItem Item(string label, Transform model, Vector3 start, Vector3 target)
        {
            model.localPosition = start;
            var marker = new GameObject(label + " 落点").transform;
            marker.SetParent(transform, false);
            marker.localPosition = target;
            marker.localRotation = model == _book ? BookRestRotation : model.localRotation;
            marker.gameObject.SetActive(false);
            return new IconicRestoreItem
            {
                itemName = label, itemTransform = model, initialPos = marker.position,
                initialRot = marker.rotation, snapTargetOverride = marker,
                ghostOutlineVisual = marker.gameObject, hoverOffset = start - target, snapRadius = .18f
            };
        }

        private Material Overlay(Texture texture, int queue)
        {
            var mat = Own(new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = queue;
            return mat;
        }

        // Project the original silver hair from C04 onto
        // curved, movable surfaces. Both eyes see depth, no CPU texture readback.
        private Transform FilmedWig(Material material, bool worn)
        {
            const int n = 40;
            var verts = new Vector3[(n + 1) * (n + 1)];
            var uv = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var tris = new int[n * n * 6];
            int k = 0;
            var center = worn ? Point(780, 527, 2.35f) : Point(776, 454, 2.35f);
            for (int y = 0; y <= n; y++)
            for (int x = 0; x <= n; x++)
            {
                int i = y * (n + 1) + x;
                float u = 2f * x / n - 1, v = 2f * y / n - 1;
                float r = Mathf.Sqrt(u * u + v * v);
                float depth = Mathf.Sqrt(Mathf.Max(0, 1f - r * r));
                float px = (worn ? 774 : 776) + u * 46;
                float py = (worn ? 532 : 454) + v * 38;
                float alpha = Mathf.SmoothStep(1, 0, (r - .78f) * 5);
                if (worn)
                {
                    // Exclude the professor's face in C03 and leave his raised
                    // hand in C04 in front of the right side of the hair.
                    float face = new Vector2((px-777) / 18f, Mathf.Min(0, py-540) / 19f).magnitude;
                    alpha *= Mathf.SmoothStep(0, 1, (face-.94f)*4)
                        * Mathf.SmoothStep(1, 0, (px-790 + .4f*(py-530))/8f)
                        * Mathf.SmoothStep(1, 0, (py-552)/8);
                }
                else alpha *= 1 - Mathf.SmoothStep(0, 1, (v - .48f) * 5) *
                              Mathf.SmoothStep(1, 0, Mathf.Abs(u) * 3);
                verts[i] = Point(px + (worn ? 6 : 0), py - (worn ? 5 : 0), 2.35f - .09f * depth) - center;
                uv[i] = new Vector2(px / 1440, 1 - py / 1440);
                colors[i] = new Color(1, 1, 1, alpha);
                if (x == n || y == n) continue;
                tris[k++] = i; tris[k++] = i + 1; tris[k++] = i + n + 2;
                tris[k++] = i; tris[k++] = i + n + 2; tris[k++] = i + n + 1;
            }
            var mesh = Own(new Mesh { vertices = verts, uv = uv, colors = colors, triangles = tris });
            mesh.RecalculateNormals();
            var obj = new GameObject(worn ? "C03 hairline" : "Silver curls", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(transform, false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            return obj.transform;
        }

        private Transform BuildWig()
        {
            var hair = Part("Silver curls", PrimitiveType.Sphere, Lit(new Color(.9f, .85f, .78f), 0, .23f),
                Vector3.zero, new Vector3(.35f, .24f, .32f));
            var filter = hair.GetComponent<MeshFilter>();
            var cap = Own(Instantiate(filter.sharedMesh));
            var vertices = cap.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 n = vertices[i].normalized;
                float waves = Mathf.Sin(n.x * 21f + n.z * 9f) * Mathf.Sin(n.y * 15f + n.z * 11f);
                vertices[i] *= 1f + .095f * waves;
                if (n.y < 0) vertices[i].y *= .28f;
                // Recede above the forehead, leave the two side curls longer.
                vertices[i].y += .22f * Mathf.Max(0f, -n.z);
            }
            cap.vertices = vertices;
            cap.RecalculateNormals();
            cap.RecalculateBounds();
            filter.sharedMesh = cap;
            return hair;
        }

        private static readonly Quaternion BookRestRotation = Quaternion.Euler(0, 70, 0);
        private static readonly Vector3 BookHome = Point(1286, 933, .78f);
        // The seal in C04 is 30px higher and 10px left of its place in C09.
        private static readonly Vector3 BookHover = BookHome + BookRestRotation * new Vector3(-.015f, .058f, .009f);

        private Transform FilmedBook(Texture cover, Shader finish)
        {
            // Sections across the actual binding. Each row follows the two
            // visible edges in C04, from the far cover to the bottom endpaper.
            // The page block recedes under the lip. Its depth stays intact for
            // both eyes, including when the player lets go.
            const int columns = 36;
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            var inverse = Quaternion.Inverse(BookRestRotation);
            void Section(float left, float top, float right, float bottom, float depth, float bow = 0)
            {
                int row = points.Count;
                Vector3 aRay = Point(left, top, 1);
                Vector3 bRay = Point(right, bottom, 1);
                for (int i = 0; i <= columns; i++)
                {
                    float u = i / (float)columns;
                    float x = Mathf.Lerp(left, right, u);
                    float y = Mathf.Lerp(top, bottom, u) + bow * 4 * u * (1 - u);
                    // Use the last bit of leather for the short return beyond
                    // the right-hand border of the VR180 source.
                    float mirroredX = 1439 - Mathf.Abs(1439 - x);
                    // Continue each row's grain along the same tangent. Just
                    // reflecting the UV would crease the pages at 90 degrees.
                    float sampleY = y + (mirroredX - x) * (bottom - top) / (right - left);
                    float radius = depth + .055f * Mathf.Pow(2*u - 1, 2);
                    Vector3 direction = Vector3.Lerp(aRay, bRay, u).normalized;
                    points.Add(inverse * (direction * radius - BookHover));
                    uv.Add(new Vector2(mirroredX / 1440, 1 - sampleY/1440));
                    if (row == 0 || i == columns) continue;
                    int a = row + i - columns - 1;
                    triangles.Add(a); triangles.Add(a+1); triangles.Add(row+i+1);
                    triangles.Add(a); triangles.Add(row+i+1); triangles.Add(row+i);
                }
            }
            Section(1114,817, 1340,811, 1.025f, 2);
            Section(1107,819, 1361,821, 1.000f, 3);
            Section(1099,830, 1390,833, .954f, 4);
            Section(1091,850, 1412,846, .895f, 5);
            Section(1094,868, 1433,856, .844f, 5);
            Section(1097,880, 1441,864, .810f, 5);
            Section(1094,898, 1453,871, .769f, 5);
            Section(1097,918, 1464,879, .725f, 5);
            Section(1107,942, 1475,893, .675f, 5);
            Section(1112,968, 1484,905, .621f, 6);
            Section(1116,991, 1484,911, .584f, 5);
            Section(1118,1008, 1479,917, .579f, 5);
            Section(1121,1025, 1479,943, .604f, 8);
            Section(1127,1038, 1480,967, .623f, 8);
            Section(1135,1046, 1483,972, .620f, 8);
            Section(1145,1051, 1484,978, .634f, 9);
            Section(1164,1053, 1479,982, .649f, 8);
            var mesh = Own(new Mesh { name = "C04 · bound leather and page block" });
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            var mat = Own(new Material(finish) { mainTexture = cover });
            mat.SetFloat("_FilmSurface", 1);
            Transform Copy(string title, Vector3 position)
            {
                var obj = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(transform, false);
                obj.transform.SetLocalPositionAndRotation(position, BookRestRotation);
                obj.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return obj.transform;
            }
            // Do not replace the book with a distant patch at the snap event:
            // the seated version shares the exact geometry and optical depth.
            _restingPlate = Copy("Book on desk", BookHome).gameObject;
            _restingPlate.SetActive(false);
            return Copy("C08_DeskBook", BookHover);
        }

        private Transform CreateBook(GameObject prefab, Shader finish)
        {
            Transform model;
            if (prefab != null)
            {
                model = Instantiate(prefab, transform, false).transform;
                // The classroom in the film is lit by the windows at left, not the
                // sky probe from the hidden 3D classroom. Keep T08's own colour atlas.
                if (finish != null && finish.isSupported)
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        Material src = slots[i];
                        var atlas = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : src.mainTexture;
                        if (!atlas) continue;
                        var mat = Own(new Material(finish) { mainTexture = atlas });
                        mat.SetFloat("_Brass", src.name.StartsWith("Brass") ? 1 : 0);
                        slots[i] = mat;
                    }
                    r.sharedMaterials = slots;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            else
            {
                Debug.LogWarning("T08_Book missing. Using the spare bound book.", this);
                model = new GameObject("Bound book").transform;
                model.SetParent(transform, false);
                var leather = Lit(new Color(.19f, .065f, .032f));
                var pages = Lit(new Color(.48f, .29f, .13f));
                void Piece(string title, Material mat, Vector3 pos, Vector3 size)
                {
                    var piece = Part(title, PrimitiveType.Cube, mat, Vector3.zero, size);
                    piece.SetParent(model, false);
                    piece.localPosition = pos;
                }
                Piece("Pages", pages, Vector3.zero, new Vector3(.215f,.052f,.29f));
                Piece("Spine", leather, Vector3.left*.108f, new Vector3(.012f,.06f,.3f));
                foreach (float sign in new[] { -1f, 1f })
                    Piece("Cover", leather, Vector3.up * (.028f*sign), new Vector3(.225f,.006f,.3f));
            }
            model.name = "C08_DeskBook";
            model.localScale = Vector3.one * 1.28f;
            model.localRotation = BookRestRotation;
            return model;
        }

        private void AddBookSound(Transform model)
        {
            _impact = model.gameObject.AddComponent<AudioSource>();
            _impact.playOnAwake = false;
            _impact.spatialBlend = .55f;
            // Damped desk resonance and a soft rustle as the pages settle.
            const int rate = 24000;
            var pcm = new float[rate / 3];
            var random = new System.Random(8);
            float paper = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = (float)i / rate;
                paper = .7f * paper + .3f * ((float)random.NextDouble() * 2 - 1);
                pcm[i] = .26f * Mathf.Sin(690 * t) * Mathf.Exp(-27 * t)
                    + .11f * Mathf.Sin(1160 * t) * Mathf.Exp(-42 * t)
                    + paper * (.26f * Mathf.Exp(-70 * t) + .08f * Mathf.Exp(-28 * Mathf.Abs(t - .065f)));
            }
            _impact.clip = Own(AudioClip.Create("Leather on wood", pcm.Length, 1, rate, false));
            _impact.clip.SetData(pcm, 0);
        }

        public void BookLanded()
        {
#if UNITY_EDITOR
            _landedAt = Time.time;
#endif
            _impact.Play();
            if (_restingPlate == null) return;
            _restingPlate.SetActive(true);
            _book.GetComponent<MeshRenderer>().enabled = false;
        }

        // The film ends partway through the book. Carry the shelf and wood
        // beyond the VR180 edge, covering the reflected book in the rear dome.
        // Leave a wide, dark falloff where the side wall meets the rear.
        private void DeskPlate(Texture texture, bool upper)
        {
            const int cols = 54, rows = 32;
            var vertices = new Vector3[(cols+1)*(rows+1)];
            var uv = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var indices = new int[cols*rows*6];
            int k = 0;
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= cols; i++)
            {
                float x = Mathf.Lerp(1045, 1780, i / (float)cols);
                float y = Mathf.Lerp(upper ? 748 : 934, upper ? 990 : 1165, j / (float)rows);
                float beyond = Mathf.Max(0f, x - 1437f);
                float dim = Mathf.SmoothStep(0, 1, beyond / 260f);
                float u = x - 2*beyond;
                float v;
                float left = 1070 + Mathf.Max(0, y - 884) * .15f;
                float alpha = Mathf.SmoothStep(0, 1, (x-left+18) / 32)
                    * Mathf.SmoothStep(0, 1, (y-748) / 57) * Mathf.SmoothStep(0, 1, (1165-y) / 65)
                    * Mathf.SmoothStep(0, 1, (1780-x) / 92);
                if (upper)
                {
                    // Continue the two rows of bottles behind the book at
                    // their photographed spacing. At the chair, reflect the
                    // exposed strip instead of dragging its last pixel down.
                    float shelf = Mathf.SmoothStep(0, 1, (u - 1270f) / 48f);
                    float cabinet = Mathf.Lerp(606, 816, (y - 748) / 242);
                    v = Mathf.Lerp(821 - Mathf.Abs(821-y), cabinet, shelf);
                    alpha *= Mathf.SmoothStep(0, 1, (990-y)/24);
                }
                else
                {
                    float s = (x-1045)/395;
                    float grain = Mathf.SmoothStep(0, 1, (y-1028)/65);
                    u = 1075 - Mathf.Min(s, 1.56f) * Mathf.Lerp(45, 206, grain);
                    v = 1000 + (y-934)*.72f + s*16;
                    alpha *= Mathf.SmoothStep(0, 1, (y-934)/18);
                }
                int idx = j*(cols+1) + i;
                vertices[idx] = Point(x, y, 8);
                uv[idx] = new Vector2(u / 1440, 1 - v / 1440);
                float shade = 1 - .84f * dim;
                colors[idx] = new Color(shade, shade, shade, alpha);
                if (i == cols || j == rows) continue;
                indices[k++] = idx; indices[k++] = idx+1; indices[k++] = idx+cols+2;
                indices[k++] = idx; indices[k++] = idx+cols+2; indices[k++] = idx+cols+1;
            }
            var mesh = Own(new Mesh { vertices = vertices, uv = uv, colors = colors, triangles = indices });
            var plate = new GameObject("Clear desktop", typeof(MeshFilter), typeof(MeshRenderer));
            plate.transform.SetParent(transform, false);
            plate.GetComponent<MeshFilter>().sharedMesh = mesh;
            plate.GetComponent<MeshRenderer>().sharedMaterial = Overlay(texture, upper ? 2991 : 2992);
        }

        private Transform Patch(Material plate, float cx, float cy, float rx, float ry, float solid = .75f, float slope = 0)
        {
            const int n = 16;
            var positions = new Vector3[(n + 1) * (n + 1)];
            var uv = new Vector2[positions.Length];
            var colors = new Color[positions.Length];
            var triangles = new int[n * n * 6];
            int index = 0;
            for (int y = 0; y <= n; y++)
            for (int x = 0; x <= n; x++)
            {
                int i = y * (n + 1) + x;
                Vector2 p = new Vector2(x * 2f / n - 1, y * 2f / n - 1);
                float u = cx + rx * p.x;
                float v = cy + ry * p.y + slope * (u - cx);
                positions[i] = Point(u, v, 8);
                uv[i] = new Vector2(u / 1440f, 1 - v / 1440f);
                colors[i] = new Color(1, 1, 1, Mathf.SmoothStep(1, 0, (p.magnitude - solid) / (1-solid)));
                if (x == n || y == n) continue;
                triangles[index++] = i;
                triangles[index++] = i + 1;
                triangles[index++] = i + n + 2;
                triangles[index++] = i;
                triangles[index++] = i + n + 2;
                triangles[index++] = i + n + 1;
            }
            var mesh = Own(new Mesh { vertices = positions, uv = uv, colors = colors, triangles = triangles });
            mesh.RecalculateNormals();
            var patch = new GameObject("Classroom background", typeof(MeshFilter), typeof(MeshRenderer));
            patch.transform.SetParent(transform, false);
            patch.GetComponent<MeshFilter>().sharedMesh = mesh;
            patch.GetComponent<MeshRenderer>().sharedMaterial = plate;
            return patch.transform;
        }

        private Material Lit(Color color, float metallic = .02f, float smoothness = .45f)
        {
            var mat = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color });
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private Transform Part(string label, PrimitiveType shape, Material mat, Vector3 pos, Vector3 size)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = label;
            Destroy(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = size;
            return obj.transform;
        }

        private T Own<T>(T asset) where T : Object
        {
            _owned.Add(asset);
            return asset;
        }

        private void OnDestroy()
        {
            foreach (var asset in _owned) if (asset != null) Destroy(asset);
        }
    }
}
