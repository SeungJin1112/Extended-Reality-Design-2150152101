using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Backrooms
{
    // 서랍 안에 놓인 출입 카드. 집기 전에는 서랍을 따라 움직이고(Kinematic), 한 번 집으면 서랍에서 떨어져 나온다.
    // 손에 든 채 엘리베이터 옆 리더기(CardReader)의 감지 영역에 직접 가져다 대야 엘리베이터가 열린다.
    // 테두리(outline)가 은은하게 깜빡여 "주울 수 있는 아이템"임을 알린다.
    [RequireComponent(typeof(Rigidbody))]
    public class Keycard : MonoBehaviour, IPlayerInteractable
    {
        public AudioClip pickupClip;
        public Renderer outline;
        public Light glow;
        public Color outlineColor = new Color(0.25f, 1f, 0.85f);
        public float pulseSpeed = 2.2f;

        XRGrabInteractable grab;
        Rigidbody body;
        MaterialPropertyBlock block;
        float glowIntensity;
        DrawerController drawer;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public bool Taken { get; private set; }
        public bool InHand { get; private set; }
        // 이 카드가 놓여 있던 구역 (구역 씬 루트 이름). 리더기는 자기 구역 카드만 받는다.
        public string HomeZone { get; private set; }

        void Awake()
        {
            HomeZone = transform.root.name;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            // 서랍에 들어 있는 동안은 서랍과 함께 움직여야 하므로 보간을 끈다. (떨어질 때 켠다)
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            grab = GetComponent<XRGrabInteractable>();
            if (grab == null) grab = gameObject.AddComponent<XRGrabInteractable>();
            // 손이 카드에 닿을 만큼 가까워야 잡힌다. 멀리서 레이로 끌어오기 금지.
            NearOnly.Apply(grab, 0.18f);
            // 놓았을 때 원래 부모(서랍)로 되돌아가지 않게 한다.
            grab.retainTransformParent = false;
            grab.selectEntered.AddListener(OnGrab);
            grab.selectExited.AddListener(OnRelease);
            block = new MaterialPropertyBlock();
            if (glow != null) glowIntensity = glow.intensity;
        }

        void OnDestroy()
        {
            if (grab == null) return;
            grab.selectEntered.RemoveListener(OnGrab);
            grab.selectExited.RemoveListener(OnRelease);
        }

        void Update()
        {
            // 테두리 맥동: 손에 들면 약하게, 바닥 · 서랍에 있으면 밝게.
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
            float k = InHand ? 0.45f + 0.15f * wave : 0.6f + 0.6f * wave;
            if (outline != null)
            {
                if (block == null) block = new MaterialPropertyBlock();
                outline.GetPropertyBlock(block);
                block.SetColor(BaseColor, outlineColor * k);
                outline.SetPropertyBlock(block);
            }
            if (glow != null)
            {
                // 닫힌 서랍 안에서는 빛이 틈으로 새어 나와 진짜 캐비닛이 들키므로, 서랍이 열렸을 때만 켠다.
                if (drawer == null && !Taken) drawer = GetComponentInParent<DrawerController>();
                glow.enabled = Taken || drawer == null || drawer.Openness > 0.6f;
                glow.intensity = glowIntensity * (InHand ? 0.3f : 0.5f + 0.5f * wave);
            }
        }

        void OnGrab(SelectEnterEventArgs args)
        {
            Detach();
            InHand = true;
        }

        // XR Grab은 놓을 때 집기 전 상태(Kinematic)로 되돌리므로, 두 물리 프레임 뒤에 다시 떨어지게 만든다.
        void OnRelease(SelectExitEventArgs args)
        {
            InHand = false;
            if (isActiveAndEnabled) StartCoroutine(MakeDynamic(Vector3.zero));
        }

        IEnumerator MakeDynamic(Vector3 velocity)
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            if (grab.isSelected || transform.parent != null) yield break;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.isKinematic = false;
            body.useGravity = true;
            if (velocity != Vector3.zero) body.velocity = velocity;
        }

        // 서랍(구역 루트) 밑에서 빼낸다. 구역이 비활성화돼도 손에 든 카드는 사라지지 않게 씬 루트로 옮긴다.
        void Detach()
        {
            if (Taken) return;
            Taken = true;
            transform.SetParent(null, true);
            if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position, 0.5f);
        }

        // 데스크톱 테스트: 손을 뻗어 카드에 닿으면 오른손으로 집는다.
        public void Interact(DesktopPlayerControls player) => player.Hold(this);

        public void AttachTo(Transform hand, Vector3 localPos, Quaternion localRot)
        {
            Detach();
            StopAllCoroutines();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            grab.enabled = false;
            transform.SetParent(hand, false);
            transform.localPosition = localPos;
            transform.localRotation = localRot;
            InHand = true;
        }

        // 데스크톱: 손에서 놓는다 (떨어뜨리기 · 던지기)
        public void Drop(Vector3 velocity)
        {
            transform.SetParent(null, true);
            grab.enabled = true;
            InHand = false;
            if (isActiveAndEnabled) StartCoroutine(MakeDynamic(velocity));
        }
    }
}
