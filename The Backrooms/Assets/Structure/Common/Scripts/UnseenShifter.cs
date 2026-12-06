using UnityEngine;

namespace Backrooms
{
    // 고무 오리처럼, 한 번 본 물건이 눈을 돌린 사이 다른 자리로 옮겨가 있는 연출.
    // spots: 옮겨갈 후보 자리(위치 + 회전). 옮길 때 새 자리도 플레이어가 보고 있지 않은 곳만 고른다.
    public class UnseenShifter : MonoBehaviour
    {
        public Vector3[] positions;
        public float[] yaws;
        public bool facePlayer;
        public float unseenDelay = 1.2f;
        public float activeRange = 22f;
        public int maxMoves = 6;

        bool seen;
        float unseenFor;
        int moves, current = -1;

        void Update()
        {
            if (positions == null || positions.Length == 0 || moves >= maxMoves) return;
            var p = transform.position + Vector3.up * 0.1f;
            if (PlayerView.Distance(p) > activeRange) { unseenFor = 0f; return; }
            if (PlayerView.Sees(p, transform)) { seen = true; unseenFor = 0f; return; }
            if (!seen) return;
            unseenFor += Time.deltaTime;
            if (unseenFor < unseenDelay) return;

            // 플레이어에게 보이지 않는 후보 중 하나로 옮긴다. (가까울수록 섬뜩하므로 가까운 쪽 우선)
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < positions.Length; i++)
            {
                if (i == current) continue;
                if (PlayerView.Sees(positions[i] + Vector3.up * 0.1f, transform)) continue;
                float d = PlayerView.Distance(positions[i]) + Random.Range(0f, 4f);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            if (best < 0) return;
            current = best;
            transform.position = positions[best];
            float yaw = yaws != null && best < yaws.Length ? yaws[best] : transform.eulerAngles.y;
            if (facePlayer && PlayerView.Cam != null)
            {
                var to = PlayerView.Cam.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) yaw = Quaternion.LookRotation(to).eulerAngles.y;
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var body = GetComponent<Rigidbody>();
            if (body != null) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            seen = false;
            unseenFor = 0f;
            moves++;
        }
    }

}
