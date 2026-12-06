using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Backrooms
{
    // 서랍 안에 놓인 출입 카드. 집기 전에는 서랍을 따라 움직이고(Kinematic), 한 번 집으면 서랍에서 떨어져 나온다.
    // 카드를 엘리베이터 옆 리더기(CardReader)에 대면 엘리베이터가 열린다.
    [RequireComponent(typeof(Rigidbody))]
    public class Keycard : MonoBehaviour, IPlayerInteractable
    {
        public AudioClip pickupClip;

        XRGrabInteractable grab;
        Rigidbody body;

        public bool Taken { get; private set; }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            // 서랍에 들어 있는 동안은 서랍과 함께 움직여야 하므로 보간을 끈다. (떨어질 때 켠다)
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            grab = GetComponent<XRGrabInteractable>();
            if (grab == null) grab = gameObject.AddComponent<XRGrabInteractable>();
            // 놓았을 때 원래 부모(서랍)로 되돌아가지 않게 한다.
            grab.retainTransformParent = false;
            grab.selectEntered.AddListener(OnGrab);
            grab.selectExited.AddListener(OnRelease);
        }

        void OnDestroy()
        {
            if (grab == null) return;
            grab.selectEntered.RemoveListener(OnGrab);
            grab.selectExited.RemoveListener(OnRelease);
        }

        void OnGrab(SelectEnterEventArgs args) => Detach();

        // XR Grab은 놓을 때 집기 전 상태(Kinematic)로 되돌리므로, 두 물리 프레임 뒤에 다시 떨어지게 만든다.
        void OnRelease(SelectExitEventArgs args)
        {
            if (isActiveAndEnabled) StartCoroutine(MakeDynamic());
        }

        IEnumerator MakeDynamic()
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            if (grab.isSelected || transform.parent != null) yield break;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.isKinematic = false;
            body.useGravity = true;
        }

        // 서랍(구역 루트) 밑에서 빼낸다. 구역이 비활성화돼도 손에 든 카드는 사라지지 않게 씬 루트로 옮긴다.
        void Detach()
        {
            if (Taken) return;
            Taken = true;
            transform.SetParent(null, true);
            if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position, 0.5f);
        }

        // 데스크톱 테스트: E키로 집으면 오른손에 붙여 들고 다닌다.
        public void Interact(DesktopPlayerControls player) => player.Hold(this);

        public void AttachTo(Transform hand, Vector3 localPos, Quaternion localRot)
        {
            Detach();
            body.isKinematic = true;
            grab.enabled = false;
            transform.SetParent(hand, false);
            transform.localPosition = localPos;
            transform.localRotation = localRot;
        }
    }
}
