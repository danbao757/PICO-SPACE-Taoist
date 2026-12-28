using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>
    /// D03 and D04 show the same wand on the red cloth. Keep the actual pixels
    /// while it is still, and only replace them while the wand is in motion.
    /// All coordinates below are in the 1440-square, 180-degree source take.
    /// </summary>
    internal sealed class FilmedDuelWand
    {
        private readonly Transform _dome;
        private readonly MeshRenderer _cloth, _wand;
        private readonly Material _material;
        private readonly Pose _rest;
        private readonly float _halfLength;
        private Pose _release;
        private float _raised;
        private bool _handoff;
        private bool _fromHand;
        private bool _sharedGrip;
        private Pose _lastGrip;
        private readonly Material _hall;
        private static readonly int WandMask = Shader.PropertyToID("_WandMask");
        private static readonly int Shadow = Shader.PropertyToID("_WandShadow");

        public FilmedDuelWand(Transform dome, MeshRenderer cloth, Texture frame, Material hall, Texture emptyTable)
        {
            _hall = hall;
            _hall.SetTexture("_EmptyTable", emptyTable);
            _dome = dome;
            _cloth = cloth;
            var tip = Point(787, 1072, .52f);
            var grip = Point(794, 966, .82f);
            _halfLength = Vector3.Distance(grip, tip) * .5f;
            _rest = new Pose((grip + tip) * .5f, Quaternion.LookRotation(grip - tip));
            _release = _rest;

            var obj = new GameObject("D03 · Professor's wand", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(dome, false);
            obj.GetComponent<MeshFilter>().sharedMesh = BuildMesh(_halfLength);
            // The wood samples stay on D03 even after D04 starts playing.
            _material = new Material(Resources.Load<Shader>("StoryProps/WandWalnut")) { name = "D03 · Wand grain" };
            _material.SetTexture("_BaseMap", frame);
            _wand = obj.GetComponent<MeshRenderer>();
            _wand.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _wand.sharedMaterial = _material;
            Hide();
        }

        // The director owns and releases all mesh filters below its dome.
        public void Dispose() => Object.Destroy(_material);

        public void Hide()
        {
            _hall.SetVector(WandMask, Vector4.zero);
            _hall.SetVector(Shadow, Vector4.zero);
            _wand.enabled = _cloth.enabled = false;
            _raised = 0;
            _handoff = false;
            _release = _rest;
        }

        public void Follow(bool held, Transform hand)
        {
            if (held && hand != null)
            {
                // Match the filmed grasp point, not the resting hand down by the
                // professor's hip. Keep the grip clear of the pinching fingers.
                Vector3 delta = _dome.InverseTransformPoint(hand.position) - Point(791,1019,.68f);
                float lift = Mathf.SmoothStep(0,1,delta.y / .105f);
                // Pivot the shaft around the live pinch until D04 takes the grip.
                _release = new Pose(_dome.InverseTransformPoint(hand.position),
                    Quaternion.Slerp(_rest.rotation,Presented(0,0).rotation,lift));
                _raised = Mathf.MoveTowards(_raised, 1f, Time.deltaTime / .085f);
            }
            else if (_raised > 0f)
            {
                // Losing tracking or missing the handoff settles the same
                // prop back onto the cloth, ready for a second pickup.
                _raised = Mathf.MoveTowards(_raised, 0f, Time.deltaTime / .30f);
            }
            if (_raised > 0f)
            {
                var pose = Blend(_rest, _release, Mathf.SmoothStep(0, 1, _raised));
                Show(pose);
                float contact = 1-Mathf.SmoothStep(0,1,Vector3.Distance(pose.position,_rest.position)/.12f);
                _hall.SetVector(Shadow, new Vector4(791f,1019f,.06f,contact));
            }
            else if (_wand.enabled)
                Hide();
        }

        // D03 runs at 24 fps. The retimed wrist opens on frame 6, and the
        // measured D03 rest pose takes over again once the last roll stops.
        public void Drop(float seconds)
        {
            float frame = seconds * 24f;
            if (frame < 6f || frame >= 28f)
            {
                if (_wand.enabled) Hide();
                return;
            }
            float fly = Mathf.Clamp01((frame - 6f) / 10f);
            float roll = Mathf.Clamp01((frame - 16f) / 12f);
            float travel = (1 - roll) * (1 - roll);
            // The handle leads out of the open hand. End the spin on a
            // horizontal tangent, then dissipate energy in two small hops.
            Vector3 start = Point(991, 743, 1.25f);
            Vector3 impact = _rest.position + new Vector3(.115f, 0, .048f);
            Vector3 centre = Vector3.Lerp(start, impact, fly);
            centre.y += .81f * fly * (1f - fly);
            centre.x -= .29f * fly * (1f - fly);
            float bounce = roll < .42f ? .032f * Hop(roll / .42f) :
                .007f * Hop((roll - .42f) / .26f);
            if (fly >= 1) centre = Vector3.Lerp(_rest.position, impact, travel) + Vector3.up * bounce;
            Quaternion turn = Quaternion.AngleAxis(32f * travel, Vector3.up) * _rest.rotation;
            // Bank the spinning plane down to the table so neither end
            // swings through the velvet as the wand lands.
            Vector3 up = turn * Vector3.up;
            Vector3 normal = Vector3.Slerp(new Vector3(.54f,-.08f,.84f), up,
                Mathf.SmoothStep(0, 1, (fly - .53f) / .47f));
            Quaternion spin = Quaternion.AngleAxis(357f * (1f - fly), normal);
            Quaternion bank = Quaternion.FromToRotation(up, normal);
            Show(new Pose(centre, spin * bank * turn * Quaternion.AngleAxis(-165f * travel, Vector3.forward)));
            _cloth.enabled = false;
            _hall.SetVector(WandMask, new Vector4(frame, 0, 0, 0));
            float shade = Mathf.SmoothStep(0, 1, (fly - .56f) / .44f) * (1 - bounce * 16f);
            _hall.SetVector(Shadow, new Vector4(791f + 95f * travel, 1019f - 18f * travel, .06f + .65f * travel, shade));
        }

        private static float Hop(float t) => Mathf.Max(0, 4f * t * (1f - t));

        public void BeginHandoff(Texture video)
        {
            _fromHand = _wand.enabled;
            _sharedGrip = false;
            _release = _fromHand
                ? new Pose(_wand.transform.localPosition, _wand.transform.localRotation)
                : _rest;
            _cloth.sharedMaterial.SetTexture("_BaseMap", video);
            _handoff = true;
        }

        public void Handoff(float seconds, Vector3? pinch)
        {
            if (!_handoff) return;
            float frame = Mathf.Round(seconds * 24f);
            if (frame >= 29f)
            {
                Hide();
                return;
            }

            // Keep the tip on the player's side. The handle meets the
            // fingertips, then turns WITH the wrist after the player lets go.
            // The recorded shaft takes over in the motion blur of frame 29.
            float pull = Mathf.SmoothStep(0, 1, (frame - 24f) / 5f);
            float close = Mathf.SmoothStep(0, 1, (frame - 15f) / 6f);
            var offer = Presented(Mathf.SmoothStep(0,1,(frame - 7f)/12f), pull);
            if (_fromHand && pinch.HasValue && frame <= 23)
            {
                // D04's receiving fingers are filmed. Pivot a rigid shaft around
                // their grip so that its axis still crosses the live pinch.
                var forward = offer.rotation * Vector3.forward;
                var grip = offer.position + forward * _halfLength;
                var axis = grip - _dome.InverseTransformPoint(pinch.Value);
                float length = axis.magnitude;
                if (length > .025f)
                {
                    axis /= length;
                    offer.position = grip-axis*_halfLength;
                    offer.rotation = Quaternion.FromToRotation(forward,axis)*offer.rotation;
                    if (length > _halfLength*2)
                        TaoistMagicAcademy.Core.HandMagic.Link(pinch.Value,
                            _dome.TransformPoint(grip-axis*(_halfLength*2)),.6f);
                }
                else if (_sharedGrip) offer = _lastGrip;
                _lastGrip = offer;
                _sharedGrip = true;
            }
            else if (_sharedGrip)
            {
                // Join the photographed withdrawal only after the player releases.
                offer = Blend(_lastGrip,offer,Mathf.SmoothStep(0,1,(frame-23f)/5f));
            }
            Show(Blend(_release, offer, Mathf.SmoothStep(0, 1, frame / (_fromHand ? 8f : 13f))));
            _cloth.enabled = false;
            _hall.SetVector(WandMask, new Vector4(0, 1, close, Mathf.Max(0, frame - 25f)));
        }

        private Pose Presented(float contact, float pull)
        {
            // Stop the visible wood at the near edge of the curling fingers.
            // The last few centimetres of the grip are behind the filmed hand.
            Vector3 grip = Point(831 - 54 * contact + 58 * pull, 943 + 60 * contact - 8 * pull, .70f);
            Vector3 toward = (grip - Point(660, 1030, .426f)).normalized;
            Vector3 back = (grip - Point(865, 1070, .42f)).normalized;
            Vector3 axis = Vector3.Slerp(toward,back,pull);
            return new Pose(grip - axis * _halfLength, Quaternion.LookRotation(axis));
        }

        private void Show(Pose pose)
        {
            _wand.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            _wand.enabled = _cloth.enabled = true;
        }

        private static Pose Blend(Pose a, Pose b, float t) =>
            new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));

        private static Vector3 Point(float x, float y, float radius) =>
            Quaternion.Euler((y - 720f) / 8f, (x - 720f) / 8f, 0) * Vector3.forward * radius;

        private static Mesh BuildMesh(float halfLength)
        {
            // Each ring follows the centreline of the actual wood strip,
            // with a raised collar at y=1011. Avoid the bordering velvet.
            // The grip is the +Z end, as for the fallback glTF.
            var profile = new[]
            {
                // D03 source x, y, radius in mm
                new Vector3(787, 1072, 0), new Vector3(787, 1071, 2.2f),
                new Vector3(788.4f, 1053, 2.9f), new Vector3(789.8f, 1033, 3.5f),
                new Vector3(791.1f, 1016, 4.1f), new Vector3(791.6f, 1014, 5.4f),
                new Vector3(792, 1011, 6.1f), new Vector3(792, 1009, 5.8f),
                new Vector3(792, 1006, 4.7f), new Vector3(792.5f, 991, 5.2f),
                new Vector3(793.3f, 974, 5.8f), new Vector3(794, 971, 7.1f),
                new Vector3(794, 968, 7.4f), new Vector3(794, 966, 5.1f),
                new Vector3(794, 966, 0)
            };
            const int sides = 16;
            var positions = new Vector3[profile.Length * sides];
            var uvs = new Vector2[positions.Length];
            var colors = new Color[positions.Length];
            var triangles = new int[(profile.Length - 2) * 6 * sides];
            int write = 0;
            for (int i = 0; i < profile.Length; i++)
            {
                var ring = profile[i];
                // Invert the perspective shortening of the far end of the prop.
                float u = (1072f - ring.y) / 106f;
                float t = .52f * u / Mathf.Lerp(.82f, .52f, u);
                for (int j = 0; j < sides; j++)
                {
                    int k = i * sides + j;
                    float angle = 2f * Mathf.PI * j / sides;
                    float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                    positions[k] = new Vector3(x * ring.z * .001f, y * ring.z * .001f,
                        (2f * t - 1) * halfLength);
                    float offset = x * Mathf.Min(2f, ring.z * .38f);
                    uvs[k] = new Vector2((ring.x + .5f + offset) / 1440f, 1 - (ring.y + .5f) / 1440f);
                    float light = .65f + .35f * y + .60f * Mathf.Pow(Mathf.Max(y,0), 12);
                    colors[k] = new Color(light, light, light, 1f);
                    if (i == profile.Length - 1) continue;
                    int next = i * sides + (j + 1) % sides;
                    if (i > 0)
                    {
                        triangles[write++] = k;
                        triangles[write++] = next;
                        triangles[write++] = k + sides;
                    }
                    if (i < profile.Length - 2)
                    {
                        triangles[write++] = next;
                        triangles[write++] = next + sides;
                        triangles[write++] = k + sides;
                    }
                }
            }
            var mesh = new Mesh { name = "D03 · Turned wood", vertices = positions,
                uv = uvs, colors = colors, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
