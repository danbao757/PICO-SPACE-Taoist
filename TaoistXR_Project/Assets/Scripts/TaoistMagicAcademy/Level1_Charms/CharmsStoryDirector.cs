using System.Collections;
using TaoistMagicAcademy.Core;
using UnityEngine;

namespace TaoistMagicAcademy.Level1_Charms
{
    /// <summary>Chapter C. The C08 book can finish through its assisted landing.</summary>
    public sealed class CharmsStoryDirector : MonoBehaviour
    {
        private GameObject _room;
        private GameObject _cast;
        private GameObject _props;

        public IEnumerator Run(StoryPlayback player)
        {
            var lesson = FindAnyObjectByType<CharmsClassController>();
            if (lesson == null)
            {
                Debug.LogError("Scene1 requires CharmsClassController.", this);
                yield break;
            }

            lesson.StoryMode = true;
            // Start both reads at the class entrance, well before the C08 handoff.
            var book = Resources.LoadAsync<GameObject>("StoryProps/T08_Book");
            var finish = Resources.LoadAsync<Shader>("StoryProps/DeskBook");
#if UNITY_EDITOR
            // In desktop preview there is no headset to look up at the wig
            // (33 degrees above the horizon) or down at the desk.
            if (!UnityEngine.XR.XRSettings.isDeviceActive && player.Head.TryGetComponent<Camera>(out var preview))
                preview.fieldOfView = Mathf.Max(preview.fieldOfView, 84f);
#endif
            _room = GameObject.Find("/Environment_GothicClassroom");
            _cast = GameObject.Find("/NPCs_CharmsClass");
            _props = GameObject.Find("/CharmsProps");
            bool filmedAction = player.Has("C04_C07") && player.Has("C09_C11");

            if (player.Has("C01_C02") || player.Has("C03"))
            {
                ShowClassroom(false);
                yield return player.Play("C01_C02", 2.25f, () =>
                {
                    player.Preload("C03");
                }, 0, () =>
                {
                    player.Dialogue("魔咒课教授　“请安静，欢迎东方交换生！今天我们学漂浮咒，让桌上的羽毛浮起来。”");
                    StoryAudio.PlayVoice("V09_Charms_Welcome");
                });
                float waitV09 = 0f;
                while (StoryAudio.IsVoicePlaying && waitV09 < 1.35f) { waitV09 += Time.deltaTime; yield return null; }
                float tauntEnd = 0;
                yield return player.Play("C03", 3.65f, () =>
                {
                    player.Dialogue("马尔福　“连根魔杖都没有？怎么，东方交换生，打算把羽毛吹起来吗？”");
                    tauntEnd = Time.unscaledTime + StoryAudio.PlayVoice("V11_Malfoy_CharmsTaunt");
                    if (filmedAction) player.Preload("C04_C07");
                }, 0, () =>
                {
                    player.Dialogue("魔咒课教授　“看仔细了，挥动魔杖。现在轮到你们了！”");
                    StoryAudio.PlayVoice("V10_Charms_Demo");
                });
                // The last frame arrives before the last words. Keep both the
                // subtitle and audio, even when the player lifts immediately.
                while (Time.unscaledTime < tauntEnd ||
                    (StoryAudio.IsVoicePlaying && Time.unscaledTime < tauntEnd + .75f)) yield return null;
            }

            // Do not leave a locked-off shot of the floating wig behind a missing
            // resolution. Use the original interactive classroom for incomplete takes.
            if (!filmedAction || !player.Visible)
            {
                if (player.Visible) yield return player.Fade(true);
                player.Hide();
                ShowClassroom(true);
                yield return player.Fade(false);
            }

            if (!book.isDone) yield return book;
            if (!finish.isDone) yield return finish;
            player.Hint("抬掌起羽");
            lesson.AwaitingInput = true;
            // C03's white feather (583,630) answers a slow upturned hand
            // before the quick lift. This practice motion is optional.
            var hands = FindAnyObjectByType<TaoistHandPoseDetector>();
            var ray = Quaternion.Euler(-11.25f,-17.13f,0) * Vector3.forward;
            float start = Time.time;
            bool shimmer = false;
            while (!lesson.Levitating)
            {
                if (hands && hands.IsRightHandTracked && hands.RightPalmNormal.y > .6f)
                {
                    Vector3 feather = player.Head.position + ray * 1.85f;
                    HandMagic.Link(hands.RightPalmPose.position, feather, .47f);
                    if (!shimmer) HandMagic.Burst(feather);
                    shimmer = true;
                }
                if (Time.time - start > 3.5f && player.Prompt != "右掌快抬") player.Hint("右掌快抬");
                yield return null;
            }
            HandMagic.Burst(player.Head.position + ray * 1.85f);
            player.Hint("");

            const string protest = "魔咒课教授　“哎呀！快把教室恢复原样！先把我的假发、他的尖帽，还有桌上的古书放回原位！”";
            var foreground = new GameObject("Charms_InteractiveForeground").AddComponent<CharmsForeground>();
            foreground.gameObject.SetActive(false);
            bool prepared = false;
            if (filmedAction)
            {
                ShowClassroom(false);
                yield return player.Play("C04_C07", 2.65f, () =>
                {
                    player.Dialogue(protest);
                    StoryAudio.PlayVoice("V12_Charms_Angry");
                    player.Preload("C09_C11");
                    if (player.Visible)
                    {
                        foreground.Bind(lesson, player, book.asset as GameObject, finish.asset as Shader);
                        prepared = true;
                    }
                });
                if (!player.Visible) ShowClassroom(true);
            }
            else
            {
                player.Dialogue(protest);
                StoryAudio.PlayVoice("V12_Charms_Angry");
            }

            if (!prepared) foreground.Bind(lesson, player, book.asset as GameObject, finish.asset as Shader);
            foreground.gameObject.SetActive(true);
            // C04 already ends with the book hovering over its own desk.
            yield return new WaitForSeconds(filmedAction ? 1.15f : 3.4f);
            int shown = -1;
            bool bookLanded = false;
            lesson.AwaitingInput = true;
            while (lesson.Levitating)
            {
                if (lesson.BookDone && !bookLanded)
                {
                    bookLanded = true;
                    foreground.BookLanded();
                    if (lesson.Restored == 3)
                    {
                        // Leave a beat for the landing before V13 takes over the caption.
                        player.RaisedHint = true;
                        player.Hint("古书已归位");
                        while (lesson.BookLandedHint) yield return null;
                    }
                }
                if (shown != lesson.Restored)
                {
                    shown = lesson.Restored;
                    start = Time.time;
                    if (shown == 3)
                    {
                        foreground.ShowFeather();
                        player.Dialogue("卷发同学　“还有你的作业，羽毛就别收了。”");
                        float duration = StoryAudio.PlayVoice("V13_Curly_KeepFeather");
                        lesson.AwaitingInput = false;
                        yield return new WaitForSeconds(Mathf.Max(1.6f,duration));
                        lesson.BeginFeather();
                        lesson.AwaitingInput = true;
                        start = Time.time;
                    }
                }
                player.RaisedHint = lesson.BookFocus || lesson.BookLandedHint || shown == 3;
                string prompt = lesson.Instruction(Time.time - start);
                if (player.Prompt != prompt)
                {
                    if (prompt == CharmsClassController.HatProtest) player.Dialogue(prompt);
                    else player.Hint(prompt);
                }
                yield return null;
            }
            foreground.KeepFeather();
            player.RaisedHint = false;
            player.Hint("");
            while (!lesson.Settled) yield return null;

            const string praise = "魔咒课教授　“居然把满屋东西精准复原，还能独留这根羽毛！太漂亮了，这枚 S 章是你的。”";
            if (player.Has("C09_C11"))
            {
                // The opening repeats both returns. Keep the live hand-off in view
                // during the first words, then cut to the professor adjusting his wig.
                yield return player.Play("C09_C11", 1.2f, () => player.Dialogue(praise), 0.9, () =>
                {
                    StoryAudio.PlayVoice("V14_Charms_Praise");
                    foreground.gameObject.SetActive(false);
                    ShowClassroom(false);
                });
                if (!player.Visible) ShowClassroom(true);
            }
            else
            {
                player.Dialogue(praise);
                StoryAudio.PlayVoice("V14_Charms_Praise");
                yield return new WaitForSeconds(2f);
            }
            player.Hint("");
            lesson.AwardCharmsStamp();
        }
        private void ShowClassroom(bool visible)
        {
            if (_room != null) _room.SetActive(visible);
            if (_cast != null) _cast.SetActive(visible);
            if (_props != null) _props.SetActive(visible);
        }

    }
}
