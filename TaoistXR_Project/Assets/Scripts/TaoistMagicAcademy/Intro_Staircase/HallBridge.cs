using System.Collections;
using TaoistMagicAcademy.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaoistMagicAcademy.Intro
{
    // HallLanding is the 1440-square VR180 frame at the end of the approach.
    // At eye height 1.82 m the post feet (652,996) and (989,994) define a
    // hinge. The arch floor is centred at (890,712) on a different axis.
    public sealed class HallBridge : MonoBehaviour
    {
        private static readonly Vector3 Pivot = new Vector3(.5444f, -1.82f, 2.4224f);
        private static readonly Quaternion Hinge = Quaternion.Euler(0, 11.866f, 0);
        private static readonly Vector3 DoorBase = Pivot + Hinge * HallStonework.End;
        private static readonly Quaternion DoorFacing = Hinge * HallStonework.DoorYaw;
        private static readonly int Reveal = Shader.PropertyToID("_Reveal");
        private static readonly int DoorBlend = Shader.PropertyToID("_DoorBlend");
        private Transform eye, stairs, opening, landingFrame;
        private RotatingStaircaseHallController hall;
        private Material stone, classroom;
        private Mesh bridgeMesh, doorMesh, landingMesh;
        private bool useStone;
        private float heldRise, charge, sealedAt = -10;
        private static readonly int Runes = Shader.PropertyToID("_Runes");

        internal void Gather(float rise, float lift, TaoistHandPoseDetector hands, bool crouched)
        {
            if (hall.Docked) { charge = 0; return; }
            if (!hall.Docking && !crouched) heldRise = 0;
            else heldRise = Mathf.Max(heldRise, rise*.32f + lift*.18f);
            charge = crouched ? (hands ? .65f+.35f*lift : .32f) : hands ? .32f : 0;
            if (hands == null || !stairs) return;
            Vector3 core = stairs.TransformPoint(HallStonework.End*(.12f+.38f*lift));
            HandMagic.Link(hands.LeftPalmPose.position,core-stairs.right*.82f,charge);
            HandMagic.Link(hands.RightPalmPose.position,core+stairs.right*.82f,charge);
        }

        internal void Seal()
        {
            sealedAt = Time.time;
            HandMagic.Burst(stairs.TransformPoint(HallStonework.End*.76f));
            StoryAudio.PlaySfx("Sfx_AllSettleWhoosh",.42f);
        }

        public void Build(StoryPlayback player, RotatingStaircaseHallController controller, Texture2D landing)
        {
            eye = player.Head;
            hall = controller;
            stairs = new GameObject("B09 · Moving flight").transform;
            landingFrame = new GameObject("B09 · Fixed landing").transform;
            landingFrame.SetParent(transform, false);
            opening = new GameObject("B09 · Classroom through arch").transform;
            stairs.SetParent(transform, false);
            opening.SetParent(transform, false);
            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var limestone = Resources.Load<Shader>("StoryProps/HallLimestone");
            useStone = limestone && limestone.isSupported;
            stone = Surface(useStone ? limestone : unlit, landing);
            classroom = Surface(unlit, player.Poster("C01_C02"));
            bridgeMesh = HallStonework.Build();
            doorMesh = new Mesh { name = "B09 arch" };
            Attach(stairs, bridgeMesh, stone);
            landingMesh = HallStonework.BuildLanding(Pivot, Hinge);
            Attach(landingFrame, landingMesh, stone);
            Attach(opening, doorMesh, classroom);
            opening.gameObject.SetActive(false);
            ShowLanding(0);
            LateUpdate();
        }

        internal void ShowLanding(float progress)
        {
            bool visible = progress > (useStone ? .01f : .5f);
            stairs.gameObject.SetActive(visible);
            landingFrame.gameObject.SetActive(visible);
            if (useStone) stone.SetFloat(Reveal, progress);
        }

        private void LateUpdate()
        {
            if (!eye || !stairs) return;
            // Keep the same centre as the filmed hemisphere in both eyes.
            // Only the far end rises. No lift or slide at the player's feet.
            float impulse = Mathf.Clamp01((Time.time-sealedAt)/.62f);
            float press = sealedAt>0 ? Mathf.SmoothStep(0,1,impulse) : 0;
            float progress = 1-(1-hall.DockProgress)*(1-heldRise)*(1-press*.92f);
            float pitch = 13f * (1f - progress);
            if (useStone) stone.SetVector(Runes,new Vector4(charge*(1-hall.DockProgress),progress,impulse,1-impulse));
            // Leave the filmed hall unobstructed until the stairs reach the arch.
            if (useStone) stone.SetFloat(DoorBlend, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.84f, 1f, hall.DockProgress)));
            landingFrame.SetPositionAndRotation(eye.position + Pivot, Hinge);
            stairs.SetPositionAndRotation(eye.position + Pivot, Hinge * Quaternion.AngleAxis(pitch, Vector3.right));
            opening.SetPositionAndRotation(eye.position + DoorBase, DoorFacing);
        }

        private static Material Surface(Shader shader, Texture texture)
        {
            var material = new Material(shader);
            material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
            return material;
        }

        private static void Attach(Transform root, Mesh mesh, Material material)
        {
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Reveal a slice of the actual C01 first frame through the arch as the
        // stone doors slide apart. UVs stay fixed, so the room never stretches.
        public IEnumerator Open()
        {
            const int columns = 32;
            var v = new Vector3[(columns + 1) * 2];
            var uv = new Vector2[v.Length];
            var tris = new int[columns * 6];
            for (int i = 0; i < columns; i++)
            {
                int k = i * 2, t = i * 6;
                tris[t] = k; tris[t+1] = k+1; tris[t+2] = k+2;
                tris[t+3] = k+2; tris[t+4] = k+1; tris[t+5] = k+3;
            }
            opening.gameObject.SetActive(true);
            for (float t = 0; ; t += Time.deltaTime / .85f)
            {
                float width = Mathf.SmoothStep(.002f, 1f, t);
                for (int i = 0; i <= columns; i++)
                {
                    float u = width * (2f * i / columns - 1);
                    float x = u * HallStonework.OpeningHalfWidth;
                    float h = 2.67f - .26f * Mathf.Abs(u) - .57f * u * u;
                    v[i*2] = new Vector3(x, 0, 0);
                    v[i*2+1] = new Vector3(x, h, 0);
                    uv[i*2] = new Vector2(.515f + x * .15f, .335f);
                    uv[i*2+1] = uv[i*2] + Vector2.up * (h * .15f);
                }
                doorMesh.vertices = v;
                doorMesh.uv = uv;
                if (t == 0) doorMesh.triangles = tris;
                doorMesh.RecalculateBounds();
                if (t >= 1) break;
                yield return null;
            }
        }

        private void OnDestroy()
        {
            Destroy(stone);
            Destroy(classroom);
            Destroy(bridgeMesh);
            Destroy(landingMesh);
            Destroy(doorMesh);
        }
    }
}
