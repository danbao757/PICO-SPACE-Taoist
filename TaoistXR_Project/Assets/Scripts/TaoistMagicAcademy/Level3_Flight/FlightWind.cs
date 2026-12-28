using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level2;
using Cue = TaoistMagicAcademy.Level3.FlightMoves.Cue;
using UnityEngine;

namespace TaoistMagicAcademy.Level3
{
    // Challenges start on the first presented frame. No waits, no writes to
    // camera/rig transforms and no virtual prize superimposed on the film.
    internal sealed class FlightWind
    {
        private readonly StoryPlayback _player;
        private readonly FlyingSwordSplineRig _rig;
        private readonly DuelFire _marks = new(null, "Flight · sword inlay");
        private readonly AudioSource _air, _wings, _point;
        private readonly AudioClip _chime, _lock;
        private readonly FlightMoves _moves = new();
        private string _shot;
        private float _hit, _bank, _time, _revealedAt;
        private bool _active, _prompt, _catching;
        private int _charge, _misses;
        private Cue _displayed;

        public int Hits { get; private set; }
        public bool EnhancedBoost { get; private set; }
        internal FlightSkyway Skyway { get; }
        internal FlightRoll Roll { get; } = new();
        readonly AudioSource _rollChime;

        public FlightWind(Transform parent, StoryPlayback player, FlyingSwordSplineRig rig)
        {
            _player = player;
            _rig = rig;
            _point = DuelSound.Emitter(parent,"Flight · target");
            _rollChime = DuelSound.Emitter(parent,"Flight · roll");
            _wings = DuelSound.Emitter(parent,"Flight · wings");
            _air = DuelSound.Emitter(parent,"Flight · wind");
            _air.clip = Resources.Load<AudioClip>("DuelSound/Tailwind");
            _wings.clip = Resources.Load<AudioClip>("DuelSound/WingBeat");
            _air.loop = _wings.loop = true;
            _chime = Resources.Load<AudioClip>("DuelSound/AirChime");
            _lock = Resources.Load<AudioClip>("DuelSound/CaseLatch");
            Skyway = new FlightSkyway(parent, player, rig, _marks, _air, _point, _wings, _chime);
        }

        internal void SummonSeal(Pose seal, float seconds, bool enhanced, float cast = -1f)
            => _marks.SummonSeal(_player.Head, seal, _rig.SwordVisual, seconds, enhanced, cast);

        internal void ClearSeal() => _marks.Clear();

        public void Begin(string shot)
        {
            _marks.Clear();
            _shot = shot;
            _revealedAt = Time.unscaledTime;
            _time = 0;
            _moves.Begin(shot, _charge);
            _displayed = Cue.None;
            _hit = -1;
            _prompt = false;
            _active = true;
            if (!_air.isPlaying && _air.clip) { _air.volume = 0; _air.Play(); }
            if (!_wings.isPlaying && _wings.clip) { _wings.volume = 0; _wings.Play(); }
        }

        public void BeginCatch()
        {
            if (_prompt) _player.Hint("");
            _prompt = false;
            _catching = true;
            _marks.Clear();
        }

        public void Caught()
        {
            _active = _catching = false;
            _marks.Clear();
            _wings.pitch = 1.22f;
            _wings.volume = .20f;
            _air.Stop();
        }

        public void Lock(Vector3 seat)
        {
            _wings.Stop();
            _point.pitch = 1;
            _point.transform.position = seat;
            if (_lock) _point.PlayOneShot(_lock,.64f);
            HandMagic.Burst(seat);
        }

        public void Dispose()
        {
            Skyway.Dispose();
            _marks.Dispose();
        }

