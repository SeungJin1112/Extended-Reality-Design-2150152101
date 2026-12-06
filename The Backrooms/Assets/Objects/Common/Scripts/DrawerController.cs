using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Backrooms
{
    // 손잡이를 잡고 당기면 손을 따라 빠져나오는 서랍. (캐비닛 기준 로컬 +Z 방향으로 열림)
    // 트리거(Activate)나 데스크톱 E키로는 한 번에 열고 닫는다.
    public class DrawerController : MonoBehaviour, IPlayerInteractable
    {
        public Transform handle;
        public float travel = 0.4f;
        public float speed = 1.6f;
        public AudioClip slideClip;

        XRSimpleInteractable interactable;
        IXRSelectInteractor holder;
        AudioSource sfx;
        Vector3 closedLocal;
        float offset, target, grabOffset, movedSinceSound;

        public bool IsOpen => offset > travel * 0.5f;
        public float Openness => travel > 0f ? offset / travel : 0f;

        void Awake()
        {
            closedLocal = transform.localPosition;
            if (handle == null) handle = transform.Find("Handle");
            if (handle == null) { enabled = false; return; }
            interactable = handle.GetComponent<XRSimpleInteractable>();
            if (interactable == null) interactable = handle.gameObject.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(OnGrab);
            interactable.selectExited.AddListener(OnRelease);
            interactable.activated.AddListener(OnActivate);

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
            interactable.activated.RemoveListener(OnActivate);
        }

        // 캐비닛 기준으로 world 위치가 서랍 축(+Z)에서 얼마나 앞에 있는지
        float AxisValue(Vector3 world)
        {
            var parent = transform.parent;
            var local = parent != null ? parent.InverseTransformPoint(world) : world;
            return local.z - closedLocal.z;
        }

        void OnGrab(SelectEnterEventArgs args)
        {
            holder = args.interactorObject;
            grabOffset = AxisValue(holder.GetAttachTransform(interactable).position) - offset;
        }

        void OnRelease(SelectExitEventArgs args)
        {
            if (args.interactorObject == holder) holder = null;
        }

        void OnActivate(ActivateEventArgs args) => Toggle();

        public void Interact(DesktopPlayerControls player) => Toggle();

        public void Toggle()
        {
            if (target > travel * 0.5f) Close();
            else Open();
        }

        public void Open() => target = travel;
        public void Close() => target = 0f;

        void Update()
        {
            if (holder != null)
                target = Mathf.Clamp(AxisValue(holder.GetAttachTransform(interactable).position) - grabOffset, 0f, travel);

            float before = offset;
            offset = Mathf.MoveTowards(offset, target, speed * Time.deltaTime);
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
