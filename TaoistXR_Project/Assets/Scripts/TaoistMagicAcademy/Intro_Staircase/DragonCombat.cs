using UnityEngine;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Intro
{
    public sealed partial class DragonOpening
    {
        // Nose and sternum sampled at 4 Hz, from frame 18 of the fixed-camera master.
        private static readonly Vector4[] Track =
        {
            new(722,722,722,842), new(724,454,724,608), new(724,362,724,486), new(716,324,720,460),
            new(721,334,722,525), new(716,536,718,753), new(707,744,720,743), new(698,757,718,742),
            new(703,691,719,737), new(708,641,720,740), new(710,598,722,741), new(712,515,723,730),
            new(714,420,724,686), new(715,378,722,656), new(716,415,719,688), new(719,610,721,738),
            new(719,619,721,744), new(718,625,720,746), new(718,629,720,746), new(718,629,720,746),
            new(718,629,720,746), new(718,633,720,746), new(718,631,720,746), new(716,637,720,744),
            new(712,652,720,737), new(710,651,720,724), new(708,642,720,723), new(709,617,720,720),
            new(712,590,720,719), new(712,567,720,734), new(713,555,720,732), new(714,548,720,731),
            new(714,549,720,734), new(714,557,720,744), new(713,571,720,750), new(713,587,720,748),
            new(713,597,720,737), new(713,599,720,731), new(713,594,720,728), new(713,580,720,733),
            new(715,560,720,737), new(717,539,720,733), new(719,530,720,730), new(720,554,720,755),
            new(721,514,720,756), new(724,422,720,694), new(727,356,720,614), new(728,338,721,581),
            new(727,333,722,557), new(727,329,724,540), new(727,328,725,529), new(727,326,725,520),
            new(727,323,725,511), new(728,320,726,505), new(729,318,727,502), new(731,318,727,502),
            new(736,317,729,508), new(746,317,732,525), new(762,316,733,560), new(780,321,736,601),
            new(808,333,737,638), new(785,441,727,719),
        };

        private const float MaxLife = 800;
        private float life = MaxLife, exposedUntil, nextGuardSound, lastBlock = -9, hurtAt = -9;
        private float ward, nextAttack = 1.84f, attackStart, attackDuration, attackSide, attackBend;
        private bool guarding, orbActive, breathed;
        private Vector3 orbSource, orbApex, lastHit;
        private float nextDodge, dodgeAt = -9, flinchAt = -9, dodgeSide, stagger, nextPalm;
        private float nextHitSound, nextShootSound, lastWeak = -9, fatalAt = -1;
        private int chain;
        private DragonVitals vitals;
        private const int Light = 0, Heavy = 1, Return = 2, Finish = 3, Blade = 4, Thunder = 5;
        private const int SwordCount = 5;
        private int gathering;
        private float gatherAt, nextFan, releasedAt = -9, thunderAt = -9;
        private bool charged, fanFeint;
        private Vector3 fanOrigin;
        private Quaternion fanBasis;
        private struct Bolt
        {
            public Vector3 from, to, contact;
            public float born, duration, hitTime;
            public int kind, index;
            public bool active, landed, perfect;
        }
        private readonly Bolt[] bolts = new Bolt[32];
        private int cursor;

        private Vector3 OnDome(float x, float y, float u, float v)
        {
            var local = Quaternion.Euler((y - 720) / 8, (x - 720) / 8, 0) * Vector3.forward;
            return eye.position + Quaternion.Euler(-180 * v, 180 * u, 0) * local * 7;
        }

        private void PoseDragon(float film)
        {
            float t = Seconds;
            float sample = Mathf.Clamp((film - .75f) * 4, 0, Track.Length - 1);
            int i = Mathf.Min((int)sample, Track.Length - 2);
            var p = Vector4.Lerp(Track[i], Track[i + 1], sample - i);
            // The dragon snaps backwards in just three frames. The blast has to
            // follow the film clock, even if a frame is dropped on the headset.
            if (film > 16)
            {
                p.z = Mathf.Lerp(727, 733, (film - 16f) * 2);
                p.w = film < 16.125f
                    ? Mathf.Lerp(719, 510, (film - 16f) * 8)
                    : Mathf.Lerp(510, 474, (film - 16.125f) * 2);
            }
            float age = t - dodgeAt;
            float sidestep = Mathf.SmoothStep(0, 1, age / .32f) * Mathf.SmoothStep(1, 0, (age - .73f) / .56f);
            float permitted = Mathf.InverseLerp(1.91f, 2.22f, t) * Mathf.InverseLerp(15.65f, 15.05f, t) *
                (1 - Mathf.InverseLerp(3.65f, 4.22f, t) * Mathf.InverseLerp(7.28f, 6.73f, t));
            float recoil = Mathf.Exp(-9 * (t - flinchAt)) * stagger;
            float u = dodgeSide * .096f * sidestep * permitted;
            float v = (.012f * sidestep + .019f * recoil) * permitted;
            HeadTarget = OnDome(p.x,p.y,u,v);
            Heart = OnDome(p.z,p.w,u,v);
            Vector3 d = ((recoil > .04f ? lastHit : Heart) - eye.position).normalized;
            rift.SetVector(Move, new Vector4(u,v,.8f * recoil,t));
            rift.SetVector(Hit, new Vector4(.5f + Mathf.Atan2(d.x,d.z) / Mathf.PI,
                .5f + Mathf.Asin(Mathf.Clamp(d.y,-1,1)) / Mathf.PI, sidestep, Exposed ? 1 : 0));
        }

        private void Tick(StoryPlayback story, float film, float dt)
        {
            float t = Seconds;
            vitals ??= new DragonVitals(root.transform,eye);
            PoseDragon(film);
            if (!roared && t >= .44f) { roared = true; audio.PlayOneShot(roar,.73f); }
            if (!launched && t >= 5.22f) { launched = true; audio.PlayOneShot(flame,.73f); }
            if (t < 16f && !Defeated)
            {
                if (!Assisted)
                {
                    Controls();
                    Enemy();
                }
                Resolve();
                if (t >= 15.18f && !Defeated && !Assisted)
                {
                    Assisted = true;
                    Disarm();
                    Launch(eye.TransformPoint(-.16f,-.21f,.52f), Heart, .38f, Finish);
                    sounds.Throw();
                }
            }
            else if (t >= 16f && !fallen)
            {
                fallen = true;
                if (!Defeated) Assisted = true;
                life = 0;
                Defeated = true;
                Disarm();
                audio.PlayOneShot(fall,.8f);
            }
            Draw(dt);
            vitals.Tick(t, life / MaxLife, Exposed, Defeated, dt);
            string hint = t < .7f || t >= 15.2f || Defeated ? "" :
                t - hurtAt < .58f ? "受到冲击" :
                t - lastBlock < .48f ? "格挡反弹" :
                gathering != 0 ? "松开手指  ·  五剑齐发" :
                t - releasedAt < .68f ? "五剑齐发" :
                t - thunderAt < .64f ? "掌心雷" :
                orbActive && !guarding ? "射爆紫球  ·  或抬掌反弹" :
                t > 4.45f && t < 6.05f && !guarding ? "掌心向前挡龙焰" :
                charged && t > 6.2f ? "推掌释放掌心雷" :
                t - lastWeak < .4f ? "龙心重击" :
                SwordFans == 0 && (t < 1.85f || t > 7.3f && t < 12) ? "伸指连射  ·  捏合召剑" :
                Exposed ? "瞄准龙心  ·  推掌重击" :
                Shots == 0 || t < 2.5f ? "伸指连射  ·  抬掌防御" :
                t < dodgeAt + .7f ? "追准它的头" : "";
            if (story.Prompt != hint) story.Hint(hint);
        }

        private bool fallen;

        private void Disarm()
        {
            guarding = orbActive = false;
            gathering = 0;
            charged = false;
            Orb = Vector3.zero;
            exposedUntil = 0;
            for (int i = 0; i < bolts.Length; ++i)
                if (!bolts[i].landed) bolts[i].active = false;
        }

        private void Launch(Vector3 from, Vector3 to, float duration, int kind, int index = 0, float delay = 0)
        {
            bolts[cursor] = new Bolt { active = true, born = Seconds + delay, duration = duration,
                from = from, contact = from, to = to, kind = kind, index = index };
            cursor = (cursor + 1) % bolts.Length;
        }

        // Stay at the heading where the fan was summoned. Turning one's head
        // must not drag five hovering weapons across the arena.
        private Vector3 SwordPoint(int index, float age)
        {
            float n = (index - 2) * .5f;
            float grow = Mathf.SmoothStep(0, 1, (age - .04f * Mathf.Abs(n)) / .17f);
            var point = new Vector3(.69f*n, .34f - .23f*n*n + .014f*Mathf.Sin(age*6+index), 1.18f);
            Vector3 start = gathering == 1 ? gestures.Left.Tip :
                gathering == 2 ? gestures.Right.Tip : eye.TransformPoint(.15f,-.09f,.49f);
            return Vector3.Lerp(start, fanOrigin + fanBasis * point, grow);
        }

        private void GatherBlades(bool left, bool right, bool leftReleased, bool rightReleased,
                                  bool mouse, bool mouseReleased)
        {
            if (gathering == 0)
            {
                if (Seconds < nextFan || !(left || right || mouse)) return;
                gathering = left ? 1 : right ? 2 : 3;
                fanFeint = false;
                gatherAt = Seconds;
                fanOrigin = eye.position;
                fanBasis = eye.rotation;
                audio.PlayOneShot(chime, .46f);
            }
            bool held = gathering == 1 ? left : gathering == 2 ? right : mouse;
            if (held)
            {
                // The dragon notices a sustained cast. Homing swords can pursue
                // it, but the other hand still has to lead its ordinary shots.
                if (!fanFeint && Seconds - gatherAt > .32f && Seconds > 7 && Seconds < 13.4f &&
                    Seconds > dodgeAt + 2f)
                {
                    fanFeint = true;
                    Evade();
                }
                return;
            }
            bool released = gathering == 1 ? leftReleased : gathering == 2 ? rightReleased : mouseReleased;
            float age = Seconds - gatherAt;
            if (released && age >= .16f)
            {
                SwordFans++;
                nextFan = Seconds + 1.65f;
                releasedAt = Seconds;
                for (int i = 0; i < SwordCount; ++i)
                    Launch(SwordPoint(i,age), Heart, .52f, Blade, i, .055f * Mathf.Abs(i-2));
                audio.PlayOneShot(gust,.65f);
                sounds.Cast();
            }
            gathering = 0;
        }

        private void Shoot(Vector3 from, Vector3 direction)
        {
            if (Defeated) return;
            // Store the fired ray, never the target. A dragon can dodge an in-flight shot.
            Launch(from, from + direction * 11f, .285f, Light);
            Shots++;
            if (Seconds >= nextShootSound)
            {
                nextShootSound = Seconds + .19f;
                audio.PlayOneShot(spark,.34f);
            }
        }

        private void Push(Vector3 palm)
        {
            if (Seconds < nextPalm || Defeated) return;
            nextPalm = Seconds + .72f;
            Pushes++;
            if (charged)
            {
                charged = false;
                thunderAt = Seconds;
                Launch(palm, Heart, .39f, Thunder);
                audio.PlayOneShot(gust,.58f);
            }
            else Launch(palm, Heart, .27f, Heavy);
            sounds.Throw();
        }

        private void Enemy()
        {
            float t = Seconds;
            if (!orbActive && t >= nextAttack && t < 13.46f && (t < 4 || t > 6.62f))
            {
                Incoming++;
                orbActive = true;
                attackStart = t;
                attackDuration = Incoming == 1 ? 2.42f : 1.96f;
                attackSide = Incoming % 2 == 1 ? -1 : 1;
                orbSource = HeadTarget;
                orbApex = eye.position + new Vector3(attackSide * 1.58f, .37f + (Incoming%3) * .18f, 3.6f);
                audio.PlayOneShot(chime, .55f);
            }
            if (orbActive)
            {
                attackBend = Mathf.Clamp01((t - attackStart) / attackDuration);
                float p = attackBend;
                var end = eye.position + new Vector3(attackSide * .13f,0,1.04f);
                Orb = p < .38f ? Vector3.Lerp(orbSource,orbApex,Mathf.SmoothStep(0,1,p/.38f)) :
                    Vector3.Lerp(orbApex,end,Mathf.Pow((p-.38f)/.62f,2.5f));
                Orb += Vector3.up * (.085f * Mathf.Sin(p * 9));
                if (p >= 1)
                {
                    Clash(Orb);
                    EndOrb(.47f);
                }
            }
            if (!breathed && t >= 6.08f)
            {
                breathed = true;
                Incoming++;
                Clash(eye.position + Vector3.forward * 1.28f);
            }
        }

        private void EndOrb(float cooldown)
        {
            Orb = Vector3.zero;
            orbActive = false;
            nextAttack = Mathf.Max(6.78f, Seconds + cooldown);
        }

        private void Clash(Vector3 point)
        {
            if (guarding)
            {
                Blocks++;
                lastBlock = Seconds;
                Launch(point, HeadTarget, .30f, Return);
                sounds.Reflect();
                sounds.Impact(point,false);
            }
            else
            {
                Hurts++;
                hurtAt = Seconds;
                sounds.Impact(point,false);
            }
        }

        private static bool Crosses(Vector3 a, Vector3 b, Vector3 center, float radius)
        {
            var d = b-a;
            float f = Mathf.Clamp01(Vector3.Dot(center-a,d) / Mathf.Max(.000001f,d.sqrMagnitude));
            return (a + d*f - center).sqrMagnitude <= radius*radius;
        }

        private void Resolve()
        {
            for (int i=0; i<bolts.Length; i++)
            {
                ref Bolt shot = ref bolts[i];
                if (!shot.active || shot.landed) continue;
                float f = (Seconds - shot.born) / shot.duration;
                Vector3 from = shot.contact;
                if (shot.kind != Light) shot.to = shot.kind == Return ? HeadTarget : Heart;
                if (shot.kind == Blade) shot.to += new Vector3(.14f*(shot.index-2),.08f*(shot.index%2),0);
                Vector3 to = Vector3.Lerp(shot.from, shot.to, f);
                if (shot.kind == Blade && f > 0 && f < 1)
                    to += new Vector3(.56f*(shot.index-2), .68f+.22f*shot.index,0) * Mathf.Sin(f*Mathf.PI);
                shot.contact = to;
                if (shot.kind == Light)
                {
                    float orbRadius = .47f + .12f * Mathf.Clamp01(Hurts * .4f);
                    if (orbActive && attackBend > .13f && Crosses(from,to,Orb,orbRadius))
                    {
                        shot.landed = shot.perfect = true;
                        shot.hitTime = Seconds;
                        shot.contact = Orb;
                        Hits++;
                        OrbsBroken++;
                        sounds.Shatter(Orb);
                        Launch(Orb,HeadTarget,.25f,Return);
                        EndOrb(1.2f);
                        continue;
                    }
                    float assist = Mathf.InverseLerp(11.8f,15f,Seconds);
                    bool head = Crosses(from,to,HeadTarget,1.02f+.32f*assist);
                    bool chest = Crosses(from,to,Heart,1.12f+.42f*assist);
                    bool body = Crosses(from,to,(HeadTarget+Heart)*.5f,1.12f);
                    if (Seconds < .72f || !(head || chest || body))
                    {
                        if (f >= 1) { Misses++; shot.active = false; }
                        continue;
                    }
                    Hits++;
                    shot.perfect = chest && Exposed;
                    Damage(ref shot,head);
                }
                else if (f >= 1)
                {
                    shot.perfect = (shot.kind == Heavy || shot.kind == Thunder) && Exposed;
                    Damage(ref shot,false);
                }
            }
        }

        private void Damage(ref Bolt shot, bool head)
        {
            float t = Seconds;
            shot.landed = true;
            shot.hitTime = flinchAt = t;
            lastHit = shot.contact;
            stagger = shot.kind == Light && !shot.perfect ? .36f : shot.kind == Blade ? .54f : 1;
            int damage = shot.kind == Return ? 37 : shot.kind == Heavy ? 43 :
                shot.kind == Thunder ? 57 : shot.kind == Blade ? 11 : head ? 10 : 7;
            if (shot.kind == Blade) BladeHits++;
            if (shot.kind == Thunder) ThunderHits++;
            if (shot.kind == Return) charged = true;
            if (shot.perfect)
            {
                WeakHits++;
                lastWeak = t;
                damage += 18;
            }
            // Reward an aimed killing blow during the final lunge. Only a missed
            // opportunity launches the separate, automatic rescue spell.
            bool execute = t >= 14.28f && life <= MaxLife * .34f &&
                (shot.perfect || head || shot.kind != Light);
            if (shot.kind == Finish || life <= damage || execute)
            {
                life = 0;
                fatalAt = t;
                Defeated = true;
                Disarm();
                sounds.Strike();
                return;
            }
            life -= damage;
            if (shot.kind == Blade)
            {
                if (shot.index == 2) sounds.Shatter(shot.contact);
            }
            else if (shot.kind != Light) sounds.Strike();
            else if (t > nextHitSound)
            {
                nextHitSound = t + .13f;
                audio.PlayOneShot(shot.perfect ? chime : clang,shot.perfect ? .42f : .32f);
            }
            // Breaking a cast or landing a palm strike staggers the boss.
            // Tracking the weak point extends neither its lifetime nor the dodge cooldown.
            if (shot.kind == Return || shot.kind == Heavy || shot.kind == Thunder)
            {
                exposedUntil = t + 1.68f;
                chain = 0;
                nextDodge = exposedUntil;
                nextAttack = Mathf.Max(nextAttack,t + .86f);
            }
            else if (shot.kind == Light && ++chain >= 2 && (!Exposed || (shot.perfect && chain >= 5)) &&
                t >= 1.94f && (t < 3.32f || t > 7f) && t < 13.85f &&
                (t >= nextDodge || (shot.perfect && t > dodgeAt + 2f)))
                Evade();
        }

        private void Evade()
        {
            Dodges++;
            chain = 0;
            exposedUntil = 0;
            dodgeAt = Seconds;
            dodgeSide = Dodges % 2 == 0 ? 1 : -1;
            nextDodge = Seconds + 1.67f;
            nextAttack = Mathf.Min(nextAttack,Seconds + .44f);
            audio.PlayOneShot(gust,.63f);
        }

        private void Draw(float dt)
        {
            float t = Seconds;
            Vector3 wall = eye.position + new Vector3(0,-.025f,1.1f);
            ward = Mathf.MoveTowards(ward, guarding || t - lastBlock < .38f ? 1 : 0,
                dt * (t - thunderAt < .42f ? 12f : 6.8f));
            shield.enabled = ward > .01f;
            if (shield.enabled)
            {
                shield.transform.position = wall;
                shield.transform.localScale = new Vector3(1.53f,1.42f,.56f) * Mathf.Lerp(.15f,1,ward);
                shield.sharedMaterial.SetVector(Pulse,new Vector4(t,1,ward,(t - lastBlock) / .49f));
            }
            seal.enabled = orbActive;
            if (orbActive)
            {
                float size = Mathf.SmoothStep(.04f,.58f,attackBend/.15f);
                seal.transform.position = Orb;
                seal.transform.localScale = Vector3.one * size;
                seal.sharedMaterial.SetVector(Pulse,new Vector4(t,0,1,attackBend));
            }
            fire.RiftStart(eye,t,Heart,HeadTarget,Orb,attackBend,wall,ward,
                t - lastBlock,t - hurtAt,t - dodgeAt,Exposed,Defeated);
            if (fatalAt >= 0) fire.RiftBreak(Heart, lastHit, t, t - fatalAt);
            if (!Defeated)
            {
                if (gestures.Left.Aiming) fire.AimRay(gestures.Left.Tip,gestures.Left.Direction,t,charged);
                if (gestures.Right.Aiming) fire.AimRay(gestures.Right.Tip,gestures.Right.Direction,t,charged);
                if (gathering != 0)
                {
                    for (int i = 0; i < SwordCount; ++i)
                    {
                        var p = SwordPoint(i,t-gatherAt);
                        fire.RiftBlade(p,p,Heart,-1,-1,i,t);
                    }
                }
            }
            for (int i=0; i<bolts.Length; i++)
            {
                ref Bolt b = ref bolts[i];
                if (!b.active) continue;
                if (b.landed && t - b.hitTime > .72f) { b.active = false; continue; }
                if ((b.kind == Heavy || b.kind == Thunder) && !b.landed)
                {
                    Vector3 palm = gestures.Left.Guard ? gestures.Left.Palm : gestures.Right.Palm;
                    if (Vector3.Distance(palm,b.from) < .17f) b.from = palm;
                }
                float progress = Mathf.Min(1,(t-b.born)/b.duration);
                float hitAge = b.landed ? t-b.hitTime : -1;
                if (b.kind == Blade)
                    fire.RiftBlade(b.from,b.contact,b.to,progress,hitAge,b.index,t);
                else if (b.kind == Thunder)
                    fire.RiftThunder(b.from,b.contact,b.to,progress,hitAge,t);
                else fire.RiftBolt(b.from,b.contact,progress,hitAge,b.kind,b.perfect,t);
            }
            fire.RiftEnd();
        }
    }
}
