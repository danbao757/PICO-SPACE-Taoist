using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    // The race, the gates and the sword use the same stereo ribbon batch.
    internal sealed partial class DuelFire
    {
        static readonly Color SkyJade = new(.052f,.68f,1.13f);
        static Vector3 SkyAxis(float a) => new(Mathf.Cos(a), Mathf.Sin(a), 0);
        static float Envelope(float x) => Mathf.SmoothStep(0,1,x);

        internal void Skyway(Transform eye, Transform blade, float t, float dist, float visible,
            float roll, float kick, float sprint, float sprintPhase, float flash, Vector3 lead, float cueTime,
            bool hit, float held, float lean, bool filmed)
        {
            Begin(eye);
            var origin = eye.position;
            float power = kick + sprint + flash;
            if (visible > .002f)
            {
                var tip = blade.position + blade.forward*.78f + blade.up*.027f;
                var root = blade.position - blade.forward*.16f;
                Flare(tip,.134f,SkyJade, visible*(1+power));
                for (int sign=-1;sign<=1;sign+=2)
                {
                    var edge = blade.right*sign;
                    Strand(root+edge*.048f,tip,.013f,Silver*(visible*.88f),.15f);
                    Strand(root+edge*.072f,tip,.028f,SkyJade*(visible*.42f),.05f);
                }
                Slipstream(origin,dist,visible,roll,kick,sprint,lean);
                if (lead.z > 0)
                {
                    // A wake behind the silver feathers, clear of the golden body.
                    for (int i=0;i<25;i++)
                    {
                        float age = Mathf.Repeat(t*1.6f+i*.04f,1);
                        var pos = origin+lead+new Vector3((i%2==0?1:-1)*(.049f+age*.058f)
                            - age*.26f*Mathf.Cos(t*1.68f), age*(.036f*Mathf.Sin(7*i)-.081f),age*.25f);
                        Dot(pos,.004f+.006f*Hash(i+43),Honey*(visible*(1-age)*1.55f));
                    }
                }
                for(int i=0;i<5;i++)
                {
                    float crossing = i switch {0 => 3.57f, 1=>7.38f, 2=>11.19f, 3=>15.38f,_=>16.93f};
                    float until = crossing-t;
                    float z = until*(i>2?13.5f:9.1f);
                    if (z<.28f || z>29) continue;
                    float alpha = visible*Envelope((29-z)/8)*Envelope(z/.98f);
                    // The last straight already has a gold ring in the distance.
                    // Keep both boost gates close, framing it at the periphery.
                    if (filmed && i >= 3) alpha *= Envelope((8f-z)/4.5f);
                    if (alpha < .002f) continue;
                    var center = origin+new Vector3((i==0?-.98f:i==2?.98f:0)*Envelope(z/11),
                        (i==1?.94f:-.11f)*Envelope(z/12),z);
                    float turn = i==0 || i==2 ? -roll : 0;
                    CloudGate(center,2.54f,turn+t*(i%2==0?.23f:-.23f),alpha,i==3 && hit,i==3 ? held : 0);
                }
                if(cueTime>=0)
                {
                    float cue = visible*Envelope(cueTime/.35f)*Envelope((2.68f-cueTime)/.34f);
                    if (cue>0) SprintCue(origin,cueTime,held,cue);
                }
                if (flash>.02f)
                {
                    var at = origin+Vector3.forward*(1.3f+(1-flash)*2.24f);
                    for(int i=0;i<28;++i)
                    {
                        var radial=SkyAxis(i*.224399f);
                        var p=at+radial*(.24f+1.72f*(1-flash));
                        Strand(p,p+radial*.19f,.018f,Honey*(flash*1.7f),0);
                    }
                }
            }
            // A roll may straddle either end of the lap, even when gates are faded.
            CometTrails(origin,roll,kick,sprint*visible,sprintPhase);
            Finish();
        }

        internal void FinishRoll(Transform eye, float roll, float kick)
        {
            Begin(eye);
            CometTrails(eye.position,roll,kick,0,0);
            Finish();
        }

        void CometTrails(Vector3 origin,float roll,float kick,float sprint,float phase)
        {
            // Paired comet trails turn once with the blade. Their depth
            // differs along the path, so the winding is legible in stereo.
            if (kick>.006f || sprint>.01f)
            {
                float intensity = Mathf.Max(kick,sprint*.84f);
                for(int side=0;side<2;++side)
                {
                    Color hue = side==1 ? Honey : SkyJade;
                    Vector3 prev = default;
                    for(int k=0;k<=42;++k)
                    {
                        float u=k/42f;
                        float a=side*Mathf.PI-roll+.56f+u*(3.08f+1.6f*sprint)+phase;
                        var p = origin+SkyAxis(a)*(1.21f+u*.87f)+ Vector3.forward*(.59f+u*6.8f);
                        float value = intensity*Mathf.Sin(Mathf.PI*u);
                        if (k>0)
                        {
                            Strand(prev,p,.118f,hue*(.31f*value));
                            Strand(prev,p,.028f,hue*(2.31f*value));
                            var edge = SkyAxis(a)*(.086f+.038f*Mathf.Sin(a*6));
                            Strand(prev+edge,p+edge,.014f,Silver*(.81f*value));
                        }
                        if(k%8==0) Flare(p,.22f,hue,value);
                        prev=p;
                    }
                }
            }
        }

        void CloudGate(Vector3 center,float radius,float spin,float visible,bool lit,float held)
        {
            Color gold = Honey*(visible*(lit?2.05f:1.19f));
            Color rim = (lit?SkyJade:Silver)*(visible*(lit?1.68f:.62f));
            const int count=72;
            for(int i=0;i<count;++i)
            {
                float a=spin+2*Mathf.PI*i/count;
                var e=SkyAxis(a);
                var v=SkyAxis(a+2*Mathf.PI/count);
                var p=center+e*radius;
                var q=center+v*radius;
                Strand(p,q,.21f,gold*.35f);
                Strand(p,q,.051f,gold);
                if(i%6<5) Strand(p-e*.149f,q-v*.149f,.022f,rim);
                if (i%2==0)
                    Strand(p+e*.08f,p+e*(i%6==0?.31f:.17f),.033f,gold,.16f);
                if (i%9==0)
                {
                    var h = new Vector3(e.y,-e.x,0)*.124f;
                    for(int s=-1;s<=1;s+=2)
                    {
                        Strand(p-e*.274f,p+h*s,.029f,rim);
                        Strand(p+h*s,p+e*.221f,.023f,gold);
                    }
                    Flare(p,.48f,Honey,visible*(1f+held*.53f));
                }
            }
        }

        void SprintCue(Vector3 origin,float time,float held,float alpha)
        {
            float forward = Mathf.Repeat(time*1.33f,1);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 target = origin+new Vector3(.44f*s,-.096f,1.65f);
                for(int j=0;j<3;++j)
                {
                    float u=(j+forward)/3;
                    var axis=Vector3.up;
                    var across=Vector3.right;
                    var p=target+axis*(.29f*u);
                    var c=(held>.2f?SkyJade:Honey)*(alpha*1.95f*Mathf.Sin(Mathf.PI*u));
                    for(int k=-1;k<=1;k+=2)
                        Strand(p-axis*.048f+across*(k*.064f),p,.019f,c);
                }
            }
        }

        void Slipstream(Vector3 origin,float dist,float visible,float roll,float kick,float sprint,float lean)
        {
            for(int i=0;i<116;++i)
            {
                float u=Mathf.Repeat(dist*(.045f+.014f*Hash(i+110))+Hash(i+920),1);
                float a=Hash(i+137)*6.2831853f-roll;
                float r=1.4f+Hash(i+382)*3.4f;
                var dir=SkyAxis(a);
                var p=origin+dir*r+Vector3.forward*(.48f+10.5f*(1-u))-Vector3.right*lean*.44f;
                float v=visible*Mathf.Sin(u*Mathf.PI);
                Color color = i%3==0?SkyJade:Honey;
                float length=.06f+Hash(i+221)*(.36f+kick*.49f+sprint*.91f);
                Strand(p,p+Vector3.forward*length,.010f+length*.007f,color*(v*(.91f+sprint)),.06f);
                if(i%3==1) Dot(p,.033f,color*v);
            }
        }
    }
}
