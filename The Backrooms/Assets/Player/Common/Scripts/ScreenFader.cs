using System.Collections;
using UnityEngine;

namespace Backrooms
{
    // 시야 바로 앞(카메라 자식)에 검은 판을 두고 투명도로 화면을 어둡게 한다. VR에서도 그대로 보인다.
    // 어두워지는 만큼 전체 소리도 함께 줄인다.
    public class ScreenFader : MonoBehaviour
    {
        static ScreenFader instance;

        public Material fadeMaterial;
        public float distance = 0.12f;
        [Range(0f, 1f)] public float audioDuck = 0.85f;

        Renderer quad;
        Material runtimeMat;
        float alpha;
        Coroutine running;

        public static ScreenFader Instance
        {
            get
            {
                if (instance == null) instance = FindObjectOfType<ScreenFader>();
                return instance;
            }
        }

        public float Alpha => alpha;

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(this); return; }
            instance = this;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            AudioListener.volume = 1f;
        }

        bool EnsureQuad()
        {
            if (quad != null) return true;
            var cam = Camera.main;
            if (cam == null || fadeMaterial == null) return false;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "ScreenFade";
            go.layer = 5; // UI 레이어: 엔딩에서 카메라가 UI만 그릴 때도 페이드가 보이게
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(distance, cam.nearClipPlane + 0.02f));
            go.transform.localScale = new Vector3(2f, 2f, 1f);
            quad = go.GetComponent<Renderer>();
            quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.receiveShadows = false;
            runtimeMat = new Material(fadeMaterial) { renderQueue = 4000 };
            quad.sharedMaterial = runtimeMat;
            return true;
        }

        public void SetAlpha(float a)
        {
            alpha = Mathf.Clamp01(a);
            AudioListener.volume = 1f - alpha * audioDuck;
            if (!EnsureQuad()) return;
            quad.enabled = alpha > 0.001f;
            var c = runtimeMat.GetColor("_BaseColor");
            c.a = alpha;
            runtimeMat.SetColor("_BaseColor", c);
        }

        public IEnumerator FadeOut(float seconds) => Fade(1f, seconds);
        public IEnumerator FadeIn(float seconds) => Fade(0f, seconds);

        // 다른 오브젝트가 비활성화돼도 끝까지 진행되도록 페이더 자신이 코루틴을 돌린다.
        public void FadeTo(float target, float seconds)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Fade(target, seconds));
        }

        IEnumerator Fade(float target, float seconds)
        {
            float from = alpha;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            SetAlpha(target);
        }
    }
}
