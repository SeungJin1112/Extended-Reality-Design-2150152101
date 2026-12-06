using UnityEngine;

namespace Backrooms
{
    // 버려진 관람차가 아주 천천히 돈다. 탑승칸은 바퀴의 고리 지점을 따라 원을 그리며 늘 아래로 매달려 있고, 살짝 흔들린다.
    // 바퀴 · 탑승칸은 같은 부모(모델) 아래 형제이며, 계산은 모두 그 부모의 로컬 좌표에서 한다.
    public class FerrisWheelSpin : MonoBehaviour
    {
        public Transform wheel;
        public Transform[] cars = new Transform[0];
        [Tooltip("부모 로컬 기준 회전축 (바퀴 면에 수직)")]
        public Vector3 localAxis = Vector3.right;
        [Tooltip("초당 회전 각도. 2.5면 한 바퀴에 약 2분 24초")]
        public float degreesPerSecond = 2.5f;
        [Tooltip("탑승칸이 앞뒤로 흔들리는 최대 각도")]
        public float swayDegrees = 2.5f;

        Vector3 hub;
        Quaternion wheelRot0;
        Vector3[] hinge0;
        Quaternion[] carRot0;
        float hang; // 탑승칸 피벗에서 위쪽 고리 지점까지 거리
        float angle;
        bool ready;

        void Awake() => Init();

        void Init()
        {
            if (ready || wheel == null) return;
            hub = wheel.localPosition;
            wheelRot0 = wheel.localRotation;
            // 맨 위 · 맨 아래 탑승칸의 피벗이 중심축에서 위아래로 다른 거리에 있으면, 그 차이의 절반이 고리까지의 높이다.
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var c in cars) { if (c == null) continue; top = Mathf.Max(top, c.localPosition.y); bottom = Mathf.Min(bottom, c.localPosition.y); }
            hang = cars.Length > 1 ? (2f * hub.y - top - bottom) / 2f : 0f;
            hinge0 = new Vector3[cars.Length];
            carRot0 = new Quaternion[cars.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                hinge0[i] = cars[i].localPosition + Vector3.up * hang;
                carRot0[i] = cars[i].localRotation;
            }
            angle = 0f;
            ready = true;
        }

        void Update() => SetAngle(angle + degreesPerSecond * Time.deltaTime);

        // 에디터 확인용으로도 쓴다.
        public void SetAngle(float degrees)
        {
            Init();
            if (!ready) return;
            angle = Mathf.Repeat(degrees, 360f);
            var axis = localAxis.normalized;
            var q = Quaternion.AngleAxis(angle, axis);
            wheel.localRotation = q * wheelRot0;
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                var hinge = hub + q * (hinge0[i] - hub);
                float sway = swayDegrees * Mathf.Sin(Time.time * 0.7f + i * 1.3f);
                var s = Quaternion.AngleAxis(sway, axis);
                cars[i].localPosition = hinge + s * (Vector3.down * hang);
                cars[i].localRotation = s * carRot0[i];
            }
        }

        // 원래 자세로 되돌린다 (에디터 사진 찍은 뒤).
        public void ResetPose()
        {
            if (!ready) return;
            wheel.localRotation = wheelRot0;
            for (int i = 0; i < cars.Length; i++)
                if (cars[i] != null) { cars[i].localPosition = hinge0[i] + Vector3.down * hang; cars[i].localRotation = carRot0[i]; }
            ready = false;
        }
    }
}
