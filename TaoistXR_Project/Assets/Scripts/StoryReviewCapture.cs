#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using Unity.Profiling;
using Unity.Collections;
using TaoistMagicAcademy.Core;

// Batch-only mono review. The Android player contains neither a capture component nor file paths.
// Direct VideoPlayer sound bypasses Unity's mixer. Log the actual playback clock for the final mux.
[DefaultExecutionOrder(31000)]
public sealed class StoryReviewCapture : MonoBehaviour
{
    const int Width = 1600, Height = 1000, Hz = 24;
    string path;
    bool record, finished;
    Camera eye;
    RenderTexture rt;
    StreamWriter frames, clips;
    double start, previous, scan;
    int cursor, pending, repeats, renders, lastRender = -1, sampleRate;
    VideoPlayer[] players = Array.Empty<VideoPlayer>();
    readonly Dictionary<VideoPlayer, VideoClip> started = new Dictionary<VideoPlayer, VideoClip>();
    double nextStamp;
    readonly BlockingCollection<(byte[] pixels,int count)> queue = new BlockingCollection<(byte[],int)>();
    readonly ConcurrentQueue<byte[]> pool = new ConcurrentQueue<byte[]>();
    Thread writer;
    System.Diagnostics.Process ff;
    Exception error;
    ProfilerRecorder gc;
    SkinnedMeshRenderer left, right;
    static StoryReviewCapture current;
    public static bool Benchmarking => current && current.sweep;
    bool sweep;
    float initialScale;
    int testFrame;
    static readonly float[] Scales = {.8f,.9f,1f,1f,.9f,.8f};
    double firstRender;
    StreamWriter scales;

