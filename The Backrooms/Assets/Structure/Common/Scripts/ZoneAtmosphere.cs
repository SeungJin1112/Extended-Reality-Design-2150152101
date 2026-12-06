using UnityEngine;

namespace Backrooms
{
    public class ZoneAtmosphere : MonoBehaviour
    {
        public bool applyOnStart;
        public Color fogColor = new Color(0.45f, 0.41f, 0.26f);
        public float fogStart = 8f;
        public float fogEnd = 45f;
        public Color backgroundColor = new Color(0.45f, 0.41f, 0.26f);
        public float farClip = 80f;
        public Material skybox; // 하늘이 뚫린 구역(놀이공원)의 밤하늘. 없으면 단색 배경

        void Start()
        {
            if (applyOnStart)
                Apply();
        }

        public void Apply()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            ApplyTo(Camera.main);
        }

        public void ApplyTo(Camera cam)
        {
            if (cam == null) return;
            if (skybox != null)
            {
                RenderSettings.skybox = skybox;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            else cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
            cam.farClipPlane = farClip;
        }
    }
}
