using UnityEngine;

namespace Backrooms
{
    // 걷는 속도에 맞춰 바닥 발소리를 낸다.
    // 바닥 종류는 FootstepSurface 영역(예: 연구 거점 안의 백룸 카펫 방) → 현재 구역 ZoneAudio.footsteps 순서로 정한다.
    public class PlayerFootsteps : MonoBehaviour
    {
        public float walkSpeedForFullVolume = 1.4f;

        Transform head;
        AudioSource source;
        Vector3 last;
        float speed, silentFor;
        AudioClip current;

        void Start()
        {
            var cam = Camera.main;
            head = cam != null ? cam.transform : transform;
            last = head.position;
            var go = new GameObject("Footsteps");
            go.transform.SetParent(transform, false);
            source = go.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
        }

        void Update()
        {
            if (head == null) return;
            var p = head.position;
            var delta = p - last;
            last = p;
            delta.y = 0f;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float raw = delta.magnitude / dt;
            if (raw > 8f) raw = 0f; // 엘리베이터 이동 같은 순간 이동은 무시
            speed = Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-8f * dt));

            float baseVolume;
            var clip = PickClip(p, out baseVolume);
            if (clip != current)
            {
                current = clip;
                source.Stop();
                source.clip = clip;
            }
            if (current == null) return;

            float target = Mathf.Clamp01((speed - 0.25f) / walkSpeedForFullVolume) * baseVolume;
            source.volume = Mathf.MoveTowards(source.volume, target, dt * 2.5f);
            source.pitch = Mathf.Clamp(0.85f + speed * 0.12f, 0.85f, 1.35f);
            if (target > 0.01f)
            {
                silentFor = 0f;
                if (!source.isPlaying) { source.time = Random.Range(0f, current.length * 0.8f); source.Play(); }
            }
            else if ((silentFor += dt) > 0.4f && source.isPlaying) source.Pause();
        }

        AudioClip PickClip(Vector3 at, out float volume)
        {
            var surface = FootstepSurface.At(at);
            if (surface != null) { volume = surface.volume; return surface.clip; }
            var director = ZoneDirector.Instance;
            var zone = director != null ? director.Zone(director.CurrentZone) : null;
            var audio = zone != null ? zone.GetComponent<ZoneAudio>() : null;
            volume = audio != null ? audio.footstepVolume : 0f;
            return audio != null ? audio.footsteps : null;
        }
    }
}
