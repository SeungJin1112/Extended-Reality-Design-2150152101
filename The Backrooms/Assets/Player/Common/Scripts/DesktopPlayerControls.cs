using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Backrooms
{
    // 헤드셋 없이 에디터에서 테스트할 때 쓰는 키보드 · 마우스 조작. (헤드셋이 연결되면 스스로 꺼진다)
    //   WASD 이동, Shift 달리기, Space 점프, 마우스 시점
    //   좌클릭(또는 E): 손 뻗기. 팔 길이(눈에서 약 1.3m) 안에 있는 것만 닿는다. → 직접 걸어가서 손을 뻗어야 한다.
    //     - 카드: 손을 뻗어 집는다.  - 서랍 손잡이 · 문: 누른 채로 뒤로 물러나거나 고개를 돌려 당긴다.
    //     - 버튼 · 리더기: 손끝으로 누른다.  - 카드를 든 채 리더기에 손을 뻗으면 카드가 리더기에 닿는다.
    //   G: 들고 있는 카드를 내려놓기 (앞으로 살짝 던진다)
    //   C 또는 왼쪽 Ctrl (누르는 동안): 웅크리기 → 맨 아래 서랍처럼 낮은 곳에 손이 닿는다. (VR에서는 실제로 무릎을 꿇거나 B 버튼)
    [RequireComponent(typeof(XROrigin))]
    public class DesktopPlayerControls : MonoBehaviour
    {
        public float walkSpeed = 1.6f;
        public float sprintSpeed = 3.6f;
        public float mouseSensitivity = 0.12f;
        public float eyeHeight = 1.65f;
        public float interactDistance = 2.4f;
        public float armReach = 1.3f; // 눈에서 손끝까지 (허리를 숙여 뻗는 거리 포함)
        public float jumpHeight = 0.9f;
        public float crouchEyeHeight = 0.95f;
        // 손(컨트롤러) 위치: 카메라 기준. 화면 아래쪽에 컨트롤러 몸체가 보이는 높이로 둔다.
        public Vector3 leftHandPosition = new Vector3(-0.17f, -0.17f, 0.42f);
        public Vector3 rightHandPosition = new Vector3(0.17f, -0.17f, 0.42f);

        XROrigin origin;
        CharacterController controller;
        Transform cam;
        float pitch;
        float verticalVelocity;
        bool active;
        Transform leftHand, rightHand;
        float currentEye;
        public bool Crouching { get; private set; }

        // 손 뻗기 상태
        Transform grabPoint;            // 잡는 동안 카메라를 따라 움직이는 가상 손 (서랍 · 문이 이 위치를 따라온다)
        Vector3 grabLocal;              // 잡은 순간 grabPoint의 카메라 기준 위치
        IHandGrabbable grabbing;
        Transform grabbedObject;
        Vector3 grabbedObjectLocal;     // 손이 그려질 위치 (잡은 물체 기준)
        Vector3 reachPoint;
        Component reachTouch;
        bool reaching, touched;
        float reachT;

        // 테스트(FlowTestRunner)에서 마우스 대신 누르는 입력
        bool simDown, simHeld, simCrouch;

        public void SimulateCrouch(bool on) => simCrouch = on;

        public Component Held { get; private set; }
        public bool IsGrabbing => grabbing != null;
        public bool ReachArrived => reaching && reachT >= 0.98f;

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
                // 컨트롤러에서 나가는 XR 레이 선은 그대로 보여 준다. (어디를 가리키는지 보이게)
            }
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
                if (type.Contains("Locomotion") || type.Contains("MoveProvider") || type.Contains("TurnProvider") || type.Contains("InputModalityManager")
                    || type.Contains("JumpProvider") || type.Contains("GravityProvider")) behaviour.enabled = false;
            }
            if (origin.CameraFloorOffsetObject != null)
                origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
            cam.localRotation = Quaternion.identity;
            SetupHands();
            foreach (var col in GetComponentsInChildren<Collider>(true))
                if (col != controller) Physics.IgnoreCollision(controller, col, true);
            controller.radius = 0.25f;
            controller.stepOffset = 0.25f;
            SetEyeHeight(eyeHeight);
            grabPoint = new GameObject("DesktopGrabPoint").transform;
            grabPoint.SetParent(transform, false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void SetEyeHeight(float eye)
        {
            if (Mathf.Approximately(eye, currentEye)) return;
            currentEye = eye;
            cam.localPosition = new Vector3(0, eye, 0);
            controller.height = eye + 0.1f;
            controller.center = new Vector3(0, controller.height / 2 + controller.skinWidth, 0);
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
            bool hasInput = keyboard != null && mouse != null;

            bool pressDown = simDown, pressHeld = simHeld;
            simDown = false;
            if (hasInput)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
                bool clicked = mouse.leftButton.wasPressedThisFrame;
                if (clicked && Cursor.lockState != CursorLockMode.Locked)
                {
                    // 커서가 풀려 있을 때의 첫 클릭은 시점 고정만 한다.
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    clicked = false;
                }
                pressDown |= clicked || keyboard.eKey.wasPressedThisFrame;
                pressHeld |= (mouse.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked) || keyboard.eKey.isPressed;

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
                // 웅크리기: 누르는 동안 눈높이를 낮춘다. 머리 위가 막혀 있으면 일어서지 않는다.
                bool wantCrouch = keyboard.cKey.isPressed || keyboard.leftCtrlKey.isPressed || simCrouch;
                if (!wantCrouch && Crouching && Physics.SphereCast(transform.position + Vector3.up * (currentEye - 0.1f), 0.2f, Vector3.up, out _, eyeHeight - currentEye + 0.1f, ~0, QueryTriggerInteraction.Ignore))
                    wantCrouch = true;
                Crouching = wantCrouch;
                SetEyeHeight(Mathf.MoveTowards(currentEye, Crouching ? crouchEyeHeight : eyeHeight, Time.deltaTime * 3f));

                float speed = Crouching ? walkSpeed * 0.5f : keyboard.leftShiftKey.isPressed ? sprintSpeed : walkSpeed;
                var move = (transform.forward * input.y + transform.right * input.x).normalized * speed;
                if (controller.isGrounded)
                    verticalVelocity = keyboard.spaceKey.wasPressedThisFrame ? Mathf.Sqrt(2f * -Physics.gravity.y * jumpHeight) : -1f;
                else
                    verticalVelocity += Physics.gravity.y * Time.deltaTime;
                move.y = verticalVelocity;
                controller.Move(move * Time.deltaTime);

                if (keyboard.gKey.wasPressedThisFrame) Drop();
            }

            UpdateHand(pressDown, pressHeld);
        }

        // ---------- 손 뻗기 ----------

        Component target;
        Vector3 targetPoint;
        float targetDistance;

        bool InReach => target != null && targetDistance <= armReach;

        void UpdateHand(bool pressDown, bool pressHeld)
        {
            if (grabbing == null && !reaching) FindTarget();

            if (pressDown && grabbing == null && !reaching)
            {
                if (InReach && target is IHandGrabbable g)
                {
                    grabbing = g;
                    grabbedObject = target.transform;
                    grabbedObjectLocal = grabbedObject.InverseTransformPoint(targetPoint);
                    grabLocal = cam.InverseTransformPoint(targetPoint);
                    grabPoint.position = targetPoint;
                    g.BeginHandGrab(grabPoint);
                }
                else if (InReach)
                    StartReach(targetPoint, target);
                else if (Held != null)
                {
                    // 카드를 든 채 앞으로 내민다 (리더기 감지 영역에 카드를 넣을 때)
                    bool hit = Physics.Raycast(cam.position, cam.forward, out var h, armReach, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(transform);
                    StartReach(hit ? h.point : cam.position + cam.forward * armReach, null);
                }
            }

            if (grabbing != null)
            {
                grabPoint.position = cam.TransformPoint(grabLocal);
                if (!pressHeld) EndGrab();
            }

            if (reaching)
            {
                reachT = Mathf.MoveTowards(reachT, 1f, Time.deltaTime * 5f);
                if (reachT >= 0.98f && !touched)
                {
                    touched = true;
                    if (reachTouch is IPlayerInteractable i && reachTouch != null) i.Interact(this);
                }
                // 누르고 있는 동안은 뻗은 채로 둔다. (카드를 리더기에 대고 있기)
                if (touched && !pressHeld) reaching = false;
            }
            else reachT = Mathf.MoveTowards(reachT, 0f, Time.deltaTime * 6f);
        }

        void StartReach(Vector3 point, Component touch)
        {
            reaching = true;
            touched = false;
            reachPoint = point;
            reachTouch = touch;
        }

        void EndGrab()
        {
            grabbing?.EndHandGrab(grabPoint);
            grabbing = null;
            grabbedObject = null;
        }

        void LateUpdate()
        {
            if (!active) return;
            if (leftHand != null) leftHand.SetPositionAndRotation(cam.TransformPoint(leftHandPosition), cam.rotation * Quaternion.Euler(10f, 6f, 0f));
            if (rightHand == null) return;
            var restPos = cam.TransformPoint(rightHandPosition);
            var restRot = cam.rotation * Quaternion.Euler(10f, -6f, 0f);
            if (grabbing != null && grabbedObject != null)
            {
                rightHand.SetPositionAndRotation(grabbedObject.TransformPoint(grabbedObjectLocal) - cam.forward * 0.04f, restRot);
                return;
            }
            if (reachT <= 0f) { rightHand.SetPositionAndRotation(restPos, restRot); return; }
            // 카드를 들고 있으면 카드 앞면(손에서 6cm 앞)이 목표 지점에 닿도록 손을 조금 덜 뻗는다.
            var goal = reachPoint - cam.forward * (Held != null ? 0.07f : 0.03f);
            var smooth = Mathf.SmoothStep(0f, 1f, reachT);
            rightHand.SetPositionAndRotation(Vector3.Lerp(restPos, goal, smooth), Quaternion.Slerp(restRot, cam.rotation, smooth));
        }

        // 화면 중앙에서 약간 굵은 광선(반경 6cm)을 쏴서 손 뻗을 대상을 고른다.
        // 가려진 대상은 제외하고, 카드 · 버튼처럼 작은 것을 서랍 · 문보다 먼저 고른다.
        void FindTarget()
        {
            target = null;
            var ray = new Ray(cam.position, cam.forward);
            float blocked = interactDistance;
            if (Physics.Raycast(ray, out var first, interactDistance, ~0, QueryTriggerInteraction.Ignore) && !first.collider.transform.IsChildOf(transform))
                blocked = first.distance;

            int bestPriority = -1;
            float bestDist = float.MaxValue;
            foreach (var h in Physics.SphereCastAll(ray, 0.06f, interactDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance <= 0f || h.distance > blocked + 0.25f) continue;
                Component c = h.collider.GetComponentInParent<Keycard>();
                if (c == null) c = h.collider.GetComponentInParent<IPlayerInteractable>() as Component;
                if (c == null) c = h.collider.GetComponentInParent<IHandGrabbable>() as Component;
                if (c == null || (c is Keycard k && k.transform.IsChildOf(transform))) continue;
                int priority = c is Keycard ? 3 : c is ElevatorButton || c is CardReader ? 2 : 1;
                // 같은 우선순위끼리는 화면 중앙(광선)에 가장 가까운 것 (촘촘한 층 버튼에서 옆 버튼이 잡히지 않게)
                var center = h.collider.bounds.center;
                float off = Vector3.Cross(ray.direction, center - ray.origin).magnitude;
                float score = priority >= 2 ? off : h.distance;
                if (priority > bestPriority || (priority == bestPriority && score < bestDist))
                {
                    target = c; bestPriority = priority; bestDist = score;
                    // 실제 손이 닿는 지점: 콜라이더 표면에서 광선에 가장 가까운 점
                    targetPoint = h.point != Vector3.zero ? h.point : h.collider.ClosestPoint(cam.position + cam.forward * h.distance);
                }
            }
            targetDistance = target != null ? Vector3.Distance(cam.position, targetPoint) : float.MaxValue;
        }

        static string Describe(Component c, bool holdingCard) => c switch
        {
            Keycard _ => "카드 집기",
            DrawerController d => d.IsOpen ? "손잡이 잡기 (누른 채 밀어 닫기)" : "손잡이 잡기 (누른 채 뒤로 당기기)",
            CardReader _ => holdingCard ? "카드 대기" : "리더기 만지기",
            ElevatorButton b => $"{b.floorLabel} 버튼 누르기",
            DoorController d => "문 잡기 (누른 채 밀거나 당기기)",
            _ => "만지기",
        };

        GUIStyle hintStyle, smallStyle;

        // 데스크톱 테스트용 안내 문구 (VR에서는 이 컴포넌트가 꺼져 있다)
        void OnGUI()
        {
            if (!active || cam == null) return;
            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = Mathf.Max(14, Screen.height / 40), fontStyle = FontStyle.Bold };
                smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontSize = Mathf.Max(12, Screen.height / 55) };
            }
            string text = null;
            float alpha = 1f;
            if (grabbing == null && !reaching && target != null)
            {
                if (InReach) text = $"[좌클릭] {Describe(target, Held != null)}";
                else if (!Crouching && targetPoint.y < transform.position.y + 0.6f && targetDistance < armReach + 0.8f) { text = "[C] 웅크려서 손을 뻗자"; alpha = 0.75f; }
                else { text = "가까이 다가가서 손을 뻗자"; alpha = 0.55f; }
            }
            if (text != null) Label(new Rect(Screen.width / 2f - 260, Screen.height / 2f + 14, 520, 40), text, hintStyle, alpha);
            if (Held != null) Label(new Rect(Screen.width - 420, Screen.height - 50, 400, 36), "카드를 들고 있음  ·  [좌클릭] 앞으로 내밀기  [G] 내려놓기", smallStyle, 0.8f);
        }

        static void Label(Rect rect, string text, GUIStyle style, float alpha)
        {
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f * alpha);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, style);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(rect, text, style);
            GUI.color = prev;
        }

        // ---------- 손에 든 물건 ----------

        public void Hold(Keycard card)
        {
            if (card == null) return;
            var hand = rightHand != null ? rightHand : cam;
            card.AttachTo(hand, new Vector3(0f, 0.02f, 0.06f), Quaternion.Euler(10f, 0f, 0f));
            foreach (var col in card.GetComponentsInChildren<Collider>(true))
                if (controller != null) Physics.IgnoreCollision(controller, col, true);
            Held = card;
        }

        public void Drop()
        {
            if (!(Held is Keycard card) || card == null) { Held = null; return; }
            Held = null;
            card.Drop(cam.forward * 1.2f + Vector3.up * 0.5f + controller.velocity);
            // 떨어진 카드에 다시 부딪힐 수 있게 충돌 무시를 해제한다.
            foreach (var col in card.GetComponentsInChildren<Collider>(true))
                if (controller != null) Physics.IgnoreCollision(controller, col, false);
        }

        // ---------- 테스트용 ----------

        // world 지점을 바라보도록 몸(좌우)과 고개(위아래)를 돌린다.
        public void LookAt(Vector3 world)
        {
            var d = world - cam.position;
            var flat = new Vector3(d.x, 0f, d.z);
            if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);
            pitch = Mathf.Clamp(-Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg, -85f, 85f);
            cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        // 좌클릭 누르기(down=true) · 떼기(down=false)를 흉내 낸다.
        public void SimulatePress(bool down)
        {
            if (down && !simHeld) simDown = true;
            simHeld = down;
        }

        public Component AimedTarget => target;
        public bool AimedInReach => InReach;
    }
}
