using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Backrooms
{
    // 엘리베이터 호출 패널의 카드 리더기. 카드(Keycard)가 감지 영역(트리거)에 들어오면 엘리베이터를 연다.
    // 카드 없이 패널을 누르면 거절음과 함께 "카드가 필요하다"는 힌트 자막을 한 번 띄운다.
    [RequireComponent(typeof(Collider))]
    public class CardReader : MonoBehaviour, IPlayerInteractable
    {
        public ElevatorController elevator;
        public Renderer led;
        public Material ledIdle, ledGranted, ledDenied;
        public XRSimpleInteractable panel;
        public string hintSpeaker = "";
        [TextArea(2, 3)] public string hint = "출입 카드가 있어야 열리는 것 같다. 이 층 어딘가의 서랍장을 뒤져 보자.";

        AudioSource sfx;
        float deniedUntil, lastDeny = -10f, blink;
        bool hintShown;

        public bool Granted { get; private set; }

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 1f;
            sfx.minDistance = 0.5f;
            sfx.maxDistance = 10f;
            sfx.dopplerLevel = 0f;
            if (panel != null)
            {
                NearOnly.Apply(panel, 0.15f);
                panel.selectEntered.AddListener(OnPanelPressed);
            }
        }

        void OnDestroy()
        {
            if (panel == null) return;
            panel.selectEntered.RemoveListener(OnPanelPressed);
        }

        void OnPanelPressed(SelectEnterEventArgs args) => PressWithoutCard();

        // 카드 몸체가 감지 영역에 실제로 들어와야 승인된다. (손에 들고 대거나, 그냥 올려 놓아도 된다)
        void OnTriggerEnter(Collider other)
        {
            if (Granted) return;
            var card = other.GetComponentInParent<Keycard>();
            if (card == null) return;
            // 다른 구역에서 들고 온 카드는 안 받는다 (그 구역 캐비닛에서 찾은 카드만)
            if (card.HomeZone != transform.root.name) { PressWithoutCard(); return; }
            Grant();
        }

        // 데스크톱: 빈손(또는 카드가 영역에 안 닿은 채)으로 리더기를 건드렸을 때
        public void Interact(DesktopPlayerControls player)
        {
            if (!Granted && !(player.Held is Keycard)) PressWithoutCard();
        }

        public void Grant()
        {
            if (Granted) return;
            Granted = true;
            SetLed(ledGranted);
            sfx.PlayOneShot(UiTones.Granted, 0.8f);
            if (elevator != null) elevator.Unlock();
        }

        void PressWithoutCard()
        {
            if (Granted || Time.time - lastDeny < 1.2f) return;
            lastDeny = Time.time;
            deniedUntil = Time.time + 0.6f;
            SetLed(ledDenied);
            sfx.PlayOneShot(UiTones.Denied, 0.6f);
            if (!hintShown && !string.IsNullOrEmpty(hint))
            {
                hintShown = true;
                NarrationSubtitles.Play(new[] { new NarrationSubtitles.Line { speaker = hintSpeaker, text = hint } });
            }
        }

        void Update()
        {
            if (Granted) return;
            if (Time.time < deniedUntil) return;
            // 대기 중에는 빨간 LED가 천천히 깜빡여 "여기에 대라"는 신호를 준다.
            blink += Time.deltaTime;
            SetLed(Mathf.Repeat(blink, 1.6f) < 0.8f ? ledIdle : ledDenied);
        }

        void SetLed(Material m)
        {
            if (led != null && m != null && led.sharedMaterial != m) led.sharedMaterial = m;
        }
    }
}
