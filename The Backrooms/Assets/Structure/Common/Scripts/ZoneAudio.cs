using System;
using UnityEngine;

namespace Backrooms
{
    // 구역 전체에 깔리는 소리. 구역 루트에 붙는다.
    // - music: 2D 루프 레이어 (BGM + 앰비언스). 구역이 켜질 때 서서히 커진다.
    // - distant: 플레이어 주변 7~14m 아무 곳에서 가끔 들리는 3D 효과음 (노크, 먼 발소리, 물방울 등)
    // - footsteps: 이 구역 바닥의 발소리 (PlayerFootsteps가 읽어 간다)
    public class ZoneAudio : MonoBehaviour
    {
        [Serializable]
        public class Layer
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.3f;
        }

        public Layer[] music = new Layer[0];
        public float fadeIn = 4f;

        [Header("Distant one-shots")]
        public AudioClip[] distantClips = new AudioClip[0];
        public Vector2 distantInterval = new Vector2(14f, 32f);
        public Vector2 distantRange = new Vector2(7f, 14f);
        [Range(0f, 1f)] public float distantVolume = 0.5f;

        [Header("Footsteps")]
        public AudioClip footsteps;
        [Range(0f, 1f)] public float footstepVolume = 0.45f;

        AudioSource[] layers = new AudioSource[0];
        AudioSource oneShot;
        float started, nextDistant;

        void OnEnable()
        {
            if (layers.Length != music.Length)
            {
                layers = new AudioSource[music.Length];
                for (int i = 0; i < music.Length; i++)
                {
                    var s = gameObject.AddComponent<AudioSource>();
                    s.loop = true;
                    s.playOnAwake = false;
                    s.spatialBlend = 0f;
                    s.priority = 32;
                    layers[i] = s;
                }
            }
            for (int i = 0; i < layers.Length; i++)
            {
                if (music[i].clip == null) continue;
                layers[i].clip = music[i].clip;
                layers[i].volume = 0f;
                // 레이어마다 시작 위치를 다르게 해서 반복 지점이 겹치지 않게 한다.
                layers[i].time = UnityEngine.Random.Range(0f, music[i].clip.length * 0.8f);
                layers[i].Play();
            }
            if (oneShot == null)
            {
                var go = new GameObject("DistantOneShot");
                go.transform.SetParent(transform, false);
                oneShot = go.AddComponent<AudioSource>();
                oneShot.playOnAwake = false;
                oneShot.spatialBlend = 1f;
                oneShot.rolloffMode = AudioRolloffMode.Linear;
                oneShot.minDistance = 2f;
                oneShot.maxDistance = 30f;
                oneShot.dopplerLevel = 0f;
            }
            started = Time.time;
            nextDistant = Time.time + UnityEngine.Random.Range(distantInterval.x * 0.5f, distantInterval.y);
        }

        void OnDisable()
        {
            foreach (var s in layers) if (s != null) s.Stop();
        }

        void Update()
        {
            float k = fadeIn <= 0f ? 1f : Mathf.Clamp01((Time.time - started) / fadeIn);
            for (int i = 0; i < layers.Length; i++)
                if (layers[i] != null) layers[i].volume = music[i].volume * k;

            if (distantClips.Length == 0 || Time.time < nextDistant) return;
            nextDistant = Time.time + UnityEngine.Random.Range(distantInterval.x, distantInterval.y);
            var cam = Camera.main;
            if (cam == null) return;
            var clip = distantClips[UnityEngine.Random.Range(0, distantClips.Length)];
            if (clip == null) return;
            // 주로 옆 · 뒤쪽에서 들리게 해서 "뭔가 있다"는 느낌을 준다.
            float yaw = UnityEngine.Random.Range(70f, 290f);
            var dir = Quaternion.Euler(0f, cam.transform.eulerAngles.y + yaw, 0f) * Vector3.forward;
            oneShot.transform.position = cam.transform.position + dir * UnityEngine.Random.Range(distantRange.x, distantRange.y);
            oneShot.pitch = UnityEngine.Random.Range(0.9f, 1.05f);
            oneShot.PlayOneShot(clip, distantVolume);
        }
    }
}
