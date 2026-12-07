using UnityEngine;

namespace Backrooms
{
    // 마네킹류 괴물: 쫓아오지도 움직이지도 않고, 닿아도 아무 일 없다. 놀래키기만 한다.
    // 플레이어가 안 보는 사이, "고개만 돌리면 보이는" 등 뒤 · 옆 자리에 서 있다가 (가리는 벽 없음)
    // 눈에 띄는 순간 낮은 효과음이 나고, 다시 눈을 떼면 사라진다. 잠시 뒤 다른 자리에서 또 나타난다.
    // 같은 순간에는 세계 전체에서 한 마리만 나타나고, 등장 사이에는 globalGap 만큼 쉰다.
    public class MannequinPresence : MonoBehaviour
    {
        public GameObject body;
        public Vector3[] spots;
        public AudioClip sting;
        [Range(0f, 1f)] public float stingVolume = 0.55f;
        public float triggerRange = 20f;      // 이 거리 안의 자리에서만 나타난다
        public float minDistance = 4.5f;      // 너무 가까이엔 세우지 않는다
        public Vector2 globalGap = new Vector2(10f, 20f); // 한 번 사라진 뒤 (어느 괴물이든) 다음 등장까지
        public float firstDelay = 8f;         // 구역에 들어와 처음 나타나기까지 최소 시간
        public float lingerUnseen = 1.2f;     // 들킨 뒤 눈을 뗀 채 이만큼 지나면 사라진다
        public float maxWait = 25f;           // 세워 뒀는데 이만큼 못 보면 다른 자리로 옮긴다

        enum State { Waiting, Placed, Seen }
        State state = State.Waiting;
        float placedAt, unseenFor, retryAt;
        Vector3 spot;
        AudioSource sfx;

        static int active;         // 지금 나와 있는 괴물 수
        static float globalNext;   // 다음 등장이 가능한 시각
        static float lastSting = -100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { active = 0; globalNext = 0f; lastSting = -100f; }

        void Awake()
        {
            if (body != null) body.SetActive(false);
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 1f;
            sfx.minDistance = 2f;
            sfx.maxDistance = 25f;
            sfx.dopplerLevel = 0f;
        }

        void OnEnable() => retryAt = Time.time + firstDelay;

        void OnDisable()
        {
            if (state != State.Waiting) active = Mathf.Max(0, active - 1);
            state = State.Waiting;
            if (body != null) body.SetActive(false);
        }

        static Vector3 Chest(Vector3 p) => p + Vector3.up * 1.3f;

        void Update()
        {
            if (body == null || spots == null || spots.Length == 0 || PlayerView.Cam == null) return;
            switch (state)
            {
                // 1) 차례가 오면 등 뒤 · 옆의 "보이는 줄 모르는" 자리에 세운다
                case State.Waiting:
                    if (Time.time < retryAt || Time.time < globalNext || active > 0) break;
                    if (!TryPick(out spot)) { retryAt = Time.time + 1f; break; }
                    Place(spot);
                    active++;
                    state = State.Placed;
                    placedAt = Time.time;
                    break;

                // 2) 돌아보는 순간 들킨다 → 효과음
                case State.Placed:
                    if (PlayerView.Sees(Chest(spot), body.transform))
                    {
                        if (sting != null && Time.time - lastSting > 3f) sfx.PlayOneShot(sting, stingVolume);
                        lastSting = Time.time;
                        ZoneAudio.Encounter();
                        state = State.Seen;
                        unseenFor = 0f;
                        break;
                    }
                    // 너무 오래 못 보거나 멀어지면, 안 보는 사이 거둬서 다시 고른다
                    if ((Time.time - placedAt > maxWait || PlayerView.Distance(Chest(spot)) > triggerRange + 6f) && !PlayerView.InView(Chest(spot), 0.25f))
                        Hide(2f);
                    break;

                // 3) 다시 눈을 떼면 사라진다
                case State.Seen:
                    if (PlayerView.Sees(Chest(spot), body.transform)) { unseenFor = 0f; break; }
                    unseenFor += Time.deltaTime;
                    if (unseenFor > lingerUnseen && !PlayerView.InView(Chest(spot), 0.25f))
                    {
                        Hide(0f);
                        globalNext = Time.time + Random.Range(globalGap.x, globalGap.y);
                    }
                    break;
            }
        }

        // 가리는 벽 없이 바로 보이는 거리 안의 자리 중, 지금은 시야 밖(되도록 등 뒤)인 곳
        bool TryPick(out Vector3 best)
        {
            best = Vector3.zero;
            var cam = PlayerView.Cam.transform;
            var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            float bestScore = float.MinValue;
            foreach (var s in spots)
            {
                var c = Chest(s);
                float d = PlayerView.Distance(c);
                if (d < minDistance || d > triggerRange) continue;
                if (Mathf.Abs(s.y - (cam.position.y - 1.5f)) > 2.5f) continue; // 다른 층
                if (PlayerView.InView(c, 0.3f) || !PlayerView.ClearLine(c, body.transform)) continue;
                var to = Vector3.ProjectOnPlane(c - cam.position, Vector3.up).normalized;
                float score = -Vector3.Dot(fwd, to) + Random.value * 0.4f - d * 0.01f;
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return bestScore > float.MinValue;
        }

        void Hide(float retry)
        {
            body.SetActive(false);
            active = Mathf.Max(0, active - 1);
            state = State.Waiting;
            retryAt = Time.time + retry;
        }

        void Place(Vector3 at)
        {
            body.transform.position = at;
            var to = PlayerView.Cam.transform.position - at;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(to);
            body.SetActive(true);
        }
    }
}
