using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>Short stereo cues mixed to the D01–D03 film levels, with the hall reflections baked in.</summary>
    internal sealed class DuelSound
    {
        private readonly AudioSource _source, _spatial;
        private readonly AudioClip _heat, _bronze, _glass, _ring;
        private readonly AudioClip _cast, _seal, _reflect, _throw, _charge, _strike;

        public DuelSound(Transform owner)
        {
            // A dedicated source lets a retry cancel lingering tails without muting dialogue or the stamp.
            _source = owner.gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.bypassReverbZones = true;
            _cast = Resources.Load<AudioClip>("DuelSound/Cast");
            _seal = Resources.Load<AudioClip>("DuelSound/Seal");
            _reflect = Resources.Load<AudioClip>("DuelSound/Reflect");
            _throw = Resources.Load<AudioClip>("DuelSound/Throw");
            _charge = Resources.Load<AudioClip>("DuelSound/Charge");
            _strike = Resources.Load<AudioClip>("DuelSound/Strike");
            _spatial = Emitter(owner, "Duel · point of impact");
            _heat = Resources.Load<AudioClip>("DuelSound/DrawHeat");
            _bronze = Resources.Load<AudioClip>("DuelSound/BronzeImpact");
            _glass = Resources.Load<AudioClip>("DuelSound/GlassFall");
            _ring = Resources.Load<AudioClip>("DuelSound/AirChime");
        }

        internal static AudioSource Emitter(Transform owner, string label)
        {
            var source = new GameObject(label).AddComponent<AudioSource>();
            source.transform.SetParent(owner, false);
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1;
            source.maxDistance = 10;
            source.dopplerLevel = 0;
            return source;
        }

        public void Heat(Vector3 position) => At(position, _heat, .57f);
        public void Wave(Vector3 position) => At(position, _heat, .34f);
        public void Chime(Vector3 position) => At(position, _ring, .52f);
        public void Miss(Vector3 position) => At(position, _glass, .28f);
        public void Shatter(Vector3 position) => At(position, _glass, .68f);
        public void Impact(Vector3 position, bool precise)
        {
            At(position, _bronze, precise ? .82f : .64f);
            if (precise) At(position, _ring, .32f);
        }

        private void At(Vector3 position, AudioClip clip, float volume)
        {
            if (!_spatial || !clip) return;
            _spatial.transform.position = position;
            _spatial.PlayOneShot(clip, volume);
        }

        public void Cast() => Play(_cast);
        public void Seal() => Play(_seal);
        public void Reflect() => Play(_reflect);
        public void Throw() => Play(_throw);
        public void Charge() => Play(_charge);
        public void Strike() => Play(_strike);

        private void Play(AudioClip cue)
        {
            if (_source && _source.isActiveAndEnabled && cue) _source.PlayOneShot(cue);
        }

        public void Stop()
        {
            if (_source) _source.Stop();
            if (_spatial) _spatial.Stop();
        }

        public void Dispose()
        {
            Stop();
            if (_source) Object.Destroy(_source);
            if (_spatial) Object.Destroy(_spatial.gameObject);
        }
    }
}
