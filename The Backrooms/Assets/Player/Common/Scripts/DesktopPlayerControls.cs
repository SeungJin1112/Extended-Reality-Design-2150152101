using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Backrooms
{
    [RequireComponent(typeof(XROrigin))]
    public class DesktopPlayerControls : MonoBehaviour
    {
        public float walkSpeed = 1.6f;
        public float sprintSpeed = 3.6f;
        public float mouseSensitivity = 0.12f;
        public float eyeHeight = 1.65f;
        public float interactDistance = 2.4f;

        XROrigin origin;
        CharacterController controller;
        Transform cam;
        float pitch;
        float verticalVelocity;
        bool active;
        Transform leftHand, rightHand;
        // 손(컨트롤러) 위치: 카메라 기준. 화면 아래쪽에 컨트롤러 몸체가 보이는 높이로 둔다.
        public Vector3 leftHandPosition = new Vector3(-0.17f, -0.17f, 0.42f);
        public Vector3 rightHandPosition = new Vector3(0.17f, -0.17f, 0.42f);
        public float jumpHeight = 0.9f;

        void SetupHands()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Left Controller") leftHand = t;
                else if (t.name == "Right Controller") rightHand = t;
            }
            foreach (var hand in new[] { leftHand, rightHand })
            {
                if (hand == null) continue;
                hand.gameObject.SetActive(true);
                foreach (var col in hand.GetComponentsInChildren<Collider>(true))
                    if (controller != null && col != controller) Physics.IgnoreCollision(controller, col, true);
                foreach (var behaviour in hand.GetComponents<MonoBehaviour>())
                    if ((behaviour.GetType().FullName ?? "").Contains("TrackedPoseDriver")) behaviour.enabled = false;
                // 데스크톱에서는 화면 중앙 조준점으로 상호작용하므로, 손에서 나가는 XR 레이 선은 숨긴다. (헷갈림 방지)
                foreach (var behaviour in hand.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    var n = behaviour.GetType().Name ?? "";
                    if (n.Contains("LineVisual") || n.Contains("CurveVisual") || n.Contains("Reticle")) behaviour.enabled = false;
                }
                foreach (var line in hand.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
            }
        }

        void PlaceHands()
        {
            if (leftHand != null) leftHand.SetPositionAndRotation(cam.TransformPoint(leftHandPosition), cam.rotation * Quaternion.Euler(10f, 6f, 0f));
            if (rightHand != null) rightHand.SetPositionAndRotation(cam.TransformPoint(rightHandPosition), cam.rotation * Quaternion.Euler(10f, -6f, 0f));
        }

        void LateUpdate()
        {
            if (active) PlaceHands();
        }

        void Start()
        {
            origin = GetComponent<XROrigin>();
            controller = GetComponent<CharacterController>();
            cam = origin.Camera != null ? origin.Camera.transform : null;
            active = !XRDeviceActive() && cam != null && controller != null;
            if (!active) { enabled = false; return; }

            foreach (var behaviour in GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == this) continue;
                var type = behaviour.GetType().FullName ?? "";
                if (type.Contains("TrackedPoseDriver") && behaviour.transform == cam) behaviour.enabled = false;
                if (type.Contains("Locomotion") || type.Contains("MoveProvider") || type.Contains("TurnProvider") || type.Contains("InputModalityManager")) behaviour.enabled = false;
            }
            if (origin.CameraFloorOffsetObject != null)
                origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
            cam.localPosition = new Vector3(0, eyeHeight, 0);
            cam.localRotation = Quaternion.identity;
            SetupHands();
            foreach (var col in GetComponentsInChildren<Collider>(true))
                if (col != controller) Physics.IgnoreCollision(controller, col, true);
            controller.height = eyeHeight + 0.1f;
            controller.radius = 0.25f;
            controller.stepOffset = 0.25f;
            controller.center = new Vector3(0, controller.height / 2 + controller.skinWidth, 0);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        static bool XRDeviceActive()
        {
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetInstances(displays);
            foreach (var d in displays)
                if (d.running) return true;
            return false;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;

            if (keyboard.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (mouse.leftButton.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                var delta = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(0f, delta.x, 0f, Space.World);
                pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
                cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            var input = Vector2.zero;
            if (keyboard.wKey.isPressed) input.y += 1;
            if (keyboard.sKey.isPressed) input.y -= 1;
            if (keyboard.dKey.isPressed) input.x += 1;
            if (keyboard.aKey.isPressed) input.x -= 1;
            float speed = keyboard.leftShiftKey.isPressed ? sprintSpeed : walkSpeed;
            var move = (transform.forward * input.y + transform.right * input.x).normalized * speed;
            if (controller.isGrounded)
                verticalVelocity = keyboard.spaceKey.wasPressedThisFrame ? Mathf.Sqrt(2f * -Physics.gravity.y * jumpHeight) : -1f;
            else
                verticalVelocity += Physics.gravity.y * Time.deltaTime;
            move.y = verticalVelocity;
            controller.Move(move * Time.deltaTime);

            target = FindTarget();
            if (keyboard.eKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                if (target is DoorController door) door.Toggle();
                else if (target is IPlayerInteractable interactable) interactable.Interact(this);
                target = null; // 누른 직후 상태가 바뀌므로(서랍 열림 등) 다음 프레임에 다시 찾는다.
            }
        }

        // ---------- 조준 ----------

        Component target;

        // 화면 중앙에서 약간 굵은 광선(반경 6cm)을 쏴서 상호작용 대상을 고른다.
        // 가려진 대상은 제외하고, 카드 · 버튼처럼 작은 것을 서랍 · 문보다 먼저 고른다.
        Component FindTarget()
        {
            var ray = new Ray(cam.position, cam.forward);
            float blocked = interactDistance;
            if (Physics.Raycast(ray, out var first, interactDistance, ~0, QueryTriggerInteraction.Ignore) && !first.collider.transform.IsChildOf(transform))
                blocked = first.distance;

            Component best = null;
            int bestPriority = -1;
            float bestDist = float.MaxValue;
            foreach (var h in Physics.SphereCastAll(ray, 0.06f, interactDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance <= 0f || h.distance > blocked + 0.25f) continue;
                Component c = h.collider.GetComponentInParent<DoorController>();
                if (c == null) c = h.collider.GetComponentInParent<IPlayerInteractable>() as Component;
                if (c == null || (c is Keycard k && k.transform.IsChildOf(transform))) continue;
                int priority = c is Keycard ? 3 : c is ElevatorButton || c is CardReader ? 2 : 1;
                if (priority > bestPriority || (priority == bestPriority && h.distance < bestDist))
                {
                    best = c; bestPriority = priority; bestDist = h.distance;
                }
            }
            return best;
        }

        static string Describe(Component c) => c switch
        {
            Keycard _ => "카드 집기",
            DrawerController d => d.IsOpen ? "서랍 닫기" : "서랍 열기",
            CardReader _ => "카드 대기",
            ElevatorButton b => $"{b.floorLabel} 버튼 누르기",
            DoorController d => d.IsOpen ? "문 닫기" : "문 열기",
            _ => "상호작용",
        };

        GUIStyle hintStyle;

        // 데스크톱 테스트용 안내 문구: 상호작용 대상을 가리키면 화면 중앙 아래에 표시 (VR에서는 이 컴포넌트가 꺼져 있다)
        void OnGUI()
        {
            if (!active || cam == null || target == null) return;
            if (hintStyle == null)
                hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = Mathf.Max(14, Screen.height / 40), fontStyle = FontStyle.Bold };
            var prev = GUI.color;
            var text = $"[E] {Describe(target)}";
            var rect = new Rect(Screen.width / 2f - 200, Screen.height / 2f + 14, 400, 40);
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, hintStyle);
            GUI.color = Color.white;
            GUI.Label(rect, text, hintStyle);
            GUI.color = prev;
        }

        // 데스크톱 테스트에서 손에 든 물건 (카드키). VR에서는 XR Grab으로 직접 든다.
        public Component Held { get; private set; }

        public void Hold(Keycard card)
        {
            if (card == null) return;
            var hand = rightHand != null ? rightHand : cam;
            card.AttachTo(hand, new Vector3(0f, 0.02f, 0.06f), Quaternion.Euler(10f, 0f, 0f));
            Held = card;
        }
    }
}
