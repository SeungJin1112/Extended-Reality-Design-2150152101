using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Backrooms
{
    // 구역 사이를 잇는 엘리베이터.
    // Departure: 카드 리더기가 Unlock() → 딩 · 문 열림 → 플레이어가 타서 불 켜진 층 버튼을 누르면 → 문 닫힘 · 이동 → 다음 구역 Arrival 엘리베이터로 옮겨 감
    // Arrival  : 다른 구역에서 넘어오면 BeginArrival() → 도착 딩 · 문 열림
    // 엘리베이터의 로컬 원점은 바깥 문 위치(바닥), +Z가 칸 안쪽이다.
    public class ElevatorController : MonoBehaviour
    {
        public enum Role { Departure, Arrival }

        public Role role = Role.Departure;
        public string zoneName;
        public string targetZone;
        public string floorLabel = "B3";
        public string targetFloorLabel = "B4";

        [Header("Doors")]
        [Tooltip("움직이는 문짝들 (QA Elevator는 좌우 2단: 바깥 문 4장 + 안쪽 문 4장)")]
        public Transform[] doorLeaves = new Transform[0];
        [Tooltip("문짝별 '완전히 열림' 이동량 (부모 기준 로컬)")]
        public Vector3[] doorOffsets = new Vector3[0];
        public float doorTime = 1.8f;

        [Header("Cabin")]
        public Vector3 cabinCenter = new Vector3(0f, 1.2f, 0.85f);
        public Vector3 cabinSize = new Vector3(1.5f, 2.4f, 1.4f);
        public Light cabinLight;
        [Tooltip("층 표시 글자 (TextMeshPro). 비어 있으면 displayAnchors에 캔버스 글자를 만든다.")]
        public TMP_Text[] floorTexts = new TMP_Text[0];
        [Tooltip("층 표시 글자에서 지하 'B'를 바꿔 쓸 글자 (디지털 폰트의 B는 8처럼 보여서 b로 표시)")]
        public string basementGlyph = "B";
        public GameObject[] downArrows = new GameObject[0];
        public Transform[] displayAnchors = new Transform[0];
        public ElevatorButton[] buttons;

        [Header("Audio")]
        public AudioClip dingClip;
        public AudioClip doorClip;
        public AudioClip doorCloseClip;
        public AudioClip motorClip;
        public AudioClip errorClip;
        public AudioSource doorAudio;
        public AudioSource motorAudio;

        Vector3[] closed;
        float doorOpen, doorTarget;
        float lightBase;
        Text[] displays;

        public bool Unlocked { get; private set; }
        public bool Busy { get; private set; }
        public bool DoorsOpen => doorOpen > 0.98f;

        void Awake()
        {
            closed = new Vector3[doorLeaves.Length];
            for (int i = 0; i < doorLeaves.Length; i++)
                if (doorLeaves[i] != null) closed[i] = doorLeaves[i].localPosition;
            if (cabinLight != null) lightBase = cabinLight.intensity;
            BuildDisplays();
            ShowFloor(floorLabel, "");
            foreach (var b in buttons)
                if (b != null) { b.elevator = this; b.SetLit(role == Role.Departure && b.isTarget); }
        }

        // ---------- 외부 호출 ----------

        public void Unlock()
        {
            if (Unlocked || role != Role.Departure) return;
            Unlocked = true;
            StartCoroutine(OpenAfterDing(0.6f));
        }

        public void OnButton(ElevatorButton button)
        {
            bool ok = role == Role.Departure && Unlocked && !Busy && button.isTarget && DoorsOpen && PlayerInside();
            if (!ok)
            {
                if (motorAudio != null) motorAudio.PlayOneShot(errorClip != null ? errorClip : UiTones.Buzz, 0.5f);
                return;
            }
            StartCoroutine(Depart());
        }

        // 다른 구역에서 이 엘리베이터 안으로 막 옮겨 왔을 때 (화면이 어두운 상태)
        public void BeginArrival(string fromLabel)
        {
            StopAllCoroutines();
            Busy = true;
            SetDoors(0f, instant: true);
            if (motorAudio != null && motorClip != null) { motorAudio.clip = motorClip; motorAudio.loop = true; motorAudio.Play(); }
            ShowFloor(floorLabel, "▼");
            StartCoroutine(FinishArrival());
        }

        public bool PlayerInside()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var p = transform.InverseTransformPoint(cam.transform.position) - cabinCenter;
            // 문턱(앞쪽 25cm)에 걸쳐 있으면 안에 탄 것으로 보지 않는다.
            return Mathf.Abs(p.x) < cabinSize.x / 2 && p.z < cabinSize.z / 2 && p.z > -cabinSize.z / 2 + 0.25f;
        }

        // ---------- 시퀀스 ----------

        IEnumerator OpenAfterDing(float delay)
        {
            Busy = true;
            yield return new WaitForSeconds(delay);
            Play(doorAudio, dingClip, 0.9f);
            ShowFloor(floorLabel, "");
            yield return new WaitForSeconds(0.7f);
            yield return MoveDoors(1f);
            Busy = false;
        }

        IEnumerator Depart()
        {
            Busy = true;
            foreach (var b in buttons) if (b != null && b.isTarget) b.SetLit(true);
            yield return new WaitForSeconds(0.6f);
            yield return MoveDoors(0f);

            if (motorAudio != null && motorClip != null) { motorAudio.clip = motorClip; motorAudio.loop = true; motorAudio.volume = 0.7f; motorAudio.Play(); }
            ShowFloor(floorLabel, "▼");
            yield return Flicker(2.4f);
            ShowFloor(targetFloorLabel, "▼");

            var fader = ScreenFader.Instance;
            if (fader != null) yield return fader.FadeOut(1f);
            if (motorAudio != null) motorAudio.Stop();
            Busy = false;

            // Transfer 안에서 이 구역(=이 오브젝트)이 비활성화되므로, 이후 연출은 도착 엘리베이터와 페이더가 이어서 돌린다.
            var director = ZoneDirector.Instance;
            var arrival = director != null ? director.Transfer(this, targetZone) : null;
            if (arrival != null) arrival.BeginArrival(floorLabel);
            if (fader != null) fader.FadeTo(0f, 1f);
        }

        IEnumerator FinishArrival()
        {
            // 구역이 켜진 바로 그 프레임에 바꾼 글자는 b 스프라이트(보조 메시)가 빠진 채 남을 수 있어, 한 프레임 뒤 다시 그린다.
            yield return null;
            Redraw();
            yield return new WaitForSeconds(2.2f);
            yield return Flicker(0.6f);
            if (motorAudio != null) motorAudio.Stop();
            ShowFloor(floorLabel, "");
            Play(doorAudio, dingClip, 0.9f);
            yield return new WaitForSeconds(0.8f);
            yield return MoveDoors(1f);
            Busy = false;
        }

        IEnumerator MoveDoors(float to)
        {
            Play(doorAudio, to > 0.5f || doorCloseClip == null ? doorClip : doorCloseClip, 0.8f);
            doorTarget = to;
            while (!Mathf.Approximately(doorOpen, to)) yield return null;
        }

        // 이동 중 조명이 가끔 약해졌다 돌아온다.
        IEnumerator Flicker(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                if (cabinLight != null)
                    cabinLight.intensity = lightBase * (Random.value < 0.08f ? Random.Range(0.25f, 0.6f) : Random.Range(0.92f, 1f));
                yield return new WaitForSeconds(0.06f);
            }
            if (cabinLight != null) cabinLight.intensity = lightBase;
        }

        // ---------- 문 · 표시판 ----------

        void SetDoors(float value, bool instant)
        {
            doorTarget = value;
            if (instant) { doorOpen = value; ApplyDoors(); }
        }

        void Update()
        {
            if (Mathf.Approximately(doorOpen, doorTarget)) return;
            doorOpen = Mathf.MoveTowards(doorOpen, doorTarget, Time.deltaTime / Mathf.Max(0.1f, doorTime));
            ApplyDoors();
        }

        void ApplyDoors()
        {
            float e = Mathf.SmoothStep(0f, 1f, doorOpen);
            for (int i = 0; i < doorLeaves.Length; i++)
                if (doorLeaves[i] != null && i < doorOffsets.Length) doorLeaves[i].localPosition = closed[i] + doorOffsets[i] * e;
        }

        void BuildDisplays()
        {
            if (displayAnchors == null || (floorTexts != null && floorTexts.Length > 0)) { displays = new Text[0]; return; }
            displays = new Text[displayAnchors.Length];
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < displayAnchors.Length; i++)
            {
                var anchor = displayAnchors[i];
                if (anchor == null) continue;
                var go = new GameObject("FloorDisplay", typeof(RectTransform), typeof(Canvas));
                go.transform.SetParent(anchor, false);
                go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(400f, 140f);
                rt.localScale = Vector3.one * 0.0007f;
                var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
                textGo.transform.SetParent(go.transform, false);
                var trt = (RectTransform)textGo.transform;
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
                trt.offsetMin = trt.offsetMax = Vector2.zero;
                var t = textGo.GetComponent<Text>();
                t.font = font; t.fontSize = 100; t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = new Color(1f, 0.55f, 0.18f);
                t.raycastTarget = false;
                displays[i] = t;
            }
        }

        void Redraw()
        {
            if (floorTexts == null) return;
            foreach (var t in floorTexts)
                if (t != null && t.isActiveAndEnabled) t.ForceMeshUpdate(true, true);
        }

        void ShowFloor(string label, string arrow)
        {
            if (floorTexts != null)
                foreach (var t in floorTexts)
                {
                    if (t == null) continue;
                    t.text = string.IsNullOrEmpty(basementGlyph) ? label : label.Replace("B", basementGlyph);
                }
            if (downArrows != null)
                foreach (var a in downArrows)
                    if (a != null) a.SetActive(!string.IsNullOrEmpty(arrow));
            if (displays == null) return;
            foreach (var d in displays)
                if (d != null) d.text = string.IsNullOrEmpty(arrow) ? label : $"{arrow} {label}";
        }

        static void Play(AudioSource source, AudioClip clip, float volume)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, volume);
        }
    }
}