    void Measure(UniversalRenderPipelineAsset rp)
    {
        if(!sweep || Clock<1.4 || !rp || !StoryPlayback.Active.Visible) return;
        // At rest before the look-around gate. Reverse the order for the second sample.
        int slot=testFrame / 312;
        int frame=testFrame++ % 312;
        if (slot>=Scales.Length)
        {
            rp.renderScale=initialScale;
            sweep=false;
            scales.Dispose();
            return;
        }
        if (frame==0) rp.renderScale=Scales[slot];
        if (frame==48) firstRender=Clock;
        if (frame==288)
        {
            double ms=(Clock-firstRender)*1000/240;
            Debug.Log($"[Scale] pass={slot} scale={rp.renderScale} ms={ms:F3}");
            scales.WriteLine($"{slot},{rp.renderScale:F1},{ms:F4}");
            if(slot<3)
            {
                var saved=RenderTexture.active;
                RenderTexture.active=rt;
                var image=new Texture2D(Width,Height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Width,Height),0,0);
                File.WriteAllBytes(path+"-scale"+slot+".png",image.EncodeToPNG());
                Destroy(image);
                RenderTexture.active=saved;
            }
        }
    }
    // A separate synchronous capture pass keeps the recorded camera, mixer and
    // every 24 fps movie on one timeline even if encoding takes longer than playback.
    // Performance runs never alter the video clocks or the simulation timestep.
    public static double Clock => current ? (current.fixedStep ? (double)current.cursor/Hz : Time.realtimeSinceStartupAsDouble-current.start) : 0;
    public static bool UsesFrameClock => current && current.fixedStep;
    bool fixedStep;
    FileStream mix;
    NativeArray<float> stereo;
    float[] samples;
    byte[] bytes;
    public static void SetVideoClock(VideoPlayer player)
    {
        if (Application.isBatchMode && Environment.GetEnvironmentVariable("PICO_RECORD")=="1" &&
            Array.IndexOf(Environment.GetCommandLineArgs(),"-storyFixed")>=0)
            player.timeUpdateMode=VideoTimeUpdateMode.GameTime;
    }

    void CaptureAudio()
    {
        int size=2*AudioRenderer.GetSampleCountForCaptureFrame();
        if(size==0) return;
        if(!stereo.IsCreated || stereo.Length!=size)
        {
            if(stereo.IsCreated) stereo.Dispose();
            stereo=new NativeArray<float>(size,Allocator.Persistent);
            samples=new float[size];
            bytes=new byte[size*sizeof(float)];
        }
        AudioRenderer.Render(stereo);
        stereo.CopyTo(samples);
        Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);
        mix.Write(bytes,0,bytes.Length);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartReview()
    {
        var path = Environment.GetEnvironmentVariable("PICO_REVIEW");
        if (!Application.isBatchMode || string.IsNullOrEmpty(path)) return;
        var host = new GameObject("Editor review");
        DontDestroyOnLoad(host);
        current = host.AddComponent<StoryReviewCapture>();
        current.Init(path);
    }

    void Init(string prefix)
    {
        path = prefix;
        sweep = Array.IndexOf(Environment.GetCommandLineArgs(),"-storyScales")>=0;
        if (sweep)
        {
            initialScale=((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).renderScale;
            scales=new StreamWriter(path+"-scale.csv"){AutoFlush=true};
        }
        record = Environment.GetEnvironmentVariable("PICO_RECORD") == "1";
        frames = new StreamWriter(path+".csv");
        frames.WriteLine("t,dt,scene,shot,playing,clipTime,gc0,alloc,draws,hands,render,scale");
        clips = new StreamWriter(path+".tsv"){AutoFlush=true};
        gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        rt = new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32);
        rt.Create();
        RenderPipelineManager.endCameraRendering += Rendered;
        EditorApplication.quitting += Close;
        sampleRate = AudioSettings.outputSampleRate;
        if (record)
        {
            fixedStep=Array.IndexOf(Environment.GetCommandLineArgs(),"-storyFixed")>=0;
            if(fixedStep)
            {
                Time.captureFramerate=Hz;
                AudioRenderer.Start();
                mix=File.Create(path+".pcm");
                File.WriteAllText(path+".pcm.sync","0.0\t0\n");
            }
            else ReviewMixTap.Begin(path+".pcm");
            for (int i=0;i<7;i++) pool.Enqueue(new byte[Width*Height*4]);
            var info = new System.Diagnostics.ProcessStartInfo("ffmpeg.exe",
                $"-nostdin -loglevel error -y -f rawvideo -pix_fmt rgba -s {Width}x{Height} -r {Hz} -i pipe:0 -vf vflip,format=yuv420p -threads 4 -c:v libx264 -preset ultrafast -tune zerolatency -crf 14 -g 60 -movflags +faststart \"{path}.mp4\"")
                { UseShellExecute=false, RedirectStandardInput=true, CreateNoWindow=true };
            ff = System.Diagnostics.Process.Start(info);
            writer = new Thread(Write){IsBackground=true};
            writer.Start();
        }
        start=previous=Time.realtimeSinceStartupAsDouble;
        Debug.Log($"[Review] start {path} record={record} audio={sampleRate} {AudioSettings.speakerMode} {GraphicsSettings.currentRenderPipeline}");
    }

    void Write()
    {
        try
        {
            using(var stream = ff.StandardInput.BaseStream)
                foreach (var frame in queue.GetConsumingEnumerable())
                {
                    for(int i=0;i<frame.count;i++) stream.Write(frame.pixels,0,frame.pixels.Length);
                    pool.Enqueue(frame.pixels);
                }
        }
        catch(Exception e) { error=e; }
    }

    void Rendered(ScriptableRenderContext context, Camera cam)
    {
        if (cam != eye) return;
        lastRender = Time.frameCount;
        renders++;
        if (!record || finished || error!=null) return;
        if(fixedStep)
        {
            if(pending>=4 || pool.IsEmpty) AsyncGPUReadback.WaitAllRequests();
            while(pool.IsEmpty && error==null) Thread.Sleep(1);
            CaptureAudio();
        }
        else if(pending>=4 || pool.IsEmpty) return;
        int next = fixedStep ? cursor+1 : (int)(Clock*Hz)+1;
        if(next<=cursor || !pool.TryDequeue(out byte[] buf)) return;
        int count=next-cursor;
        repeats+=count-1;
        cursor=next;
        pending++;
        AsyncGPUReadback.Request(rt,0,TextureFormat.RGBA32,req=>{
            pending--;
            if(req.hasError){error=new Exception("GPU readback failed");return;}
            req.GetData<byte>().CopyTo(buf);
            queue.Add((buf,count));
        });
    }

    // Look only under the active chapter's named hand, never at a sleeve, prop
    // or a legacy procedural mesh. Resolve once, then cache until scene change.
    public static SkinnedMeshRenderer FindHandSkin(Transform owner, bool rightHand)
    {
        string name = rightHand ? "Right Silk Hand" : "Left Silk Hand";
        var root = GameObject.Find(name);
        if (!root || root.scene != owner.gameObject.scene) return null;
        var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (skins.Length != 1)
            throw new InvalidOperationException($"{name}: expected one skinned hand, found {skins.Length}");
        var skin = skins[0];
        var mesh = skin.sharedMesh;
        if (!mesh || mesh.name != (rightHand ? "R01_Right" : "R01_Left") ||
            mesh.vertexCount == 0 || mesh.bindposeCount != 26 || !skin.sharedMaterial)
            throw new InvalidOperationException($"{name}: missing mesh, bind poses or material");
        var bones = skin.bones;
        if (bones.Length != mesh.bindposeCount || Array.Exists(bones, bone => !bone))
            throw new InvalidOperationException($"{name}: incomplete skin binding ({bones.Length}/{mesh.bindposeCount})");
        return skin;
    }

    public static bool HandVisible(SkinnedMeshRenderer skin) =>
        skin && skin.enabled && skin.gameObject.activeInHierarchy && skin.isVisible;

    void LateUpdate()
    {
        if(finished) return;
        // Leave the video decoder and encoder time on the desktop GPU. An uncapped
        // batch Game view otherwise renders hundreds of unnecessary frames per second.
        if(record && !sweep)
        {
            int wait=(int)(1000*(1.0/(fixedStep?Hz:96)-(Time.realtimeSinceStartupAsDouble-previous)));
            if(wait>0) Thread.Sleep(wait);
        }
        var player=StoryPlayback.Active;
        if(!player || !player.Head) return;
        double now=Time.realtimeSinceStartupAsDouble;
        if(!eye || eye.transform!=player.Head)
        {
            eye=player.Head.GetComponent<Camera>();
            left=right=null;
            if(record && !fixedStep) ReviewMixTap.NewScene(Clock);
            eye.targetTexture=rt;
            eye.aspect=(float)Width/Height;
            if(record && !fixedStep && eye.GetComponent<AudioListener>() && !eye.GetComponent<ReviewMixTap>())
                eye.gameObject.AddComponent<ReviewMixTap>();
            scan=0;
            Debug.Log($"[Review] camera {eye.name} fov={eye.fieldOfView} t={Clock:F3} listener={eye.GetComponent<AudioListener>()!=null}");
        }
        if(now>=scan)
        {
            scan=now+.22;
            players=FindObjectsByType<VideoPlayer>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if (!left) left=FindHandSkin(player.transform,false);
            if (!right) right=FindHandSkin(player.transform,true);
        }
        foreach(var v in players)
        {
            if(!v || v.audioOutputMode!=VideoAudioOutputMode.Direct || !v.clip || !v.isPlaying || v.frame<0) continue;
            if(started.TryGetValue(v,out var old) && old==v.clip && now<nextStamp) continue;
            nextStamp=now+.24;
            started[v]=v.clip;
            clips.WriteLine($"{v.clip.name}\t{Clock-v.time:F6}\t{v.time:F6}\t{v.clip.length:F6}");
        }
        var flow=StoryFlow.Active;
        int hands=(HandVisible(left) ? 1:0)+(HandVisible(right) ? 1:0);
        var rp=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Measure(rp);
        frames.WriteLine($"{now-start:F5},{(now-previous)*1000:F3},{(flow?flow.Chapter:-1)},{player.ShotId},{player.IsPlaying},{player.PlaybackTime:F4},{GC.CollectionCount(0)},{gc.LastValue},{UnityStats.drawCalls},{hands},{renders},{(rp?rp.renderScale:0):F2}");
        previous=now;
        if(error!=null){Debug.LogException(error);Close();}
        if(Time.frameCount>20 && lastRender<Time.frameCount-2) eye.Render();
    }

    public static void Finish()
    {
        if(current) current.Close();
    }

    void Close()
    {
        if(finished) return;
        finished=true;
        EditorApplication.quitting-=Close;
        RenderPipelineManager.endCameraRendering-=Rendered;
        if(record)
        {
            AsyncGPUReadback.WaitAllRequests();
            queue.CompleteAdding();
            writer.Join(10000);
            if(!ff.WaitForExit(15000) || ff.ExitCode!=0) Debug.LogError("[Review] encoder failure");
            if(fixedStep)
            {
                AudioRenderer.Stop();
                Time.captureFramerate=0;
                mix.Dispose();
                if(stereo.IsCreated) stereo.Dispose();
            }
            else ReviewMixTap.End();
        }
        if(sweep) scales?.Dispose();
        gc.Dispose();
        frames.Dispose(); clips.Dispose();
        Debug.Log($"[Review] seconds={previous-start:F3} renders={renders} movie={cursor} repeats={repeats} rate={sampleRate} error={error}");
    }
    void OnDestroy() => Close();
}

