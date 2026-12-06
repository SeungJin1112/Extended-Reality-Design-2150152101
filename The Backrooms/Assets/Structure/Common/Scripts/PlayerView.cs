using UnityEngine;

namespace Backrooms
{
    // "안 보는 사이에" 일어나는 일들의 공통 판정: 플레이어 카메라가 이 지점을 보고 있는가 (화면 안 + 가리는 벽 없음)
    public static class PlayerView
    {
        static Camera cached;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        public static Camera Cam
        {
            get
            {
                if (cached == null || !cached.isActiveAndEnabled) cached = Camera.main;
                return cached;
            }
        }

        // margin: 화면 가장자리 여유 (VR 시야는 넓으므로 바깥쪽까지 "보인다"로 친다)
        public static bool Sees(Vector3 world, Transform ignore = null, float margin = 0.12f, float maxDistance = 45f)
            => InView(world, margin, maxDistance) && ClearLine(world, ignore);

        // 화면(시야각) 안에 들어오는가 (벽은 따지지 않음)
        public static bool InView(Vector3 world, float margin = 0.12f, float maxDistance = 45f)
        {
            var cam = Cam;
            if (cam == null) return false;
            var v = cam.WorldToViewportPoint(world);
            if (v.z <= 0.05f || v.z > maxDistance) return false;
            return !(v.x < -margin || v.x > 1f + margin || v.y < -margin || v.y > 1f + margin);
        }

        // 눈에서 그 지점까지 가리는 것이 없는가 (고개만 돌리면 보이는 자리인가)
        public static bool ClearLine(Vector3 world, Transform ignore = null)
        {
            var cam = Cam;
            if (cam == null) return false;
            var from = cam.transform.position;
            var dir = world - from;
            float dist = dir.magnitude;
            if (dist < 0.01f) return true;
            int n = Physics.RaycastNonAlloc(from, dir / dist, hits, dist - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (h.collider.transform.IsChildOf(cam.transform.root)) continue; // 플레이어 자신(손, 몸)
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue; // 굴러다니는 작은 물건
                return false;
            }
            return true;
        }

        public static float Distance(Vector3 world) => Cam != null ? Vector3.Distance(Cam.transform.position, world) : float.MaxValue;
    }

}
