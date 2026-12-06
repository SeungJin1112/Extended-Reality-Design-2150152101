using System.Collections;
using UnityEngine;

namespace Backrooms
{
    // 형광등이 가끔 지직거리며 깜빡인다. 발광 판(Renderer)을 껐다 켜고, 그 자리에서 지직거리는 소리를 낸다.
    // (구운 조명은 그대로라 주변 밝기는 유지되고, 등 자체만 깜빡이는 것처럼 보인다)
    public class FlickerFixture : MonoBehaviour
    {
        public Renderer[] targets = new Renderer[0];
        public AudioClip buzz;
        public Vector2 interval = new Vector2(7f, 20f);
        [Range(0f, 1f)] public float volume = 0.45f;

        AudioSource source;

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 0.8f;
            source.maxDistance = 10f;
            source.dopplerLevel = 0f;
        }

        void OnEnable() => StartCoroutine(Loop());

        void OnDisable() => SetOn(true);

        IEnumerator Loop()
        {
            yield return new WaitForSeconds(Random.Range(1f, interval.y));
            while (true)
            {
                if (buzz != null) source.PlayOneShot(buzz, volume);
                int flashes = Random.Range(3, 8);
                for (int i = 0; i < flashes; i++)
                {
                    SetOn(false);
                    yield return new WaitForSeconds(Random.Range(0.03f, 0.12f));
                    SetOn(true);
                    yield return new WaitForSeconds(Random.Range(0.04f, 0.25f));
                }
                yield return new WaitForSeconds(Random.Range(interval.x, interval.y));
            }
        }

        public void SetOn(bool on)
        {
            foreach (var r in targets) if (r != null) r.enabled = on;
        }
    }
}
