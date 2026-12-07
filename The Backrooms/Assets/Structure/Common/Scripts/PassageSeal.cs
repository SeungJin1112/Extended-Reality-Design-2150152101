using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace Backrooms
{
    // 지나온 통로가 사라지고 벽이 된다.
    //   - 플레이어 머리가 area(이 오브젝트 로컬 좌표) 안에 들어오고, 통로에서 minDistance 이상 떨어지면 발동
    //   - lookAway를 켜면 통로가 시야 밖일 때만 바꾼다 (몰래 바뀜)
    //   - shake를 켜면 화면이 흔들리고 낮은 울림이 나며, 흔들리는 도중에 바뀐다
    public class PassageSeal : MonoBehaviour
    {
        [Tooltip("사라질 것 (구멍 가장자리, 엘리베이터 등)")] public GameObject[] hide = new GameObject[0];
        [Tooltip("나타날 벽 (씬에서는 꺼 둔다)")] public GameObject[] show = new GameObject[0];
        public Transform passage;
        public bool useArea = true;
        public Vector3 areaCenter;
        public Vector3 areaSize = Vector3.one;
        public float minDistance = 1.5f;
        [Tooltip("0보다 크면, 먼저 통로에서 이 거리 안에 들어왔던 적이 있어야 발동 (엘리베이터로 도착한 뒤에만)")]
        public float armDistance;
        bool armed;
        public bool lookAway;
        [Tooltip("통로와 시선 사이 각도가 이보다 크면 '안 보는 중'")] public float lookAwayAngle = 80f;
        public bool shake;
        public float shakeDuration = 1.8f;
        public float shakeAmplitude = 0.035f;
        [Range(0f, 1f)] public float swapAt = 0.3f;
        [Tooltip("벽이 생긴 뒤 (흔들림이 끝나고) afterDelay초 뒤에 띄울 혼잣말")] public NarrationSubtitles.Line[] afterLines = new NarrationSubtitles.Line[0];
        public float afterDelay = 0.8f;

        bool done;
        XROrigin origin;

        void OnEnable()
        {
            if (done) return;
            foreach (var g in show) if (g != null) g.SetActive(false);
        }

        void Update()
        {
            if (done) return;
            if (origin == null) origin = FindObjectOfType<XROrigin>();
            if (origin == null || origin.Camera == null) return;
            var head = origin.Camera.transform;
            if (useArea && !new Bounds(areaCenter, areaSize).Contains(transform.InverseTransformPoint(head.position))) return;
            if (passage != null)
            {
                var to = passage.position - head.position;
                to.y = 0f;
                if (armDistance > 0f && !armed) { if (to.magnitude <= armDistance) armed = true; return; }
                if (to.magnitude < minDistance) return;
                var fwd = head.forward; fwd.y = 0f;
                if (lookAway && Vector3.Angle(fwd, to) < lookAwayAngle) return;
            }
            Trigger();
        }

        public void Trigger()
        {
            if (done) return;
            done = true;
            if (shake && isActiveAndEnabled) StartCoroutine(Shake());
            else { Swap(); if (isActiveAndEnabled) StartCoroutine(AfterLines()); }
        }

        public bool Sealed => done;

        void Swap()
        {
            foreach (var g in hide) if (g != null) g.SetActive(false);
            foreach (var g in show) if (g != null) g.SetActive(true);
            Physics.SyncTransforms();
        }

        IEnumerator Shake()
        {
            if (origin == null) origin = FindObjectOfType<XROrigin>();
            // 카메라 위치는 헤드 트래킹이 덮어쓰므로, 그 부모(Camera Offset)를 흔든다.
            var rig = origin != null && origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : null;
            PlayRumble(origin != null && origin.Camera != null ? origin.Camera.transform.position : transform.position);
            var basePos = rig != null ? rig.localPosition : Vector3.zero;
            bool swapped = false;
            float seed = Random.value * 100f;
            for (float t = 0f; t < shakeDuration; t += Time.deltaTime)
            {
                float k = t / shakeDuration;
                // 확 커졌다가 잦아드는 세기
                float env = Mathf.Clamp01(k * 8f) * (1f - k) * (1f - k);
                float s = shakeAmplitude * env;
                var off = new Vector3(Mathf.PerlinNoise(seed, t * 22f) - 0.5f, (Mathf.PerlinNoise(seed + 7f, t * 26f) - 0.5f) * 0.6f, Mathf.PerlinNoise(seed + 13f, t * 22f) - 0.5f) * 2f * s;
                if (rig != null) rig.localPosition = basePos + off;
                if (!swapped && k >= swapAt) { Swap(); swapped = true; }
                yield return null;
            }
            if (rig != null) rig.localPosition = basePos;
            if (!swapped) Swap();
            yield return AfterLines();
        }

        IEnumerator AfterLines()
        {
            if (afterLines == null || afterLines.Length == 0) yield break;
            yield return new WaitForSeconds(afterDelay);
            NarrationSubtitles.Interrupt(afterLines);
        }

        void PlayRumble(Vector3 at)
        {
            const int rate = 22050;
            int n = Mathf.CeilToInt(rate * (shakeDuration + 0.6f));
            var data = new float[n];
            float brown = 0f, rumble = 0f;
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                brown = Mathf.Clamp(brown + ((float)rng.NextDouble() * 2f - 1f) * 0.06f, -1f, 1f) * 0.995f;
                rumble += (brown - rumble) * 0.08f;
                float env = Mathf.Clamp01(t * 12f) * Mathf.Pow(1f - t, 1.5f);
                data[i] = Mathf.Clamp(rumble * 2.8f * env + Mathf.Sin(i * 2f * Mathf.PI * 38f / rate) * 0.18f * env, -1f, 1f);
            }
            var clip = AudioClip.Create("SealRumble", n, 1, rate, false);
            clip.SetData(data, 0);
            var go = new GameObject("SealRumble");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 0f;
            src.volume = 0.9f;
            src.Play();
            Destroy(go, clip.length + 0.2f);
        }
    }
}