public sealed class ReviewMixTap : MonoBehaviour
{
    static readonly object Gate = new object();
    static FileStream output;
    static byte[] buffer;
    static StreamWriter times;
    static long origin;
    static bool first;
    public static void NewScene(double at)
    {
        lock(Gate)
        {
            origin=System.Diagnostics.Stopwatch.GetTimestamp()-(long)(at*System.Diagnostics.Stopwatch.Frequency);
            first=true;
        }
    }
    public static void Begin(string name)
    {
        lock(Gate) {output=File.Create(name); times=new StreamWriter(name+".sync"){AutoFlush=true}; buffer=new byte[65536];}
    }
    public static void End()
    {
        lock(Gate) {output?.Dispose();output=null;times?.Dispose();}
    }
    void OnAudioFilterRead(float[] data,int channels)
    {
        lock(Gate)
        {
            if(output==null)return;
            if(first)
            {
                first=false;
                double elapsed=(double)(System.Diagnostics.Stopwatch.GetTimestamp()-origin)/System.Diagnostics.Stopwatch.Frequency;
                times.WriteLine($"{elapsed:F6}\t{output.Position}");
            }
            int len=data.Length*4;
            if(buffer.Length<len)buffer=new byte[len];
            Buffer.BlockCopy(data,0,buffer,0,len);
            output.Write(buffer,0,len);
        }
    }
}
#endif
