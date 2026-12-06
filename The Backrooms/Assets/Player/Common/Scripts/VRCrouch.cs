using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

namespace Backrooms
{
    // VR 웅크리기: 실제로 무릎을 꿇으면 헤드 트래킹으로 그대로 낮아진다.
    // 앉아서 하거나 무릎을 꿇기 힘들 때를 위해 오른손 B 버튼으로 시점(과 양손)을 crouchDrop만큼 내리는 토글을 둔다.
    [RequireComponent(typeof(XROrigin))]
    public class VRCrouch : MonoBehaviour
    {
        public float crouchDrop = 0.7f;
        public float speed = 2.5f;

        XROrigin origin;
        Transform offset;
        float current, baseY;
        bool crouched, wasPressed, hasBase;
        readonly List<InputDevice> devices = new List<InputDevice>();

        public bool Crouched => crouched;

        void Start()
        {
            origin = GetComponent<XROrigin>();
            offset = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : null;
        }

        void Update()
        {
            if (offset == null) return;
            devices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller, devices);
            bool pressed = false;
            foreach (var d in devices)
                if (d.TryGetFeatureValue(CommonUsages.secondaryButton, out var b) && b) pressed = true;
            if (pressed && !wasPressed) crouched = !crouched;
            wasPressed = pressed;
            if (devices.Count == 0 && !crouched && Mathf.Approximately(current, 0f)) return; // 헤드셋이 없으면 (데스크톱) 아무것도 안 함

            // XR Origin이 바닥 기준 높이를 다시 잡을 수 있으므로, 내리지 않은 상태의 높이를 기준으로 기억한다.
            if (!hasBase || Mathf.Approximately(current, 0f)) { baseY = offset.localPosition.y; hasBase = true; }
            current = Mathf.MoveTowards(current, crouched ? crouchDrop : 0f, speed * Time.deltaTime);
            var p = offset.localPosition;
            p.y = baseY - current;
            offset.localPosition = p;
        }
    }
}
