using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Backrooms
{
    // 마지막 구역(빈 연구 거점)의 균열 앞에 들어서면 체험이 끝난다.
    // 무전 잡음 → 심장 박동 → 형광등이 하나씩 꺼짐 → 암전 → 어둠 속 타이틀 → 처음부터 다시 시작
    [RequireComponent(typeof(BoxCollider))]
    public class EndingSequence : MonoBehaviour
    {
        public AudioClip radioStatic;
        public AudioClip heartbeat;
        public AudioClip lightPop;
        public Renderer[] lightsOut = new Renderer[0];
        public string radioSpeaker = "관측팀 (무전)";
        [TextArea(1, 2)] public string radioLine = "…거점, 응답하라. 거기 누구 남아 있나?";
        [Tooltip("불이 꺼지고 화면이 어두워지는 동안 다시 들려오는 무전 (비우면 없음)")]
        [TextArea(1, 2)] public string fadeRadioLine = "";
        public string title = "THE BACKROOMS";
        [TextArea(1, 2)] public string caption = "당신은 아직, 그 안에 있습니다.";
        public float titleSeconds = 9f;
        public bool restart = true;

        [Header("해탈")]
        [Tooltip("다시 돌아온 Level 0(트리거 안)에 들어온 뒤 이만큼 지나면 엔딩이 시작된다. 0이면 들어오자마자")]
        public float delay = 25f;
        [Tooltip("무전 뒤 플레이어가 포기하고 받아들이는 독백")]
        public NarrationSubtitles.Line[] resignedLines = new NarrationSubtitles.Line[0];
        [Tooltip("엔딩이 시작되면 구역 배경음을 이 시간에 걸쳐 줄인다")]
        public float musicFade = 6f;

        public bool Started { get; private set; }
        public bool Finished { get; private set; }
        public bool Waiting => enteredAt >= 0f && !Started;
        float enteredAt = -1f;

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (Started || enteredAt >= 0f || other.GetComponentInParent<XROrigin>() == null) return;
            enteredAt = Time.time;
            if (delay <= 0f) Begin();
        }

        void Update()
        {
            if (!Started && enteredAt >= 0f && Time.time - enteredAt >= delay) Begin();
        }

        public void Begin()
        {
            if (Started) return;
            Started = true;
            // 구역이 바뀌어도 끝까지 가도록 플레이어 쪽(페이더) 오브젝트에서 돌린다.
            var host = ScreenFader.Instance != null ? (MonoBehaviour)ScreenFader.Instance : this;
            host.StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            var cam = Camera.main;
            var audio = new GameObject("EndingAudio").AddComponent<AudioSource>();
            DontDestroyOnLoad(audio.gameObject);
            audio.spatialBlend = 0f;
            audio.playOnAwake = false;

            // 엔딩 중에는 괴물이 더 나타나지 않는다.
            var zoneRoot = transform.root;
            foreach (var m in zoneRoot.GetComponentsInChildren<MannequinPresence>()) m.enabled = false;

            // 구역 배경음이 서서히 잦아든다.
            var zoneAudio = GetComponentInParent<ZoneAudio>();
            if (zoneAudio != null) StartCoroutineOnHost(FadeZoneAudio(zoneAudio, musicFade));

            // 무전 대사가 비어 있으면 무전 없이 바로 독백으로 넘어간다.
            if (!string.IsNullOrEmpty(radioLine))
            {
                if (radioStatic != null) audio.PlayOneShot(radioStatic, 0.7f);
                yield return new WaitForSeconds(1.2f);
                NarrationSubtitles.Play(new[] { new NarrationSubtitles.Line { speaker = radioSpeaker, text = radioLine, duration = 4.5f } });
                yield return new WaitForSeconds(5f);
            }
            else yield return new WaitForSeconds(1.5f);

            // 심장은 처음엔 빠르게 뛰다가, 포기하고 받아들이면서 점점 잦아든다.
            AudioSource beat = null;
            if (heartbeat != null)
            {
                beat = new GameObject("Heartbeat").AddComponent<AudioSource>();
                DontDestroyOnLoad(beat.gameObject);
                beat.clip = heartbeat; beat.loop = true; beat.spatialBlend = 0f; beat.volume = 0.55f; beat.Play();
            }

            // 해탈: 독백이 흐르는 동안 심장 박동이 느려지고 작아진다.
            if (resignedLines != null && resignedLines.Length > 0)
            {
                bool spoken = false;
                NarrationSubtitles.Play(resignedLines, () => spoken = true);
                float total = 0f;
                foreach (var l in resignedLines) total += l.duration > 0f ? l.duration : 4f;
                for (float t = 0f; !spoken && t < total + 6f; t += Time.deltaTime)
                {
                    float k = Mathf.Clamp01(t / Mathf.Max(1f, total));
                    if (beat != null) { beat.pitch = Mathf.Lerp(1f, 0.72f, k); beat.volume = Mathf.Lerp(0.55f, 0.3f, k); }
                    yield return null;
                }
                yield return new WaitForSeconds(0.8f);
            }

            // 불이 꺼지고 어두워지는 동안 무전이 다시 들려온다. (대답은 없다)
            if (!string.IsNullOrEmpty(fadeRadioLine))
            {
                if (radioStatic != null) audio.PlayOneShot(radioStatic, 0.5f);
                NarrationSubtitles.Play(new[] { new NarrationSubtitles.Line { speaker = radioSpeaker, text = fadeRadioLine, duration = 7f } });
            }

            // 먼 쪽 형광등부터 천천히 하나씩 꺼진다.
            foreach (var r in lightsOut)
            {
                if (r == null) continue;
                r.enabled = false;
                if (lightPop != null) AudioSource.PlayClipAtPoint(lightPop, r.transform.position, 0.45f);
                if (beat != null) beat.volume = Mathf.Max(0.18f, beat.volume - 0.02f);
                yield return new WaitForSeconds(Mathf.Min(0.7f, 10f / Mathf.Max(1, lightsOut.Length)));
            }

            // 천천히 어두워진다.
            var fader = ScreenFader.Instance;
            if (fader != null) yield return fader.FadeOut(5f);

            // 암전 상태에서 세계를 그리지 않게 하고(카메라는 UI 레이어만), 어둠 속에 타이틀만 띄운다.
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 1 << 5;
            }
            RenderSettings.fog = false;
            var card = BuildTitleCard(cam);
            if (fader != null) yield return fader.FadeIn(2f);
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                card.alpha = t / 2.5f;
                if (beat != null) beat.volume = Mathf.Lerp(0.9f, 0.35f, t / 2.5f);
                yield return null;
            }
            Finished = true;
            yield return new WaitForSeconds(titleSeconds);
            if (fader != null) yield return fader.FadeOut(2f);
            if (beat != null) Destroy(beat.gameObject);
            Destroy(audio.gameObject);
            if (!restart) yield break;

            NarrationSequence.ResetPlayed();
            SceneManager.LoadScene(0);
        }

        void StartCoroutineOnHost(IEnumerator routine)
        {
            var host = ScreenFader.Instance != null ? (MonoBehaviour)ScreenFader.Instance : this;
            host.StartCoroutine(routine);
        }

        static IEnumerator FadeZoneAudio(ZoneAudio za, float seconds)
        {
            float from = za.master;
            for (float t = 0f; t < seconds && za != null; t += Time.deltaTime)
            {
                za.master = Mathf.Lerp(from, 0f, t / seconds);
                yield return null;
            }
            if (za != null) za.master = 0f;
        }

        CanvasGroup BuildTitleCard(Camera cam)
        {
            var go = new GameObject("EndTitle", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup)) { layer = 5 };
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(3200f, 1200f);
            rt.localScale = Vector3.one * 0.0007f;
            if (cam != null)
            {
                var fwd = cam.transform.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                fwd.Normalize();
                go.transform.SetPositionAndRotation(cam.transform.position + fwd * 2.2f, Quaternion.LookRotation(fwd));
            }
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Label(go.transform, font, title, 220, FontStyle.Bold, new Color(0.88f, 0.86f, 0.78f), new Vector2(0f, 120f), 420f);
            Label(go.transform, font, caption, 96, FontStyle.Normal, new Color(0.7f, 0.7f, 0.68f), new Vector2(0f, -240f), 200f);
            var group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            return group;
        }

        static void Label(Transform parent, Font font, string text, int size, FontStyle style, Color color, Vector2 pos, float height)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text)) { layer = 5 };
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(3200f, height);
            rt.anchoredPosition = pos;
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = style; t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
        }
    }
}
