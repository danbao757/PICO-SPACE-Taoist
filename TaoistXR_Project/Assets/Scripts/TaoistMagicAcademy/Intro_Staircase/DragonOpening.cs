using System.Collections;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level2;
using UnityEngine;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TaoistMagicAcademy.Intro
{
    public sealed partial class DragonOpening
    {
        public const string Shot = "DragonOpening";
        public bool Active { get; private set; }
        public float Seconds { get; private set; }
        public Vector3 Heart { get; private set; }
        public Vector3 HeadTarget { get; private set; }
        public Vector3 Orb { get; private set; }
        public int Shots { get; private set; }
        public int Hits { get; private set; }
        public int Misses { get; private set; }
        public int Pushes { get; private set; }
        public int SwordFans { get; private set; }
        public int BladeHits { get; private set; }
        public int ThunderHits { get; private set; }
        public int Blocks { get; private set; }
        public int Hurts { get; private set; }
        public int Incoming { get; private set; }
        public int OrbsBroken { get; private set; }
        public int Dodges { get; private set; }
        public int WeakHits { get; private set; }
        public bool Assisted { get; private set; }
        public bool Defeated { get; private set; }
        public bool Exposed => Seconds < exposedUntil;

        private readonly DragonGestures gestures = new();
        private bool pressed, revealed, roared, launched;
        private float leftStrikeUntil, rightStrikeUntil;
        private GameObject root;
        private Transform eye;
        private AudioSource audio;
        private AudioClip roar, flame, fall, spark, clang, chime, gust;
        private DuelSound sounds;
        private DuelFire fire;
        private MeshRenderer shield, seal;
        private Material rift;
        private static readonly int Pulse = Shader.PropertyToID("_Pulse");
        private static readonly int Move = Shader.PropertyToID("_Move");
        private static readonly int Hit = Shader.PropertyToID("_Hit");

        internal void Press() => pressed = true;

        private MeshRenderer Shell(string name)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.transform.SetParent(root.transform, false);
            ball.name = name;
            Object.Destroy(ball.GetComponent<Collider>());
            var renderer = ball.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            renderer.sharedMaterial = new Material(Resources.Load<Shader>("StoryProps/DragonSphere"));
            return renderer;
        }

        internal IEnumerator Run(StoryPlayback story, TaoistHandPoseDetector hands)
        {
            Active = true;
            eye = story.Head;
            root = new GameObject("Rift · opening");
            root.transform.SetParent(story.transform, false);
            audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0;
            audio.clip = Resources.Load<AudioClip>("DragonSound/Rift");
            var cavern = Resources.Load<AudioClip>("DragonSound/Cavern");
            roar = Resources.Load<AudioClip>("DragonSound/Roar");
            flame = Resources.Load<AudioClip>("DragonSound/Flame");
            fall = Resources.Load<AudioClip>("DragonSound/Fall");
            spark = Resources.Load<AudioClip>("DuelSound/DrawHeat");
            clang = Resources.Load<AudioClip>("DuelSound/BronzeImpact");
            gust = Resources.Load<AudioClip>("DuelSound/WingBeat");
            chime = Resources.Load<AudioClip>("DuelSound/AirChime");
            sounds = new DuelSound(root.transform);
            fire = new DuelFire(null, "Rift · spell trails");
            shield = Shell("Rift · guard");
            seal = Shell("Rift · hostile orb");
            rift = new Material(Resources.Load<Shader>("StoryProps/DragonRift"));
            rift.SetTexture("_Plate", Resources.Load<Texture2D>("StoryProps/DragonPlate"));
            story.SetFrontOverride(rift);
            story.StartCoroutine(story.Play(Shot, 0, null, 0, () => revealed = true));
            while (!revealed && story.IsPlaying) yield return null;
            if (story.IsPlaying && story.Visible)
            {
                audio.Play();
                audio.PlayOneShot(cavern, .53f);
                while (story.IsPlaying)
                {
                    float dt = Time.unscaledDeltaTime;
                    float film = (float)story.PlaybackTime;
                    float last = Seconds;
                    Seconds = Mathf.Max(last, Mathf.Clamp(last + dt, film, film + .042f));
                    // Loosen the pose only after a missed defence or if the player
                    // hasn't found either counter yet. Never conjure a tracked hand.
                    float help = Mathf.Clamp01(.4f * Hurts + (Blocks + OrbsBroken == 0
                        ? Mathf.InverseLerp(4.5f, 11.5f, Seconds) : 0));
                    gestures.Sample(dt, eye, hands, help);
                    Tick(story, film, Seconds - last);
                    yield return null;
                }
                story.Hint("");
                yield return story.Fade(true, .18f);
            }
            story.SetFrontOverride(null);
            Debug.Log($"[Dragon] shots={Shots} hits={Hits} missed={Misses} dodges={Dodges} incoming={Incoming} " +
                $"blocked={Blocks} hurt={Hurts} orbs={OrbsBroken} pushes={Pushes} weak={WeakHits} " +
                $"fans={SwordFans} blades={BladeHits} thunder={ThunderHits} assist={Assisted}");
            Dispose();
            story.Preload(HallStoryDirector.ArrivalShot);
        }

        private void Controls()
        {
            var left = gestures.Left;
            var right = gestures.Right;
            bool guard = false;
            bool mouseHold = false, mouseRelease = false;
            if (left.Fire) Shoot(left.Tip, left.Direction);
            if (right.Fire) Shoot(right.Tip, right.Direction);
            if (pressed || left.Push || right.Push)
            {
                Vector3 palm = left.Push ? left.Palm : right.Push ? right.Palm :
                    eye.TransformPoint(.16f, -.15f, .4f);
                if (Seconds >= nextPalm)
                {
                    if (left.Push) leftStrikeUntil = Seconds + .55f;
                    if (right.Push) rightStrikeUntil = Seconds + .55f;
                }
                Push(palm);
                pressed = false;
            }
            guard = (left.Guard && Seconds >= leftStrikeUntil) || (right.Guard && Seconds >= rightStrikeUntil);
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            if (!UnityEngine.XR.XRSettings.isDeviceActive)
            {
                var mouse = Mouse.current;
                guard |= mouse?.rightButton.isPressed == true;
                mouseHold = mouse?.middleButton.isPressed == true;
                mouseRelease = mouse?.middleButton.wasReleasedThisFrame == true;
                if (mouse?.leftButton.isPressed == true && Seconds >= nextMouse)
                {
                    nextMouse = Seconds + .24f;
                    Ray ray = eye.GetComponent<Camera>().ScreenPointToRay(mouse.position.ReadValue());
                    Vector3 origin = eye.TransformPoint(.18f, -.13f, .45f);
                    float depth = orbActive ? Vector3.Distance(ray.origin, Orb) : 7;
                    Shoot(origin, (ray.GetPoint(depth) - origin).normalized);
                }
            }
#endif
            GatherBlades(left.Holding, right.Holding, left.Release, right.Release, mouseHold, mouseRelease);
            if (guard && !guarding && Seconds > nextGuardSound)
            {
                nextGuardSound = Seconds + .48f;
                sounds.Seal();
            }
            guarding = guard;
        }

#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        private float nextMouse;
#endif
        internal void Dispose()
        {
            if (!Active) return;
            Active = false;
            fire?.Dispose();
            sounds?.Dispose();
            if (shield) Object.Destroy(shield.sharedMaterial);
            if (seal) Object.Destroy(seal.sharedMaterial);
            Object.Destroy(rift);
            Object.Destroy(root);
            audio = null;
            roar = flame = fall = spark = clang = chime = gust = null;
            sounds = null;
            fire = null;
        }
    }
}