        public void Tick()
        {
            if (!_player.Head) return;
            if (_rig.CurrentStage == FlightClassStage.ReturningSnitch)
            {
                _wings.transform.position = _rig.PrizePosition;
                _wings.volume = Mathf.MoveTowards(_wings.volume,.025f,.32f*Time.unscaledDeltaTime);
                return;
            }
            if (!_active) return;
            var eye = _player.Head;
            bool wasRolling = Roll.Active;
            if (Roll.Tick(_rig.Hands, eye.position, !_catching))
            {
                _rollChime.transform.position = eye.position + new Vector3(.55f*Roll.Direction,.1f,1.2f);
                _rollChime.pitch = Roll.Direction < 0 ? 1.11f : 1.21f;
                if (_chime) _rollChime.PlayOneShot(_chime,.50f);
                Debug.Log($"[Flight] Free roll {Roll.Count} side={Roll.Direction} on {_player.ShotId} t={_player.PlaybackTime:F2}");
            }
            if (Skyway.Active)
            {
                Skyway.Tick(Roll);
                return;
            }
            if (Roll.Active && _rig.SwordVisual)
            {
                // UpdateSwordInFilm has already restored this frame's unrolled pose.
                var blade = _rig.SwordVisual;
                var twist = Quaternion.AngleAxis(-Roll.Angle*Mathf.Rad2Deg,Vector3.forward);
                var offset = blade.position - eye.position;
                offset.y += .26f*Roll.Kick;
                offset.z += .35f*Roll.Kick;
                blade.position = eye.position + twist*offset;
                blade.localRotation = twist*blade.localRotation;
            }
            if (_catching)
            {
                // Finish the last turn without accepting new input over the prize.
                if (wasRolling) _marks.FinishRoll(eye,Roll.Angle,Roll.Kick);
                float beat = _rig.Flurry;
                _wings.transform.position = _rig.PrizePosition;
                _wings.volume = .21f+.19f*beat;
                _wings.pitch = 1.06f + .33f*beat;
                _air.volume = Mathf.MoveTowards(_air.volume,.023f,.16f*Time.unscaledDeltaTime);
                if (_misses != _rig.DodgeCount)
                {
                    _misses = _rig.DodgeCount;
                    _player.Hint(_misses == 1 ? "张手再抓住" : "放慢了，抓住");
                }
                return;
            }
            // On 4K decoder stalls the time of the most recent frame can stay
            // unchanged even though the movie clock and input are advancing.
            if (_player.IsPlaying && _shot == _player.ShotId)
                _time = Mathf.Max(Time.unscaledTime-_revealedAt, (float)_player.PlaybackTime);
            float t = _time;
            bool hoop = _shot == "E11_E12", close = _shot == "E19_E21";
            _bank = Mathf.Lerp(_bank, Mathf.Clamp(_rig.Lean/.105f,-1,1), 1-Mathf.Exp(-12*Time.deltaTime));
            float speed = Mathf.Max(Roll.Kick, _rig.Boosting ? 1 : Mathf.Abs(_bank)*.6f);
            _air.transform.position = eye.position + new Vector3(-_bank*.8f+.9f*Mathf.Sin(Roll.Angle),.09f,.6f);
            _air.volume = Mathf.MoveTowards(_air.volume, close && t>2 ? .046f : .094f+.071f*speed, Time.deltaTime*.5f);
            _air.pitch = .94f+speed*.22f + .039f*_charge + (EnhancedBoost ? .20f : 0);
            // Match the wing's pass from E11's first frame to its retreat,
            // then its reappearance overhead and descent into arm's reach.
            var far = new Vector3(0,1.65f,4.5f);
            Vector3 wing = hoop ? Vector3.Lerp(new Vector3(.064f,.13f,.58f),far,Mathf.SmoothStep(0,1,t/1.9f))
                : close ? Vector3.Lerp(far,new Vector3(.025f,.11f,.52f),Mathf.SmoothStep(0,1,(t-.55f)/3.55f))
                : far;
            _wings.transform.position = eye.position+wing;
            float gain = hoop ? .31f*(1-Mathf.SmoothStep(0,1,t/1.8f))
                : close ? .31f*Mathf.SmoothStep(0,1,t/3.25f) : 0;
            _wings.volume = Mathf.MoveTowards(_wings.volume, gain, Time.deltaTime*2f);
            _wings.pitch = 1.05f+.09f*Mathf.Sin(Time.time*3.7f);
            var point = eye.position + _moves.Target;
            float start = hoop ? .98f : close ? .16f : .42f;
            float end = close ? 2.92f : 4.38f;
            bool live = _player.IsPlaying && _player.ShotId == _shot;
            if (live && _moves.Action != Cue.None && _hit < 0 && t >= start && t < end)
            {
                if (_moves.Sample(_rig.Hands,eye.position,Time.unscaledTime))
                    Award(eye.position + _moves.Target,t);
                else if (_moves.Action != _displayed)
                {
                    _prompt = true;
                    _displayed = _moves.Action;
                    _player.Hint(_moves.Prompt);
                    _revealedCue = t;
                    point = eye.position + _moves.Target;
                    if (_displayed == Cue.Sweep || _displayed == Cue.Pass)
                    {
                        _point.transform.position = point;
                        _point.pitch = .91f;
                        if (_chime) _point.PlayOneShot(_chime,.19f);
                    }
                }
            }
            float fade = _prompt && live ? Mathf.SmoothStep(0,1,(t-_revealedCue)/.18f) *
                (1-Mathf.SmoothStep(0,1,_hit >= 0 ? (t-_hit-.48f)/.36f : (t-end)/.36f)) : 0;
            _marks.FlightRun(eye,_rig.SwordVisual,_moves.Action,point,_bank,_moves.Fill,
                fade,_hit >= 0 ? t-_hit : -1,_charge,speed,EnhancedBoost,Roll.Angle,Roll.Kick);
            if (_prompt && (t >= (_hit >= 0 ? _hit+.84f : end+.36f) || !live))
            {
                _prompt = false;
                if (_player.ShotId == _shot) _player.Hint("");
            }
        }

