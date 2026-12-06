using UnityEngine;

namespace Backrooms
{
    // 특정 사물에서 나는 위치 기반(3D) 소리. 서버 랙 웅웅거림 같은 루프, 또는 무전기 잡음 같은 간헐적 효과음.
    [RequireComponent(typeof(AudioSource))]
    public class AmbientEmitter : MonoBehaviour
    {
        public AudioClip[] clips = new AudioClip[0];
        public bool loop;
        public Vector2 interval = new Vector2(10f, 25f);
        [Range(0f, 1f)] public float volume = 0.5f;
        public float minDistance = 1f;
        public float maxDistance = 12f;

        AudioSource source;
        float next;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.spread = 40f;
        }

        void OnEnable()
        {
            if (clips.Length == 0 || clips[0] == null) return;
            if (loop)
            {
                source.clip = clips[0];
                source.loop = true;
                source.volume = volume;
                source.time = Random.Range(0f, clips[0].length * 0.9f);
                source.Play();
            }
            else next = Time.time + Random.Range(interval.x * 0.3f, interval.y);
        }

        void Update()
        {
            if (loop || clips.Length == 0 || Time.time < next) return;
            next = Time.time + Random.Range(interval.x, interval.y);
            var clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;
            source.pitch = Random.Range(0.94f, 1.06f);
            source.PlayOneShot(clip, volume);
        }
    }
}
