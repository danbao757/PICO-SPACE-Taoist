using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level2;
using UnityEngine;

namespace TaoistMagicAcademy.Level3
{
    // The flight path moves past the player. Never write to the tracked
    // camera or its origin, even for a full 360-degree barrel roll.
    internal sealed class FlightSkyway
    {
        internal const float Duration = 18f;
        internal const string Shot = "E12_Lap";
        internal bool Filmed { get; }
        internal bool Active { get; private set; }
        internal float Seconds { get; private set; }
        internal bool Sprinted { get; private set; }

        readonly StoryPlayback player;
        readonly FlyingSwordSplineRig rig;
        readonly DuelFire trails;
        readonly Material sky;
        readonly Texture2D clouds;
        readonly FlightSpireCourse course;
        readonly AudioSource wind, chime, wings;
        readonly AudioClip bell;
        readonly int pathId = Shader.PropertyToID("_FlightPath");
        readonly int effectId = Shader.PropertyToID("_Effect");

        const float SprintStart = 12.4f, SprintEnd = 16.68f;
        double revealedAt;
        float sprintAt, distance, lean, held;
        bool prompt;
        FlightMoves.PalmPush left, right;

        internal FlightSkyway(Transform parent, StoryPlayback playback, FlyingSwordSplineRig sword,
            DuelFire marks, AudioSource air, AudioSource point, AudioSource wingAudio, AudioClip chimeClip)
        {
            player = playback;
            rig = sword;
            trails = marks;
            wind = air;
            chime = point;
            wings = wingAudio;
            bell = chimeClip;
            Filmed = player.Has(Shot);
            if (Filmed) return; // Only older catalogs need the procedural course.
            var shader = Resources.Load<Shader>("StoryProps/CloudPass");
            if (!shader || !shader.isSupported) return;
            sky = new Material(shader);
            // Use only open sky above the pursuit. The live winged ball is separate.
            sky.SetTexture("_Sunset", player.Tail("E19_E21"));
            clouds = SkyNoise();
            sky.SetTexture("_Weather", clouds);
            course = new FlightSpireCourse(parent);
        }

        internal void Enter()
        {
            if ((!Filmed && !sky) || !rig.SwordVisual) return;
            Active = rig.InSkyway = true;
            revealedAt = StoryPlayback.PlaybackClock;
            Seconds = distance = held = lean = 0;
            sprintAt = -20;
            Sprinted = prompt = false;
            left = right = default;
            player.Hint("");
            if (!Filmed) player.SetFrontOverride(sky);
            wings.volume = 0;
            trails.Clear();
            Debug.Log($"[Flight] Entered lap on {player.ShotId}");
        }

        static float Ease(float x) => Mathf.SmoothStep(0,1,x);

