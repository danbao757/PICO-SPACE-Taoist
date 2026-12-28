#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Intro;

// Aggregate only. Never record images, joint coordinates or microphone data.
// Start the opening and hall at full scale. Keep their timing budgets separate.
[DefaultExecutionOrder(30000)]
public sealed class LocalPicoTiming : MonoBehaviour
{
    double last, start, peak, peakAt;
    int lastCollections, slowWindows, frames, overBudget;
    const float LegacyScale=.8f, NormalScale=.9f, DetailScale=1f;
    bool pendingFallback, switched, hallReady;
    StoryFlow owner;
    HallStoryDirector hall;
    double windowStart;
    TaoistHandPoseDetector hands;
    int ticks, n33, n50, n100, chapter=-1;
    string shot, worst;
    bool release, finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Attach()
    {
        var go=new GameObject("LocalPicoTiming");
        DontDestroyOnLoad(go);
        go.AddComponent<LocalPicoTiming>();
    }

    void OnApplicationPause(bool paused)
    {
        if(paused) Summary(last);
        last=start=windowStart=0;
        frames=overBudget=slowWindows=0;
    }

    void SetScale(float scale, double now)
    {
        windowStart=now;
        frames=overBudget=slowWindows=0;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp &&
            !Mathf.Approximately(urp.renderScale,scale))
        {
            urp.renderScale=scale;
            Debug.Log($"[PicoTrial] scene={chapter} shot={shot} renderScale={scale:F2}");
        }
    }

    void LateUpdate()
    {
        double now=Time.realtimeSinceStartupAsDouble;
        var flow=StoryFlow.Active;
        var p=StoryPlayback.Active;
        if(!flow) return;
        if(start==0){start=now; lastCollections=GC.CollectionCount(0);}
        int index=flow.Chapter;
        string id=p && !string.IsNullOrEmpty(p.ShotId)?p.ShotId:"-";
        // A replay creates a new StoryFlow even when the chapter number is unchanged.
        if (owner!=flow)
        {
            Summary(now);
            owner=flow;
            hands=FindAnyObjectByType<TaoistHandPoseDetector>();
            hall=null;
            hallReady=false;
            if (index<=chapter) switched=false;
            else if (pendingFallback && index>0)
            {
                switched=true;
                Debug.Log("[PicoTrial] Sustained high frame time. Restored render scale 0.8.");
            }
            pendingFallback=false;
            chapter=index;
            shot=id;
            last=0;
            SetScale(switched ? LegacyScale : DetailScale,now);
        }
        if(index==0 && !hallReady)
        {
            // HoldPoster does not change ShotId. The dragon is disposed while
            // the view is covered, before the look-around poster fades in.
            if(!hall) hall=flow.GetComponent<HallStoryDirector>();
            if(hall && (hall.LookingAround || !hall.InArrival ||
                (hall.Dragon is { Active:false } && id==DragonOpening.Shot)))
            {
                Summary(now);
                hallReady=true;
                pendingFallback=false; // A slow dragon fight must not lower later scene quality.
                shot="HallPoster";
                last=0;
                SetScale(DetailScale,now);
            }
        }
        if(hallReady && (id==DragonOpening.Shot || id=="-")) id="HallPoster";
        if(last>0)
        {
            double dt=(now-last)*1000;
            ticks++;
            if (!switched && !pendingFallback && (index>0 || hallReady || id==DragonOpening.Shot) &&
                !flow.ReturningToReality)
            {
                if (windowStart==0)
                {
                    windowStart=now;
                    frames=overBudget=slowWindows=0;
                }
                else
                {
                    frames++;
                    if(dt>20)overBudget++;
                    if(now-windowStart>=4)
                    {
                        slowWindows=frames>0 && overBudget*4>frames ? slowWindows+1 : 0;
                        windowStart=now;
                        frames=overBudget=0;
                    }
                }
            }
            if(dt>33.333)n33++;
            if(dt>50)n50++;
            if(dt>100)n100++;
            if(dt>peak){peak=dt; peakAt=now; worst=id;}
            if(slowWindows>=2 && !pendingFallback)
            {
                if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp &&
                   urp.renderScale>NormalScale)
                {
                    Summary(now);
                    Debug.Log("[PicoTrial] Sustained high frame time. Returning to render scale 0.9.");
                    SetScale(NormalScale,now);
                }
                else pendingFallback=true; // Existing 0.8 protection at the next scene boundary.
            }
        }
        last=now;
        if((now-start>=5.0) || shot!=id || flow.Finished!=finished || flow.ReturningToReality!=release)
            Summary(now);
        shot=id;
        if(!p) return;
        if(release!=flow.ReturningToReality || finished!=flow.Finished)
        {
            release=flow.ReturningToReality; finished=flow.Finished;
            Debug.LogFormat(LogType.Log,LogOption.NoStacktrace,null,
                "[PicoTrial] t={0:F2} F04 release={1} requested={2} progress={3:F2} domeVisible={4} finished={5}",
                now,release,p.PassthroughRequested,p.ReleaseProgress,p.Visible,finished);
        }
    }

    void Summary(double now)
    {
        if(ticks>0 && now>start)
            Debug.LogFormat(LogType.Log,LogOption.NoStacktrace,null,
                "[PicoTrial] t={0:F2} scene={1} shot={2} span={3:F2}s fps={4:F1} peakMs={5:F1} peakAt={6:F2} during={7} gt33={8} gt50={9} gt100={10} gc={11} L={12} R={13} scale={14:F2} eye={15}x{16} meanMs={17:F2}",
                now,chapter,shot,now-start,ticks/(now-start),peak,peakAt,worst,n33,n50,n100,GC.CollectionCount(0)-lastCollections,
                hands && hands.IsLeftHandTracked,hands && hands.IsRightHandTracked,
                GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp ? urp.renderScale : 0f,
                XRSettings.eyeTextureWidth,XRSettings.eyeTextureHeight,(now-start)*1000/ticks);
        lastCollections=GC.CollectionCount(0);
        ticks=n33=n50=n100=0; peak=peakAt=0; start=now;
    }
}
#endif