        private float _revealedCue;
        private void Award(Vector3 point, float time)
        {
            _hit = time;
            Hits++;
            Cue action = _moves.Action;
            if (action == Cue.Release)
            {
                EnhancedBoost = true;
                _charge = 0;
            }
            else _charge = Mathf.Min(4, _charge+1);
            if (action is Cue.Launch or Cue.Pass or Cue.Release or Cue.Chase)
                _rig.TriggerSwordBoost();
            _player.Hint(action switch
            {
                Cue.Launch => "破风起势",
                Cue.Ring => "穿环成功",
                Cue.Pass => "超车成功",
                Cue.Sweep => "剑气入鞘",
                Cue.Release => "剑气迸发",
                _ => "追上了"
            });
            HandMagic.Burst(point);
            _point.transform.position = point;
            _point.pitch = EnhancedBoost ? 1.37f : .91f + _charge*.09f;
            if (_chime) _point.PlayOneShot(_chime,EnhancedBoost ? .64f : .46f);
            Debug.Log($"[Story] Flight {_shot} action={action} hit={Hits} charge={_charge} surge={EnhancedBoost}");
        }
    }
}

// Reuse the batched, stereo-safe ribbon renderer for the flight's gilded
// compass and a sword-shaped pointer. It remains one draw for both elements.
namespace TaoistMagicAcademy.Level2
{
    internal sealed partial class DuelFire
    {
        // Share the flight's stereo ribbon batch, including at timeout when
        // neither tracked hand (and therefore no fingertip effect) is visible.
        internal void SummonSeal(Transform eye, Pose seal, Transform blade, float age, bool enhanced, float cast)
        {
            Begin(eye);
            bool flying = cast >= 0;
            float gather = Mathf.SmoothStep(0, 1, Mathf.Clamp01(cast));
            float radius = .17f * (1 - .88f * gather);
            float angle = age * .29f + gather * 1.64f;
            float energy = flying ? 2.35f * (1 - gather) :
                (enhanced ? 1.68f : 1.08f) + .23f * Mathf.Sin(age * 3.8f);
            Color gold = Honey * energy;
            var center = flying && blade ? Vector3.Lerp(seal.position, blade.position, gather) : seal.position;
            const int count = 64;
            for (int i = 0; i < count; ++i)
            {
                Vector3 edge = seal.rotation * SkyAxis(angle + (2 * Mathf.PI / count) * i);
                Vector3 next = seal.rotation * SkyAxis(angle + (2 * Mathf.PI / count) * (i+1));
                Vector3 p = center + edge * radius, q = center + next * radius;
                Strand(p, q, .012f, gold * .24f);
                Strand(p, q, .004f, gold);
                if (i % 8 < 6) Strand(p - edge * .018f, q - next * .018f, .0028f, gold * .84f);
                if (i % 8 == 0)
                {
                    Vector3 across = Vector3.Cross(seal.forward, edge) * .011f;
                    for (int side=-1; side<=1; side+=2)
                    {
                        Strand(p - edge * .029f, p + across * side, .0036f, gold);
                        Strand(p + across * side, p + edge * .018f, .0036f, gold);
                    }
                    Flare(p, .042f, Honey, energy * .74f);
                }
            }
            if (!flying)
            {
                // The point and guard match the orientation of the live sword.
                var guard = center + seal.right * .066f;
                var tip = center - seal.right * .124f;
                var pommel = center + seal.right * .117f;
                Strand(guard, tip, .021f, gold * .68f, .04f);
                Strand(guard, tip, .005f, new Color(1f,.84f,.37f) * energy, .32f);
                Strand(guard, pommel, .007f, gold);
                for (int side=-1; side<=1; side+=2)
                {
                    var wing = guard + seal.up * (.038f * side) - seal.right * .016f;
                    Strand(guard, wing, .009f, gold, .22f);
                    Strand(guard + seal.up * (.012f * side), tip, .003f, gold);
                }
                Flare(guard, .063f, Honey, energy);
                Flare(pommel, .04f, Honey, energy);
            }
            else Flare(center, .15f, Honey, energy);
            int sparks = enhanced ? 32 : 14;
            for (int i=0; i<sparks; ++i)
            {
                float u = Mathf.Repeat(age*.63f + Hash(i), 1f);
                var edge = seal.rotation * SkyAxis(i*2.4f + angle + u*.64f);
                var p = center + edge * ((.236f - u*.11f) * (1-gather));
                var light = gold * Mathf.Sin(u * Mathf.PI);
                Dot(p, .005f + .005f * Hash(i+7), light);
                if (flying) Strand(p, p + edge * .064f, .005f, light, .02f);
            }
            Finish();
        }

