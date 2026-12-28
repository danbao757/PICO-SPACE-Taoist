using UnityEngine;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Level2
{
    public enum GuardOutcome { Miss, Block, Reflect, Precise }

    // A short, directed movement. Losing a sample or jumping to a new tracking
    // origin must never earn a parry, dispel or bonus on the first frame back.
    public struct DuelMotion
    {
        private bool _ready;
        private float _start, _last, _low, _previous;

        public bool Advance(float value, float now, float distance, float seconds)
        {
            if (!_ready || now-_last > .15f || now<_last || Mathf.Abs(value-_previous)>.14f ||
                value<=_low || now-_start>seconds)
            {
                _ready = true;
                _low = value;
                _start = now;
            }
            _previous = value;
            _last = now;
            return now-_start >= .045f && value-_low >= distance;
        }
    }

    public partial class DefenseDuelController
    {
        public int GuardBeats { get; private set; }
        public int GuardMisses { get; private set; }
        public int AttackSide { get; private set; }
        public bool WaveCleared { get; private set; }
        public bool ThunderBoosted { get; private set; }
        public bool DrawingComplete => _penFinished;
        internal float Telegraph => GuardBeats == 2 ? 1.06f : .74f;
        internal const float PreciseReturn = .36f;
        private const float GuardCoreRadius = .17f;
        internal float ReflectionSeconds => PreciseGuard ? PreciseReturn : ReturnFlight;

        private float _guardOpened, _lastContact, _neutral, _shieldOffset, _lastTracked;
        private Vector3 _rightAxis, _pushAxis, _impact;
        private bool _keyboardGuard, _missed, _pushed, _prompted;
        private int _nextSide;
        private DuelMotion _leftPush, _rightPush, _sweep, _reverseSweep, _point;

        private void ResetExchange()
        {
            GuardBeats = GuardMisses = AttackSide = 0;
            _nextSide = 1;
            _guardOpened = _lastContact = _lastTracked = -10;
            _keyboardGuard = _missed = _pushed = _prompted = false;
            _shieldOffset = 0;
            PreciseGuard = WaveCleared = ThunderBoosted = _penFinished = false;
            _leftPush = _rightPush = _sweep = _reverseSweep = _point = default;
            _wave = default;
            _nextWave = .66f;
            _boostUntil = -1;
        }

        internal void WindUp()
        {
            if (!_caster || _caster.StoryProjectile) return;
            _heatAt = Time.time;
            _pushed = _prompted = false;
            _leftPush = _rightPush = default;
            AttackSide = GuardBeats == 1 ? _nextSide : 0;
            if (GuardBeats == 1) _nextSide = -_nextSide;
            _sound?.Heat(_caster.StoryLaunchPoint);
            StoryPlayback.Active?.Hint(GuardBeats switch
            {
                1 => AttackSide < 0 ? "二式 · 双掌移向左" : "二式 · 双掌移向右",
                2 => "三式 · 回中稳盾",
                _ => _baguaShieldActive ? "稳住双掌" : "双掌向上画弧"
            });
        }

        private void StartGuard()
        {
            _guardOpened = Time.time;
            _nextSide = (Time.frameCount & 1) == 0 ? -1 : 1;
            _pushAxis = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;
            if (_pushAxis.sqrMagnitude < .5f) _pushAxis = Vector3.forward;
            _rightAxis = Vector3.Cross(Vector3.up,_pushAxis);
            _neutral = _keyboardGuard || !handDetector ? 0 : PalmCentre();
        }

        private float PalmCentre() => Vector3.Dot(
            (handDetector.LeftPalmPose.position + handDetector.RightPalmPose.position)*.5f - headCamera.position,
            _rightAxis);

        private void FollowPalms()
        {
            if (_keyboardGuard)
            {
                _shieldOffset = Mathf.MoveTowards(_shieldOffset, AttackSide*.325f, Time.deltaTime*1.5f);
                _lastTracked = Time.time;
                return;
            }
            bool held = handDetector && handDetector.Left.Fresh && handDetector.Right.Fresh &&
                        handDetector.BothPalmsOutward;
            if (!held)
            {
                _leftPush = _rightPush = default;
                return;
            }
            _lastTracked = Time.time;
            // A 14 cm shift of the hands covers the full lateral approach.
            float offset = GuardBeats == 0 ? 0 : Mathf.Clamp((PalmCentre()-_neutral)*2.3f,-.38f,.38f);
            _shieldOffset = Mathf.Lerp(_shieldOffset,offset,1f-Mathf.Exp(-22f*Time.deltaTime));
            if (GuardBeats != 2 || _caster.SecondsToImpact > .35f || _caster.SecondsToImpact < 0) return;
            float left = Vector3.Dot(handDetector.LeftPalmPose.position,_pushAxis);
            float right = Vector3.Dot(handDetector.RightPalmPose.position,_pushAxis);
            bool thrustLeft = _leftPush.Advance(left, Time.time, .055f, .35f);
            bool thrustRight = _rightPush.Advance(right, Time.time, .055f, .35f);
            _pushed |= thrustLeft && thrustRight;
        }

        public static GuardOutcome JudgeGuard(int completed, bool held, float missDistance, bool pushed)
        {
            // The two central rings are the contact area, not the ornamental outer rim.
            if (!held || missDistance > GuardCoreRadius) return GuardOutcome.Miss;
            if (completed < 2) return GuardOutcome.Block;
            return pushed ? GuardOutcome.Precise : GuardOutcome.Reflect;
        }

        private void UpdateExchange()
        {
            if (_baguaShieldActive)
            {
                FollowPalms();
                UpdateShieldPose();
            }
            var spell = _caster.StoryProjectile;
            if (!spell)
            {
                if (_heatAt >= 0)
                    _fire?.Focus(headCamera, _caster.StoryLaunchPoint, (Time.time-_heatAt)/Telegraph, true,
                        _caster.Contact, GuardBeats);
                else if (Time.time-_lastContact < .56f)
                    _fire?.Block(headCamera, _impact, Time.time-_lastContact, _missed);
                else _fire?.Clear();
                return;
            }
            float remaining = _caster.SecondsToImpact;
            if (GuardBeats == 2 && remaining < .59f && !_prompted)
            {
                _prompted = true;
                StoryPlayback.Active?.Hint("迎击前推可反弹");
            }
            if (remaining > 0)
            {
                _fire?.Spell(headCamera, _caster.StoryLaunchPoint, _caster.Contact, spell.transform.position,
                    Time.time-_fired, -1, beat:GuardBeats, remaining:remaining);
                return;
            }
            bool held = _baguaShieldActive && Time.time-_lastTracked <= .12f;
            _impact = spell.transform.position;
            Vector3 center = _caster.GuardPoint(_shieldOffset);
            float error = Vector3.Distance(_impact, center);
            GuardOutcome result = JudgeGuard(GuardBeats,held,error,_pushed);
            if (result == GuardOutcome.Reflect || result == GuardOutcome.Precise)
            {
                PreciseGuard = result == GuardOutcome.Precise;
                if (TryReflect(spell, center, GuardCoreRadius))
                {
                    GuardBeats = 3;
                    return;
                }
                result = GuardOutcome.Miss;
            }

            _lastContact = Time.time;
            _missed = result == GuardOutcome.Miss;
            _caster.ResetCaster();
            _fire?.Clear();
            if (_missed)
            {
                GuardMisses++;
                _sound?.Miss(_impact);
                StoryPlayback.Active?.Hint(!_baguaShieldActive ? "再沿光弧合掌" :
                    !held ? "双掌向外稳盾" : "未接住 · 再试");
            }
            else
            {
                GuardBeats++;
                _sound?.Impact(_impact,false);
                HandMagic.Burst(_impact);
                StoryPlayback.Active?.Hint(GuardBeats == 1 ? "一式 · 接住" : "二式 · 截住");
            }
            if (_baguaShieldActive) UpdateShieldPose();
            _fire?.Block(headCamera,_impact,0,_missed);
        }

        private CounterWave _wave;
        private bool _penFinished;
        private float _nextWave, _boostUntil;
        private Vector3 _pointAxis, _pointStart;

        private void UpdateCounterWave()
        {
            if (!talismanDrawer || !headCamera || !handDetector) return;
            float age = Time.time - _opened;
            if (talismanDrawer.HandTrace.Next == TalismanTrace.Step.Finished)
            {
                if (!_penFinished)
                {
                    _penFinished = true;
                    _boostUntil = Time.time + .62f;
                    _pointAxis = talismanDrawer.TracePlane ? talismanDrawer.TracePlane.forward : headCamera.forward;
                    _pointStart = talismanDrawer.HandTrace.Tip;
                    StoryPlayback.Active?.Hint("剑指前点可蓄雷");
                }
                return;
            }
            if (!_wave.Visible && age >= _nextWave)
            {
                _nextWave = age + 3f;
                _wave = new CounterWave
                {
                    Visible = true, Started = Time.time,
                    Origin = WardContact(professorBarrierShield.transform),
                    Target = headCamera.TransformPoint(new Vector3(-.16f,-.095f,.49f)),
                    Right = headCamera.right
                };
                _sweep = _reverseSweep = default;
                _sound?.Wave(_wave.Origin);
                StoryPlayback.Active?.ContinueHint("左手可挥散蓝波");
            }
            if (!_wave.Visible) return;
            if (_wave.Broken)
            {
                if (Time.time-_wave.BrokenAt > .49f)
                {
                    _wave.Visible = false;
                    StoryPlayback.Active?.Hint("并指描雷符");
                }
                return;
            }
            if (_wave.Progress >= 1)
            {
                // A missed wave brushes the edge of the stencil. Keep every
                // accepted stroke, including the resume point after tracking loss.
                _wave.Break(false);
                _sound?.Miss(_wave.Target);
                return;
            }
            Vector3 palm = handDetector.LeftPalmPose.position;
            if (!handDetector.Left.Fresh || handDetector.IsLeftPinching ||
                Vector3.Distance(palm,_wave.Target) > .34f)
            {
                _sweep = _reverseSweep = default;
                return;
            }
            float horizontal = Vector3.Dot(palm,_wave.Right);
            bool outward = _sweep.Advance(-horizontal, Time.time,.082f,.42f);
            bool inward = _reverseSweep.Advance(horizontal, Time.time,.082f,.42f);
            if (outward || inward)
            {
                WaveCleared = true;
                _wave.Break(true);
                _sound?.Chime(palm);
                HandMagic.Burst(palm);
                StoryPlayback.Active?.Hint("蓝波已散");
            }
        }

        private void SampleThunderBoost()
        {
            if (!_penFinished || ThunderBoosted || Time.time > _boostUntil) return;
            if (!talismanDrawer.BrushActive)
            {
                _point = default;
                return;
            }
            var tip = handDetector.RightIndexTipPose.position;
            if (!_point.Advance(Vector3.Dot(tip-_pointStart,_pointAxis),Time.time,.06f,.38f)) return;
            ThunderBoosted = true;
            _sound?.Chime(tip);
            HandMagic.Burst(tip);
        }
    }

    internal struct CounterWave
    {
        public bool Visible, Broken, Cleared;
        public float Started, BrokenAt;
        public Vector3 Origin, Target, Right;
        public float Progress => Mathf.Clamp01(((Broken ? BrokenAt : Time.time) - Started) / 1.42f);
        public void Break(bool cleared)
        {
            Broken = true;
            BrokenAt = Time.time;
            Cleared = cleared;
        }
    }
}
