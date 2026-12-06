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
        public string title = "THE BACKROOMS";
        [TextArea(1, 2)] public string caption = "당신은 아직, 그 안에 있습니다.";
        public float titleSeconds = 9f;
        public bool restart = true;

        public bool Started { get; private set; }
        public bool Finished { get; private set; }

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (Started || other.GetComponentInParent<XROrigin>() == null) return;
            Begin();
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

            if (radioStatic != null) audio.PlayOneShot(radioStatic, 0.7f);
            yield return new WaitForSeconds(1.2f);
            NarrationSubtitles.Play(new[] { new NarrationSubtitles.Line { speaker = radioSpeaker, text = radioLine, duration = 4.5f } });
            yield return new WaitForSeconds(3.5f);

            AudioSource beat = null;
            if (heartbeat != null)
            {
                beat = new GameObject("Heartbeat").AddComponent<AudioSource>();
                DontDestroyOnLoad(beat.gameObject);
                beat.clip = heartbeat; beat.loop = true; beat.spatialBlend = 0f; beat.volume = 0f; beat.Play();
            }

            // 먼 쪽 형광등부터 하나씩 꺼진다.
            foreach (var r in lightsOut)
            {
                if (r == null) continue;
                r.enabled = false;
                if (lightPop != null) AudioSource.PlayClipAtPoint(lightPop, r.transform.position, 0.6f);
                if (beat != null) beat.volume = Mathf.Min(0.9f, beat.volume + 0.12f);
                yield return new WaitForSeconds(0.9f);
            }

            var fader = ScreenFader.Instance;
            if (fader != null) yield return fader.FadeOut(2.5f);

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
