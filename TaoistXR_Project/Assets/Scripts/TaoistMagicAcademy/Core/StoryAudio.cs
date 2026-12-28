using System.Collections.Generic;
using UnityEngine;

namespace TaoistMagicAcademy.Core
{
    /// <summary>Central runtime audio helper for Resources/StoryAudio/Voice and SFX.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StoryAudio : MonoBehaviour
    {
        private static StoryAudio _instance;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        private AudioSource _voice;
        private AudioSource _sfx;
        private Transform _speaker;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetStatics()
        {
            _instance = null;
            Cache.Clear();
        }

        private static StoryAudio Ensure()
        {
            if (_instance != null) return _instance;
            var host = new GameObject("Taoist Story Audio");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<StoryAudio>();
            _instance.enabled = false;
            // Keep the voice independent of both the 2D effects and the lifetime of a scene portrait.
            var voice = new GameObject("Story Voice");
            voice.transform.SetParent(host.transform, false);
            _instance._voice = CreateSource(voice);
            _instance._voice.dopplerLevel = 0f;
            _instance._voice.spread = 0f;
            _instance._voice.rolloffMode = AudioRolloffMode.Linear;
            _instance._voice.minDistance = 3f;
            _instance._voice.maxDistance = 14f;
            _instance._sfx = CreateSource(host);
            return _instance;
        }

        private static AudioSource CreateSource(GameObject host)
        {
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.bypassReverbZones = true;
            return src;
        }

        public static AudioClip LoadVoice(string id) => Load("StoryAudio/Voice/" + id);
        public static AudioClip LoadSfx(string id) => Load("StoryAudio/SFX/" + id);

        private static AudioClip Load(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!Cache.TryGetValue(path, out var clip))
            {
                clip = Resources.Load<AudioClip>(path);
                Cache[path] = clip;
            }
            return clip;
        }

        public static float PlayVoice(string id, float volume = 1f) => PlayVoiceAt(id, null, volume);

        public static float PlayVoiceAt(string id, Transform speaker, float volume = 1f, float startSeconds = 0f)
        {
            var clip = LoadVoice(id);
            if (clip == null) return 0f;
            var audio = Ensure();
            audio._voice.Stop();
            audio.SetSpeaker(speaker);
            audio._voice.clip = clip;
            audio._voice.volume = volume;
            startSeconds = Mathf.Clamp(startSeconds, 0f, clip.length);
            if (startSeconds > 0f) audio._voice.timeSamples = Mathf.Min(clip.samples - 1, Mathf.RoundToInt(startSeconds * clip.frequency));
            audio._voice.Play();
            return clip.length - startSeconds;
        }

        private void SetSpeaker(Transform speaker)
        {
            _speaker = speaker;
            enabled = speaker != null;
            _voice.spatialBlend = enabled ? 1f : 0f;
            _voice.transform.position = enabled ? speaker.position : Vector3.zero;
        }

        private void LateUpdate()
        {
            // The frame can be lifted and swapped while its line is still playing.
            if (_speaker != null) _voice.transform.position = _speaker.position;
            else StopVoice();
        }

        public static bool IsVoicePlaying => _instance != null && _instance._voice != null && _instance._voice.isPlaying;

        public static void StopVoice()
        {
            if (_instance == null || _instance._voice == null) return;
            _instance._voice.Stop();
            _instance._voice.clip = null;
            _instance.SetSpeaker(null);
        }

        public static void PlaySfx(string id, float volume = 0.9f)
        {
            var clip = LoadSfx(id);
            if (clip == null) return;
            Ensure()._sfx.PlayOneShot(clip, volume);
        }

        public static AudioSource EnsureSfxSource(Component owner, AudioSource existing)
        {
            if (existing != null) return existing;
            var src = owner.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.bypassReverbZones = true;
            return src;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