        // All sword runes, cues and edge streaks share the same dynamic mesh.
        internal void FlightRun(Transform eye, Transform blade, Cue action, Vector3 target, float bank,
            float held, float fade, float hit, int charge, float speed, bool surge, float roll, float kick)
        {
            Begin(eye);
            if (blade && blade.gameObject.activeInHierarchy)
            {
                var forward = blade.forward;
                var edge = blade.right;
                var spine = blade.position + blade.up*.029f;
                var tip = spine + forward*.81f;
                float flash = hit < 0 ? 0 : 1 - Mathf.Clamp01(hit/.84f);
                float power = .21f + charge*.15f + flash*(surge ? 2.8f : 1.5f);
                Strand(spine-forward*.24f,tip,.015f,Honey*power,.25f);
                for (int j=0; j<4; ++j)
                {
                    var c = spine + forward*(.19f+j*.126f);
                    var gold = Honey*(j < charge || surge ? 1.3f + flash : .16f);
                    for (int side=-1; side<=1; side+=2)
                    {
                        var corner = c + edge*(side*.032f);
                        Strand(c-forward*.04f,corner,.005f,gold);
                        Strand(corner,c+forward*.04f,.005f,gold);
                    }
                }
                Flare(tip,.119f,Honey,power);
                // Short luminous streaks pass the rider at the sides, never across
                // the centre, and do not rotate or translate the eye cameras.
                float rush = (.20f*speed + flash*(surge ? 1f : .53f));
                if (rush > .02f)
                {
                    for (int i=0;i<24;i++)
                    {
                        float phase = Mathf.Repeat(Time.time*1.64f + Hash(i+51),1);
                        float side = i%2==0 ? -1 : 1;
                        var root = eye.position + new Vector3(side*(.80f+Hash(i+9)*.43f),
                            Hash(i+89)*1.46f-.78f, 2.4f-phase*1.73f);
                        Strand(root,root + Vector3.forward*(.27f+.26f*rush),.008f,
                            Honey*(rush*Mathf.Sin(phase*Mathf.PI)),.08f);
                    }
                }
            }
            CometTrails(eye.position,roll,kick,0,0);
            if (fade > 0)
            {
                if (action == Cue.Sweep) SweepRibbon(target,held,fade,hit);
                else if (action == Cue.Ring || action == Cue.Tower)
                    SwordGate(target,action == Cue.Ring ? -1 : 1,bank,held,fade,hit);
                else
                {
                    var direction = action == Cue.Dive ? Vector3.down : Vector3.forward;
                    var gold = Honey * fade;
                    for (int j=0;j<3;j++)
                    {
                        float travel = Mathf.Repeat(Time.time*1.25f + j/3f,1);
                        var q = target + direction*(travel-.5f)*.34f;
                        float alpha = Mathf.Sin(travel*Mathf.PI);
                        for(int side=-1; side<=1; side+=2)
                        {
                            var p = q + Vector3.right*(side*.185f);
                            var point = p + direction*.084f;
                            Strand(p-Vector3.right*.055f,point,.012f,gold*alpha);
                            Strand(p+Vector3.right*.055f,point,.012f,gold*alpha);
                            if (held>0) Flare(point,.076f,gold,held);
                        }
                    }
                    if (hit>=0) Scatter(target,hit,.46f,gold,27);
                }
            }
            Finish();
        }

