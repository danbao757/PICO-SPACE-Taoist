using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>防御课双手描盾。每只手独立经过下缘、外侧、上缘，最后允许双手先后到达。</summary>
    internal sealed class BaguaTrace
    {
        private const float Radius = .18f;
        private const float GuideDepth = .46f;
        private const float SealRadius = .42f;
        private static readonly int Flow = Shader.PropertyToID("_Flow");
        private static readonly int[] Symbols = { 7, 3, 5, 1, 0, 4, 2, 6 };
        private readonly Transform _root;
        private readonly Transform _shield;
        private readonly Material _ink;
        private readonly Mesh _arcMesh;
        private readonly Mesh _sealMesh;
        private int _leftStep, _rightStep;
        private float _lastProgress, _start, _leftInk, _rightInk;
        private float _guideDrop;
        private bool _hasTrace;

        public BaguaTrace(Transform owner, GameObject shield)
        {
            _root = new GameObject("BaguaTrace").transform;
            _root.SetParent(owner, false);
            Hide();

            var shader = Resources.Load<Shader>("StoryProps/BaguaLacquer");
            _ink = new Material(shader) { name = "Bagua · amber and gold leaf" };
            _arcMesh = BuildFace(_root, Radius, true);
            if (shield == null) return;

            // Disable the original solid bars, disc and billboard particle burst.
            // The translucent seal, impact ripples and sparks share one draw.
            foreach (Transform part in shield.transform) part.gameObject.SetActive(false);
            _shield = new GameObject("Bagua · eight gates").transform;
            _shield.SetParent(shield.transform, false);
            _sealMesh = BuildFace(_shield, SealRadius, false);
        }

        // Separate sectors let the fragment program use the local coordinates
        // of a trigram without atan2, dynamic indexing or a high resolution atlas.
        private Mesh BuildFace(Transform parent, float radius, bool guide)
        {
            const int slices = 12;
            // The guide is an annulus. Only the deployed shield needs radial
            // subdivisions for the physical bow and travelling impact wave.
            int rings = guide ? 1 : 9;
            int stride = rings + 1;
            var positions = new List<Vector3>(8 * (slices + 1) * stride);
            var polar = new List<Vector4>(positions.Capacity);
            var indices = new List<int>(8 * slices * 6 * rings);
            for (int gate = 0; gate < 8; gate++)
            {
                var rotation = Quaternion.AngleAxis(gate * 45f, Vector3.forward);
                for (int i = 0; i <= slices; i++)
                {
                    float angle = (i / (float)slices - .5f) * Mathf.PI / 4f;
                    var axis = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                    for (int j = 0; j <= rings; j++)
                    {
                        float r = guide ? .8f + .4f * j : 1.32f * j / rings;
                        int v = positions.Count;
                        positions.Add(rotation * (axis * (radius * r)));
                        polar.Add(new Vector4(axis.x * r, axis.y * r, gate, Symbols[gate]));
                        if (i == 0 || j == 0) continue;
                        indices.Add(v - stride - 1); indices.Add(v - stride); indices.Add(v);
                        if (j == 1 && !guide) continue;
                        indices.Add(v - stride - 1); indices.Add(v); indices.Add(v - 1);
                    }
                }
            }
            var mesh = new Mesh { name = parent.name };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, polar);
            mesh.SetTriangles(indices, 0);
            if (!guide) mesh.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2.64f, radius * 2.64f, .12f));
            mesh.UploadMeshData(true);
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = parent.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        public void Dispose()
        {
            Object.Destroy(_ink);
            Object.Destroy(_arcMesh);
            Object.Destroy(_sealMesh);
            if (_shield != null) Object.Destroy(_shield.gameObject);
            if (_root != null) Object.Destroy(_root.gameObject);
        }

        public void Illuminate(float age, float impactAge = -1f, bool precise = false,
            bool hold = false, bool missed = false)
        {
            if (_shield == null) return;
            if (hold && impactAge > .60f) impactAge = -1f;
            float response = hold ? (missed ? -3f : -2f) : precise ? 1f : -1f;
            _ink.SetVector(Flow, new Vector4(age, impactAge, -1f, response));
            // Carry the drawn rim away from the fingers before the spell lands.
            float unfurl = _hasTrace ? Mathf.SmoothStep(0f, 1f, age / .31f) : 1f;
            _shield.localPosition = Vector3.Lerp(
                _shield.parent.InverseTransformPoint(_root.position), Vector3.zero, unfurl);
            _shield.localScale = Vector3.one * Mathf.Lerp(Radius / SealRadius, 1f, unfurl);
        }

        public void Hide()
        {
            _hasTrace = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(false);
            _leftStep = _rightStep = 0;
            _leftInk = _rightInk = 0f;
        }

        public bool Trace(Transform head, TaoistHandPoseDetector hands)
        {
            if (head == null || hands == null) return false;
            if (Time.time - _lastProgress > 4f && (_leftStep > 0 || _rightStep > 0)) Hide();
            if (!_root.gameObject.activeSelf)
            {
                Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < 0.1f) return false;
                _root.rotation = Quaternion.LookRotation(forward);
                // Keep both starting points on-screen in the narrower desktop view.
                var view = head.GetComponent<Camera>();
                _guideDrop = view != null && !view.stereoEnabled
                    ? Mathf.Clamp(GuideDepth * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) - Radius - .025f, 0f, .14f)
                    : .14f;
                _root.gameObject.SetActive(true);
                _start = Time.time;
            }
            _root.position = head.position + _root.forward * GuideDepth + Vector3.down * _guideDrop;
            _ink.SetVector(Flow, new Vector4(Time.time - _start, -1f, _leftInk, _rightInk));
            if (!hands.IsLeftHandTracked || !hands.IsRightHandTracked ||
                hands.IsLeftPinching || hands.IsRightPinching) return false;

            Vector3 l = _root.InverseTransformPoint(hands.LeftIndexTipPose.position);
            Vector3 r = _root.InverseTransformPoint(hands.RightIndexTipPose.position);
            bool started = _leftStep != 0 || _rightStep != 0;
            if (!started && !hands.BothPalmsOutward) return false;
            Advance(l, -1f, ref _leftStep, ref _leftInk);
            Advance(r, 1f, ref _rightStep, ref _rightInk);
            return _leftStep == 3 && _rightStep == 3 && l.y > 0.05f && r.y > 0.05f &&
                   Vector3.Distance(l, r) < 0.20f;
        }

        private void Advance(Vector3 point, float side, ref int step, ref float ink)
        {
            if (Mathf.Abs(point.z) > 0.25f || point.magnitude > 0.44f) return;
            float x = side * point.x;
            int before = step;
            if (step == 0 && point.y < -0.055f && Mathf.Abs(x) < 0.16f) step = 1;
            else if (step == 1 && x > 0.105f && Mathf.Abs(point.y) < 0.15f) step = 2;
            else if (step == 2 && point.y > 0.075f && Mathf.Abs(x) < 0.14f) step = 3;
            if (step != before) _lastProgress = Time.time;
            if (step == 0) return;
            float progress = Mathf.Atan2(Mathf.Max(0f, x), -point.y) / Mathf.PI;
            ink = step == 3 ? 1f : Mathf.Max(ink, Mathf.Clamp(progress, .025f, step == 1 ? .5f : .96f));
        }
    }
}
