using UnityEngine;
using UnityEngine.Rendering;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Level1_Charms
{
    internal sealed class PalmBook
    {
        private const float LiftTime = .46f;
        private const float SwapAfterLoss = .45f;
        private SpellAssist assist;
        private bool right, lowered;
        private float peak, lost, lifting;
        private Vector3 liftFrom, palm;
        internal bool Engaged { get; private set; }
        internal string Hint => Engaged
            ? (assist.Relaxed ? "手掌往下移一点" : "手掌向下移动，放回古书")
            : (assist != null && assist.Relaxed ? "看向古书，捏合一次" : "掌心朝上，托起古书");

        internal void Reset()
        {
            assist?.Hide();
            assist = null;
            Engaged = lowered = false;
            lost = lifting = 0;
        }

        // Another item has focus. Keep the accumulated book time but do not
        // carry an old grip across the change of target.
        internal void Suspend() => assist?.Tick(default, SpellDemo.PalmUp, false);

        internal bool Sample(TaoistHandPoseDetector hands, Transform gaze, IconicRestoreItem book,
            CharmsLandingGlow halo, float lowerDistance)
        {
            var model = book.itemTransform;
            assist ??= new SpellAssist(StoryPlayback.Active, hands);
            var demo = Engaged ? SpellDemo.Lower : assist.Relaxed ? SpellDemo.Pinch : SpellDemo.PalmUp;
            if (!assist.Tick(model.position, demo)) return false;
            float light = Engaged ? 1f : (assist.Enhanced ? .90f : .66f) + .10f * Mathf.Sin(4f * Time.time);
            halo.Show(book, 2, light);

            // Pinch, timeout and lowering all enter the very same landing routine.
            if (assist.Expired || (assist.Looking && assist.Pinch)) return true;
            if (!Engaged)
            {
                if (!assist.Looking) return false;
                right = !hands.IsRightPinching && assist.PalmUp(true);
                if (!right && (hands.IsLeftPinching || !assist.PalmUp(false))) return false;
                Engaged = true;
                liftFrom = model.localPosition;
                palm = (right ? hands.RightPalmPose : hands.LeftPalmPose).position;
                peak = palm.y;
                HandMagic.Burst(model.position + Vector3.up * .05f);
            }

            // A roll or lost sample cannot drop the item. Once supported, only
            // vertical translation matters. Let the other hand take over if needed.
            if (!(right ? hands.Right : hands.Left).Fresh)
            {
                lost += assist.Delta;
                if (lost >= SwapAfterLoss && assist.PalmUp(!right))
                {
                    right = !right;
                    peak = (right ? hands.RightPalmPose : hands.LeftPalmPose).position.y;
                }
            }
            if ((right ? hands.Right : hands.Left).Fresh)
            {
                lost = 0;
                palm = (right ? hands.RightPalmPose : hands.LeftPalmPose).position;
                peak = Mathf.Max(peak, palm.y);
                // Latch even a single fast downward movement during the lift.
                lowered |= peak - palm.y >= lowerDistance * (assist.Relaxed ? .6f : 1f);
            }
            lifting = Mathf.Min(LiftTime, lifting + assist.Delta);
            book.placement.Support(liftFrom, palm - gaze.position, lifting / LiftTime, assist.Delta);
            if (lost == 0) HandMagic.Link(palm, model.position, .74f);
            return lifting >= LiftTime && (lowered || (assist.Strong && assist.PalmUp(right)));
        }
    }

    // C08 is a filmed classroom. The actors and desk live in the image, so a
    // physics raycast into the scene cannot find their surfaces. Work in the
    // foreground's translation-only coordinate frame, using the photographed
    // airborne and seated anchor points as the safe range for each object.
    internal sealed class CharmsPlacement
    {
        private readonly Transform model, seat;
        private readonly Quaternion airborneRotation;
        private readonly Vector3 lift, across, originalScale;
        private Vector3 landScale;
        private Quaternion landRotation;
        private readonly float lateralLimit;
        private readonly float travel, radius;
        private readonly bool book, hat;
        private float inversion;

        internal Vector3 Offset => model.localPosition - seat.localPosition;
        internal bool CloseEnough => Offset.sqrMagnitude <= radius * radius;
        internal bool Upright => inversion < 16f;
        internal Vector3 Air => lift * travel;
        internal Vector3 Across => across;

        // C08's cover is a full-size projected mesh. Shrink it on approach and
        // keep it outside the near plane, without imposing limits on the gesture.
        internal void Support(Vector3 start, Vector3 palm, float progress, float dt)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(palm, Vector3.up);
            float reach = horizontal.magnitude;
            Vector3 direction = reach > .04f ? horizontal / reach : seat.localRotation * Vector3.forward;
            float height = Mathf.Clamp(palm.y + .125f, -.48f, .12f);
            var hover = direction * Mathf.Clamp(reach, .32f, .75f) + Vector3.up * height;
            float ease = Mathf.SmoothStep(0, 1, progress);
            float follow = 1 - Mathf.Exp(-21f * dt);
            var desired = Vector3.Lerp(start, hover, ease) + Vector3.up * (.30f * ease * (1 - ease));
            float tilt = -22f * Mathf.InverseLerp(-.16f, .12f, height);
            var facing = Quaternion.LookRotation(direction) * Quaternion.Euler(tilt, 0, 0);
            model.SetLocalPositionAndRotation(Vector3.Lerp(model.localPosition, desired, follow),
                Quaternion.Slerp(airborneRotation, facing, ease));
            model.localScale = originalScale * Mathf.Lerp(1, .46f, ease);
        }

        internal void BeginBookReturn()
        {
            landScale = model.localScale;
            landRotation = model.localRotation;
        }

        internal CharmsPlacement(IconicRestoreItem item, int index)
        {
            model = item.itemTransform;
            seat = item.snapTargetOverride;
            airborneRotation = model.localRotation;
            originalScale = model.localScale;
            book = index == 2;
            hat = index == 1;
            travel = Mathf.Max(.001f, item.hoverOffset.magnitude);
            lift = item.hoverOffset / travel;
            across = Vector3.Cross(lift, seat.localPosition).normalized;
            lateralLimit = book ? .032f : .12f;
            // A fixed 18 cm grab radius encloses the book even at full hover.
            radius = Mathf.Min(item.snapRadius, travel * .48f);
        }

        internal void Hover(float phase)
        {
            float bob = Mathf.Sin(phase) * (book ? .002f : .008f);
            if (hat) inversion = Mathf.MoveTowards(inversion, 154f, 246f * Time.deltaTime);
            Drag(lift * (travel + bob), 7f);
        }

        internal void Turn(float wristDegrees)
        {
            // Magnify a comfortable twist of either wrist. Keep the crown
            // above the actor's face until the brim is the lower edge again.
            float turn = Mathf.SmoothStep(154f, 0f, Mathf.InverseLerp(6f, 58f, wristDegrees));
            inversion = Mathf.MoveTowards(inversion, turn, 480f * Time.deltaTime);
        }

        // The airborne curls are already above the professor. A player can
        // lower them onto the crown, or simply aim and release from above.
        private float wigReadyUntil, crownUntil;
        internal bool WigReady => WigAtCrown || Time.time <= wigReadyUntil;
        internal bool WigAtCrown => Time.time <= crownUntil;

        internal void ResetWigGrip() => wigReadyUntil = crownUntil = -1f;

        internal void AimWig(float side, float pull, float down, bool aimed)
        {
            // Measure lateral intent before clamping the mesh. The hand can
            // point below the actor once it has lowered the wig into place.
            float width = Mathf.Abs(side);
            float lower = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.012f, .078f, down));
            float centering = 1f - Mathf.InverseLerp(.16f, .27f, width);
            bool near = lower * centering >= .55f || (CloseEnough && width <= .19f);
            if (width > .27f) ResetWigGrip();
            else
            {
                // Allow a small sideways twitch as the thumb and index separate.
                if (near && down >= .025f) crownUntil = Time.time + .16f;
                if (aimed) wigReadyUntil = Time.time + .16f;
            }
            var floating = Air + across * Mathf.Clamp(side, -.31f, .31f)
                - seat.localPosition.normalized * Mathf.Clamp(pull, .035f, .38f);
            var desired = Vector3.Lerp(floating, Air * .12f, WigAtCrown ? 1f : lower * centering);
            model.localPosition = seat.localPosition +
                Vector3.Lerp(Offset, desired, 1 - Mathf.Exp(-13f * Time.deltaTime));
        }

        internal void Toss(Vector3 from, Vector3 destination, float t, float rollFrom = 0, float rollTo = 0,
            float height = .24f)
        {
            float arc = 4f * t * (1 - t);
            model.localPosition = seat.localPosition + Vector3.Lerp(from, destination, t)
                + Vector3.up * (arc * height);
            float roll = Mathf.SmoothStep(rollFrom,rollTo,t) + arc * 12f;
            model.localRotation = Quaternion.AngleAxis(roll, seat.localPosition.normalized)
                * seat.localRotation;
        }

        internal void Drag(Vector3 desired, float speed)
        {
            // Keep the last part of the descent for the assisted landing.
            // Tracking outliers cannot push the brim through a face, or the
            // spine through the wood. Re-clamp the smoothed pose as well.
            // Dragging a long way *beside* the target must not count as a
            // successful drop just because the visible model cannot go there.
            float offAxis = Mathf.Abs(Vector3.Dot(desired, across)) / lateralLimit;
            float floor = Mathf.SmoothStep(.24f, .75f, offAxis - 1.1f);
            if (hat) floor = Mathf.Max(floor, Mathf.SmoothStep(.24f, .99f, (inversion - 12f) / 92f));
            Vector3 constrained = Constrain(desired, floor);
            SetPose(Vector3.Lerp(Offset, constrained, 1f - Mathf.Exp(-speed * Time.deltaTime)));
        }

        internal void Land(Vector3 from, float progress)
        {
            if (hat) inversion = Mathf.MoveTowards(inversion, 0, 410f * Time.deltaTime);
            // Centre first, then let the already level prop settle vertically.
            float centre = Mathf.SmoothStep(1f, 0f, progress / .60f);
            float descend = Mathf.SmoothStep(1f, 0f, progress);
            if (!hat && !book)
            {
                // A carefully placed wig must never bounce back into the air.
                model.localPosition = seat.localPosition + from * descend;
                model.localRotation = Quaternion.Slerp(model.localRotation,seat.localRotation,progress);
                return;
            }
            if (book)
            {
                // Arc clear of the wood even when the hand is below desk level.
                float arc = 4f * descend * (1f - descend) * Mathf.Max(.085f, -from.y);
                Vector3 p = new Vector3(from.x * centre, from.y * descend + arc, from.z * centre);
                model.SetLocalPositionAndRotation(seat.localPosition + p,
                    Quaternion.Slerp(landRotation, seat.localRotation, 1 - centre));
                model.localScale = Vector3.Lerp(landScale, originalScale, 1 - centre);
                return;
            }
            SetPose(across * (Vector3.Dot(from, across) * centre)
                  + lift * (Vector3.Dot(from, lift) * descend));
        }

        private Vector3 Constrain(Vector3 delta, float minHeight)
        {
            float h = Mathf.Clamp(Vector3.Dot(delta, lift) / travel, minHeight, 1.24f);
            float width = lateralLimit * Mathf.SmoothStep(0f, 1f, (h - .24f) / .56f);
            return lift * (h * travel) + across * Mathf.Clamp(Vector3.Dot(delta, across), -width, width);
        }

        private void SetPose(Vector3 delta)
        {
            Vector3 offset = Constrain(delta, 0f);
            float h = Vector3.Dot(offset, lift) / travel;
            var rotation = Quaternion.Slerp(seat.localRotation, airborneRotation,
                Mathf.SmoothStep(0f, 1f, (h - .25f) / .75f));
            if (hat) rotation *= Quaternion.AngleAxis(inversion, Vector3.forward);
            model.SetLocalPositionAndRotation(seat.localPosition + offset, rotation);
        }

        internal float Glow
        {
            get
            {
                float d = Offset.magnitude / radius;
                return Mathf.SmoothStep(1f, 0f, (d - .82f) / .18f) * Mathf.SmoothStep(0f, 1f, d / .60f);
            }
        }
    }

    // A single feathered annulus, shared across the three consecutive returns.
    // Draw behind the hair and felt, with no shadow caster or post effects.
    internal sealed class CharmsLandingGlow
    {
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly Transform ring;
        private Transform cover;

        internal CharmsLandingGlow(Transform foreground)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) return;
            material = new Material(shader) { renderQueue = 2998 };
            material.SetFloat("_Surface", 1);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.One);
            material.SetInt("_SrcBlendAlpha", (int)BlendMode.Zero);
            material.SetInt("_DstBlendAlpha", (int)BlendMode.One);
            material.SetInt("_ZWrite", 0);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);

            const int count = 56;
            float[] radii = { .25f, .65f, .91f, 1f, 1.09f, 1.34f };
            float[] alpha = { 0f, .15f, .42f, 1f, .41f, 0f };
            var points = new Vector3[count * radii.Length];
            var colors = new Color[points.Length];
            var indices = new int[count * (radii.Length - 1) * 6];
            int k = 0;
            for (int i = 0; i < count; ++i)
            {
                float a = 2 * Mathf.PI * i / count;
                var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                for (int j = 0; j < radii.Length; ++j)
                {
                    int v = i + j * count;
                    points[v] = radial * radii[j];
                    colors[v] = new Color(1, 1, 1, alpha[j]);
                    if (j == 0) continue;
                    int next = j * count + (i + 1) % count;
                    indices[k++] = v; indices[k++] = v-count; indices[k++] = next;
                    indices[k++] = next; indices[k++] = v-count; indices[k++] = next-count;
                }
            }
            mesh = new Mesh { name = "C08 soft halo", vertices = points, colors = colors, triangles = indices };
            mesh.UploadMeshData(true);
            var go = new GameObject("C08 landing light", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ring = go.transform;
            ring.SetParent(foreground, false);
            Hide();
        }

        internal void Show(IconicRestoreItem item, int index, float guide = 0)
        {
            float intensity = Mathf.Max(guide,item.placement.Glow);
            if (!ring || intensity < .005f) { Hide(); return; }
            var seat = item.snapTargetOverride;
            Vector3 point = seat.localPosition;
            var facing = Quaternion.LookRotation(point, seat.localRotation * Vector3.up);
            if (index == 2)
            {
                // C04's front cover edge is ~125 px lower than the seal and
                // slopes up to the right. Let light spill onto the wood there.
                ring.localRotation = facing * Quaternion.Euler(15.5f, 0f, 9f);
                ring.localPosition = ring.localRotation * Vector3.forward * point.magnitude;
                ring.localScale = new Vector3(.249f, .053f, 1);

                // The leather cover and the landing spot share one additive mesh.
                if (!cover)
                {
                    cover = Object.Instantiate(ring, ring.parent, false);
                    cover.name = "C08 book seal";
                }
                var model = item.itemTransform;
                float size = model.localScale.x;
                cover.SetPositionAndRotation(model.TransformPoint(new Vector3(0, .058f, .018f)),
                    model.rotation * Quaternion.Euler(90, 0, 0));
                cover.localScale = new Vector3(.136f * size, .126f * size, 1);
                if (!cover.gameObject.activeSelf) cover.gameObject.SetActive(true);
                // Connect the near edge to the visible lip of the desk. A line
                // to the actual snap point would be buried inside the book.
                HandMagic.Link(model.TransformPoint(new Vector3(-.17f, .054f, -.09f)),
                    ring.position - ring.right * .14f - ring.forward * .16f, intensity);
            }
            else
            {
                if (cover && cover.gameObject.activeSelf) cover.gameObject.SetActive(false);
                ring.localRotation = facing;
                ring.localPosition = point + facing * Vector3.up * .024f;
                ring.localScale = index == 1 ? new Vector3(.22f, .043f, 1) : new Vector3(.18f, .05f, 1);
            }
            material.SetColor("_BaseColor", new Color(1f,.75f,.32f,intensity * (index == 2 ? .68f : .43f)));
            if (!ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (cover && cover.gameObject.activeSelf) cover.gameObject.SetActive(false);
            if (ring && ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
        }

        internal void Dispose()
        {
            if (cover) Object.Destroy(cover.gameObject);
            if (ring) Object.Destroy(ring.gameObject);
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }
    }
}