        private void SweepRibbon(Vector3 target, float held, float fade, float hit)
        {
            var gold = Honey*fade;
            for (int i=0; i<=8; i++)
            {
                var p = target + Vector3.right*((i-4)*.025f) +
                    Vector3.up*(.008f*Mathf.Sin(Time.time*4+.76f*i));
                float glow = Mathf.Max(.36f+.23f*Mathf.Sin(Time.time*6-.75f*i),held);
                Flare(p,.028f,gold,glow);
                if (i<8) Strand(p,p+Vector3.right*.019f,.0018f,gold*glow);
            }
            if (hit >= 0) Scatter(target,hit,.14f,gold,18);
        }

        private void SwordGate(Vector3 target, float side, float bank, float held, float fade, float hit)
        {
            var blade = target + Vector3.right*(bank-side)*.30f;
            Color gold = Honey*fade;
            float radius = .106f + (hit < 0 ? .012f*Mathf.Sin(Time.time*5) : .24f*hit);
            for (int i=0;i<32;i++)
            {
                float a = i * Mathf.PI / 16;
                var edge = new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                var tangent = new Vector3(edge.y,-edge.x,0);
                var point = target + edge * radius;
                Strand(point,point + (tangent-.091f*edge)*radius*.17f,
                    .007f,gold * (i < held*32 ? 2.1f : .53f));
                if (i%8==0) Strand(point+edge*.008f,point+edge*.035f,.009f,gold,.04f);
            }
            if (hit<0)
            {
                for(int i=0;i<3;i++)
                {
                    float phase = Mathf.Repeat(Time.time*.82f+i/3f,1);
                    var q = Vector3.Lerp(blade,target,phase);
                    var c = gold*(Mathf.Sin(phase*Mathf.PI)*Mathf.Clamp01((target-blade).magnitude*9));
                    var back = q - Vector3.right*(.022f*side);
                    Strand(back+Vector3.up*.018f,q,.006f,c);
                    Strand(back-Vector3.up*.018f,q,.006f,c);
                }
            }
            else Scatter(target,hit,.37f,gold,27);
            Vector3 axis = new Vector3(bank*.24f,1,0).normalized;
            Vector3 hilt = new Vector3(axis.y,-axis.x,0)*.033f;
            var grip = blade-axis*.037f;
            var edgeColor = Color.Lerp(new Color(.96f,.81f,.45f), Color.white,held)*fade;
            Strand(grip,blade+axis*.072f,.013f,edgeColor,.05f);
            Strand(grip-hilt,grip+hilt,.008f,gold*1.3f);
            Strand(grip,grip-axis*.027f,.008f,gold);
            Flare(grip,.099f,gold,.63f+held);
        }
    }
}