        bool Push()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current?.bKey.wasPressedThisFrame == true) return true;
#endif
            var hands = rig.Hands;
            if (!hands) return false;
            var origin = player.Head.position;
            float a = left.Sample(hands.Left.Fresh && !hands.IsLeftPinching,
                hands.LeftPalmNormal, hands.LeftPalmPose.position-origin, Seconds);
            float b = right.Sample(hands.Right.Fresh && !hands.IsRightPinching,
                hands.RightPalmNormal, hands.RightPalmPose.position-origin, Seconds);
            held = Mathf.Min(a,b);
            return held >= 1;
        }

        internal void Tick(FlightRoll motion)
        {
            float dt = Time.deltaTime;
            // As in FlightWind, stale 4K frame timestamps must not freeze a
            // gesture window and then skip the player's push on decoder catch-up.
            float clock = Filmed ? Mathf.Max((float)(StoryPlayback.PlaybackClock - revealedAt), (float)player.PlaybackTime)
                                 : Seconds + dt;
            Seconds = Mathf.Clamp(clock, Seconds, Duration);
            float t = Seconds;
            if (t >= SprintStart && t < SprintEnd && !Sprinted)
            {
                if (!prompt) { player.Hint("双掌冲刺"); prompt = true; }
                if (Push())
                {
                    Sprinted = true;
                    sprintAt = t;
                    rig.TriggerSwordBoost();
                    player.Hint("破云冲刺");
                    chime.pitch = 1.30f;
                    chime.transform.position = player.Head.position + new Vector3(0,.1f,1.2f);
                    if (bell) chime.PlayOneShot(bell,.56f);
                    Debug.Log($"[Flight] Lap sprint t={t:F2}");
                }
            }
            if (prompt && t >= (Sprinted ? sprintAt+.88f : SprintEnd))
            {
                player.Hint("");
                prompt = false;
            }

            float reveal = Ease((t-.32f)/.68f)*Ease((Duration-t-.32f)/.68f);
            float roll = motion.Angle, kick = motion.Kick;
            float boost = sprintAt < 0 ? 0 : Ease((t-sprintAt)/.38f)*Ease((Duration-t)/1.25f);
            float flash = Ease(1-(t-sprintAt)/.91f);
            lean = Mathf.Lerp(lean, Mathf.Clamp(rig.Lean/.13f,-1,1), 1-Mathf.Exp(-7*dt));
            float speed = 12.6f + 4*kick + 9*boost + 4*flash;
            distance += speed*dt;
            var eye = player.Head;
            if (!Filmed)
            {
                float open = Ease(t/.94f)*Ease((Duration-t)/.94f);
                float x = (Mathf.Sin(t*.76f)*1.75f + lean*.57f + motion.Direction*kick*.75f)*reveal;
                float y = (Mathf.Sin(t*.96f)*.55f - boost*.42f)*reveal;
                sky.SetVector(pathId,new Vector4(x,y,distance,open));
                sky.SetVector(effectId,new Vector4(t,boost,flash,roll));
                course.Draw(eye.position,distance,x,y,reveal);
            }
            // Absolute rotation, not a rotation integrated into the next frame's bank.
            Transform blade = rig.SwordVisual;
            float radius = .96f - reveal*.31f - (1-reveal)*.26f*kick;
            Quaternion twist = Quaternion.AngleAxis(-roll*Mathf.Rad2Deg,Vector3.forward);
            blade.position = eye.position + twist*new Vector3(lean*.048f,-radius,
                .58f+reveal*(.23f+.09f*boost)+(.35f-.15f*reveal)*kick);
            blade.localRotation = twist*Quaternion.Euler(-reveal*5f,reveal*lean*4f,-lean*11f);
            wind.transform.position = eye.position + new Vector3(-.6f*lean + Mathf.Sin(roll)*.9f,.15f,.7f);
            wind.volume = .11f + .075f*kick + .1f*boost + .06f*flash;
            wind.pitch = .97f + .026f*(speed-12f);
            // In the 18 s cut the filmed ball leaves to the right, then returns
            // with the ring beyond the arch. Fly the live ball only in that gap.
            Vector3 lead = Vector3.zero;
            float from = Filmed ? 2.34f : .51f;
            float to = Filmed ? 11.52f : Duration-.51f;
            if (rig.HasHingedWings && t > from && t < to)
            {
                float near = Ease((t-from)/1.1f)*Ease((to-t)/1.38f);
                float depth = Mathf.Lerp(3.35f,1.32f+.35f*Mathf.Cos(t*1.51f)-.19f*boost,near);
                lead = new Vector3((.257f*Mathf.Sin(1.68f*t)+.05f*Mathf.Sin(4.7f*t))*near,
                    .116f+near*.096f*Mathf.Cos(t*2.1f),1)*depth;
                if (Filmed) lead = Quaternion.AngleAxis(95f*(1f-near), Vector3.up)*lead;
                rig.RevealPrize(eye.position+lead,1);
                wings.transform.position = eye.position+lead;
                wings.volume = .112f*near;
                wings.pitch = 1 + .18f*boost;
            }
            else if (rig.HasHingedWings)
            {
                rig.HideBall();
                wings.volume = 0;
            }
            float cueTime = prompt && !Sprinted ? t-SprintStart : -1;
            // Complete one turn even on a late sprint so a roll can continue through the cut.
            float phase = Sprinted ? 2*Mathf.PI*Ease((t-sprintAt)/(Duration-sprintAt)) : 0;
            trails.Skyway(eye,blade,t,distance,reveal,roll,kick,boost,phase,flash,lead,
                cueTime,Sprinted,held,lean,Filmed);
            if (!Filmed && t >= Duration) Exit();
        }

        internal void Exit()
        {
            if (!Active) return;
            Active = rig.InSkyway = false;
            player.Hint("");
            if (!Filmed) player.SetFrontOverride(null);
            rig.HideBall();
            wings.volume = 0f;
            trails.Clear();
            Debug.Log($"[Flight] Exited lap t={Seconds:F2} sprint={Sprinted} travel={distance:F1}m");
        }

        internal void Dispose()
        {
            if (rig) rig.InSkyway = false;
            course?.Dispose();
            if (sky) Object.Destroy(sky);
            if (clouds) Object.Destroy(clouds);
        }

        // Periodic noise and slopes packed once, shared by the moving cloud layers.
        static Texture2D SkyNoise()
        {
            const int size = 256, m = size-1;
            var samples = new float[size*size];
            var pixels = new Color32[size*size];
            var random = new System.Random(4321);
            for (int tile=8; tile<=size; tile*=2)
            {
                var field = new float[tile*tile];
                for (int i=0;i<field.Length;++i) field[i] = (float)random.NextDouble()-.5f;
                float scale = (float)tile/size;
                float amplitude = .76f*Mathf.Pow(8f/tile,.82f);
                for (int y=0; y<size; ++y)
                {
                    int a = (int)(y*scale);
                    float v = Ease(y*scale-a);
                    int b = ((a+1)%tile)*tile;
                    a *= tile;
                    for (int x=0;x<size;++x)
                    {
                        int u = (int)(x*scale), w = (u+1)%tile;
                        float f = Ease(x*scale-u);
                        float upper = field[a+u]+f*(field[a+w]-field[a+u]);
                        float lower = field[b+u]+f*(field[b+w]-field[b+u]);
                        samples[y*size+x] += (upper+v*(lower-upper))*amplitude;
                    }
                }
            }
            for (int y=0; y<size; ++y)
            for (int x=0; x<size; ++x)
            {
                int i = y*size+x;
                float dx = samples[y*size+((x+1)&m)]-samples[y*size+((x-1)&m)];
                float dz = samples[((y+1)&m)*size+x]-samples[((y-1)&m)*size+x];
                pixels[i] = new Color(.5f+samples[i], .5f+dx*2.7f, .5f+dz*2.7f, (float)random.NextDouble());
            }
            var tex = new Texture2D(size,size,TextureFormat.RGBA32,true,true)
            { name="Cloud density and gradient", wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Trilinear };
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }
    }
}
