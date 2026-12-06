using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Backrooms
{
    // 엘리베이터 안 층 버튼. 손끝을 버튼에 대거나(근접), 레이로 선택 · 트리거하면 눌린다.
    // lamp: 불이 들어오는 판. lampOff가 비어 있으면 재질을 바꾸는 대신 판을 켜고 끈다. (QA Elevator 버튼 발광 판)
    public class ElevatorButton : MonoBehaviour, IPlayerInteractable
    {
        public ElevatorController elevator;
        public string floorLabel;
        public bool isTarget;
        public Renderer lamp;
        public Material lampOff, lampOn;
        public float touchRadius = 0.045f;
        public float pressDepth = 0.006f;
        public AudioClip pressClip;

        XRSimpleInteractable interactable;
        Vector3 rest;
        float pressedAt = -10f;
        bool lit, touching;

        void Awake()
        {
            rest = transform.localPosition;
            interactable = GetComponent<XRSimpleInteractable>();
            if (interactable == null) interactable = gameObject.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(OnSelect);
            interactable.activated.AddListener(OnActivate);
            SetLit(isTarget);
        }

        void OnDestroy()
        {
            if (interactable == null) return;
            interactable.selectEntered.RemoveListener(OnSelect);
            interactable.activated.RemoveListener(OnActivate);
        }

        void OnSelect(SelectEnterEventArgs args) => Press();
        void OnActivate(ActivateEventArgs args) => Press();
        public void Interact(DesktopPlayerControls player) => Press();

        public void SetLit(bool on)
        {
            lit = on;
            ShowLamp(on);
        }

        void ShowLamp(bool on)
        {
            if (lamp == null) return;
            if (lampOff == null) lamp.enabled = on;
            else lamp.sharedMaterial = on ? lampOn : lampOff;
        }

        public void Press()
        {
            if (Time.time - pressedAt < 0.6f) return;
            pressedAt = Time.time;
            AudioSource.PlayClipAtPoint(pressClip != null ? pressClip : UiTones.Click, transform.position, 0.6f);
            if (elevator != null) elevator.OnButton(this);
        }

        void Update()
        {
            // 손을 한 번 떼었다가 다시 대야 또 눌린다. (손을 대고 있는 동안 연속으로 눌리지 않게)
            if (!touching && XRHands.AnyWithin(transform.position, touchRadius)) { touching = true; Press(); }
            else if (touching && !XRHands.AnyWithin(transform.position, touchRadius * 1.6f)) touching = false;
            // 눌린 직후 0.25초 동안 버튼이 살짝 들어가 있는다.
            bool down = Time.time - pressedAt < 0.25f;
            transform.localPosition = rest + (down ? Vector3.forward * pressDepth : Vector3.zero);
            if (!lit) ShowLamp(down);
        }
    }
}
