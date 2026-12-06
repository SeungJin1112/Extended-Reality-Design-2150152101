using System.Collections.Generic;
using UnityEngine;

namespace Backrooms
{
    // 이 영역(BoxCollider 크기) 안에서는 구역 기본 발소리 대신 이 발소리를 쓴다.
    [RequireComponent(typeof(BoxCollider))]
    public class FootstepSurface : MonoBehaviour
    {
        static readonly List<FootstepSurface> active = new List<FootstepSurface>();

        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.45f;

        BoxCollider box;

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        public static FootstepSurface At(Vector3 world)
        {
            foreach (var s in active)
            {
                var local = s.transform.InverseTransformPoint(world) - s.box.center;
                var half = s.box.size * 0.5f;
                if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && local.y <= half.y + 2f && local.y >= -half.y - 2f)
                    return s;
            }
            return null;
        }
    }
}
