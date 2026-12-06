using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Backrooms
{
    // 손잡이를 직접 잡고 당겨야 빠져나오는 서랍. (캐비닛 기준 로컬 +Z 방향으로 열림)
    // VR: 손잡이 가까이에서 그립 → 손을 따라 움직인다. 멀리서 레이로는 잡을 수 없다. (NearOnly)
    // 데스크톱: 좌클릭을 누른 채 뒤로 물러나거나 마우스를 당기면 열린다.
    public class DrawerController : MonoBehaviour, IHandGrabbable
    {
        public Transform handle;
        public float travel = 0.4f;
        public AudioClip slideClip;

        XRSimpleInteractable interactable;
        Transform hand;
        AudioSource sfx;
        Vector3 closedLocal;
        float offset, grabOffset, velocity, movedSinceSound;

        public bool IsOpen => offset > travel * 0.5f;
        public float Openness => travel > 0f ? offset / travel : 0f;
        public bool Held => hand != null;

        void Awake()
        {
            closedLocal = transform.localPosition;
            if (handle == null) handle = transform.Find("Handle");
            if (handle == null) { enabled = false; return; }
            interactable = handle.GetComponent<XRSimpleInteractable>();
            if (interactable == null) interactable = handle.gameObject.AddComponent<XRSimpleInteractable>();
            NearOnly.Apply(interactable);
            interactable.selectEntered.AddListener(OnGrab);
            interactable.selectExited.AddListener(OnRelease);

            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 1f;
            sfx.minDistance = 0.6f;
            sfx.maxDistance = 8f;
            sfx.dopplerLevel = 0f;
        }

        void OnDestroy()
        {
            if (interactable == null) return;
            interactable.selectEntered.RemoveListener(OnGrab);
            interactable.selectExited.RemoveListener(OnRelease);
        }

        // 캐비닛 기준으로 world 위치가 서랍 축(+Z)에서 얼마나 앞에 있는지
        float AxisValue(Vector3 world)
        {
            var parent = transform.parent;
            var local = parent != null ? parent.InverseTransformPoint(world) : world;
            return local.z - closedLocal.z;
        }

        void OnGrab(SelectEnterEventArgs args) => BeginHandGrab(args.interactorObject.GetAttachTransform(interactable));
        void OnRelease(SelectExitEventArgs args) => EndHandGrab(null);

        public void BeginHandGrab(Transform grabbingHand)
        {
            if (grabbingHand == null) return;
            hand = grabbingHand;
            grabOffset = AxisValue(hand.position) - offset;
        }

        public void EndHandGrab(Transform releasingHand)
        {
            if (releasingHand == null || releasingHand == hand) hand = null;
        }

        void Update()
        {
            float before = offset;
            if (hand != null)
            {
                float target = Mathf.Clamp(AxisValue(hand.position) - grabOffset, 0f, travel);
                // 손을 따라가되 너무 순간이동하지 않게 (레일 마찰감)
                offset = Mathf.MoveTowards(offset, target, 2.5f * Time.deltaTime);
                velocity = (offset - before) / Mathf.Max(Time.deltaTime, 1e-4f);
            }
            else if (Mathf.Abs(velocity) > 0.01f)
            {
                // 놓은 뒤에는 조금 미끄러지다 멈춘다.
                offset = Mathf.Clamp(offset + velocity * Time.deltaTime, 0f, travel);
                velocity = Mathf.MoveTowards(velocity, 0f, 3f * Time.deltaTime);
                if (offset <= 0f || offset >= travel) velocity = 0f;
            }
            transform.localPosition = closedLocal + Vector3.forward * offset;

            // 일정 거리 이상 움직이기 시작할 때 한 번만 미끄러지는 소리를 낸다.
            float moved = Mathf.Abs(offset - before);
            if (moved > 0f)
            {
                movedSinceSound += moved;
                if (movedSinceSound > 0.05f && !sfx.isPlaying)
                {
                    sfx.pitch = Random.Range(0.92f, 1.08f);
                    sfx.PlayOneShot(slideClip != null ? slideClip : UiTones.Slide, 0.6f);
                }
            }
            else movedSinceSound = 0f;
        }
    }
}
