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
        [Tooltip("배경음 전체 볼륨 (엔딩에서 서서히 0으로)")]
        [Range(0f, 1f)] public float master = 1f;

        [Header("Distant one-shots")]
        public AudioClip[] distantClips = new AudioClip[0];
        public Vector2 distantInterval = new Vector2(14f, 32f);
        public Vector2 distantRange = new Vector2(7f, 14f);
        [Range(0f, 1f)] public float distantVolume = 0.5f;

        [Header("Footsteps")]
        public AudioClip footsteps;
        [Range(0f, 1f)] public float footstepVolume = 0.45f;

        [Header("Monster encounter")]
        [Tooltip("괴물과 마주치면 평소 배경음 대신 깔리는 음악 (심장 박동 등)")]
        public Layer[] encounterMusic = new Layer[0];
        public AudioClip encounterSting;
        [Range(0f, 1f)] public float encounterStingVolume = 0.8f;
        [Tooltip("마지막으로 마주친 뒤 이만큼 지나면 원래 배경음으로 돌아간다")]
        public float encounterHold = 10f;
        [Tooltip("마주치는 순간 바뀌는 시간 / 원래로 돌아가는 시간")]
        public float encounterIn = 0.6f, encounterOut = 4f;
        [Range(0f, 1f)] public float duckDuringEncounter = 0.15f;

        AudioSource[] layers = new AudioSource[0];
        AudioSource[] encounterLayers = new AudioSource[0];
        AudioSource oneShot, sting2D;
        float started, nextDistant;
        float encounterLevel, encounterUntil = -100f;

        static readonly System.Collections.Generic.List<ZoneAudio> live = new System.Collections.Generic.List<ZoneAudio>();
        public bool InEncounter => Time.time < encounterUntil;

        // 괴물과 눈이 마주친 순간 (MannequinPresence가 부른다): 효과음 + 배경음 전환, encounterHold 뒤 원래대로.
        public static void Encounter()
        {
            foreach (var z in live) if (z != null && z.isActiveAndEnabled) z.StartEncounter();
        }

        public void StartEncounter()
        {
            bool fresh = !InEncounter;
            encounterUntil = Time.time + encounterHold;
            if (fresh && encounterSting != null && sting2D != null) sting2D.PlayOneShot(encounterSting, encounterStingVolume);
            if (!fresh) return;
            for (int i = 0; i < encounterLayers.Length; i++)
                if (encounterLayers[i] != null && encounterMusic[i].clip != null && !encounterLayers[i].isPlaying)
                {
                    encounterLayers[i].time = 0f;
                    encounterLayers[i].Play();
                }
        }

        void OnEnable()
        {
            live.Add(this);
            encounterLevel = 0f;
            encounterUntil = -100f;
            if (encounterLayers.Length != encounterMusic.Length)
            {
                encounterLayers = new AudioSource[encounterMusic.Length];
                for (int i = 0; i < encounterMusic.Length; i++)
                {
                    var s = gameObject.AddComponent<AudioSource>();
                    s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.priority = 30; s.volume = 0f;
                    s.clip = encounterMusic[i].clip;
                    encounterLayers[i] = s;
                }
            }
            if (sting2D == null)
            {
                sting2D = gameObject.AddComponent<AudioSource>();
                sting2D.playOnAwake = false; sting2D.spatialBlend = 0f; sting2D.priority = 20;
            }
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
            live.Remove(this);
            foreach (var s in layers) if (s != null) s.Stop();
            foreach (var s in encounterLayers) if (s != null) s.Stop();
        }

        void Update()
        {
            float k = fadeIn <= 0f ? 1f : Mathf.Clamp01((Time.time - started) / fadeIn);
            // 마주침: 빠르게 바뀌고, 시간이 지나면 천천히 원래 배경음으로
            float target = InEncounter ? 1f : 0f;
            float rate = 1f / Mathf.Max(0.05f, target > encounterLevel ? encounterIn : encounterOut);
            encounterLevel = Mathf.MoveTowards(encounterLevel, target, rate * Time.deltaTime);
            float duck = Mathf.Lerp(1f, duckDuringEncounter, encounterLevel);
            for (int i = 0; i < layers.Length; i++)
                if (layers[i] != null) layers[i].volume = music[i].volume * k * duck * master;
            for (int i = 0; i < encounterLayers.Length; i++)
            {
                var s = encounterLayers[i];
                if (s == null) continue;
                s.volume = encounterMusic[i].volume * encounterLevel * master;
                if (encounterLevel <= 0f && s.isPlaying) s.Stop();
            }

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
            oneShot.PlayOneShot(clip, distantVolume * master);
        }
    }
}
