using System.Collections.Generic;
using UnityEngine;

namespace Backrooms
{
    // 리더기 '삑' · 버튼 '딸깍' 같은 짧은 전자음을 실행 중에 만들어 쓴다. (음원 파일 없이 사인파로 합성)
    public static class UiTones
    {
        const int Rate = 44100;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        public static AudioClip Granted => Get("Granted", () => Sequence((1320f, 0.07f), (0f, 0.05f), (1760f, 0.11f)));
        public static AudioClip Denied => Get("Denied", () => Sequence((220f, 0.32f)), square: true);
        public static AudioClip Click => Get("Click", () => Sequence((2400f, 0.018f)));
        public static AudioClip Buzz => Get("Buzz", () => Sequence((150f, 0.2f)), square: true);
        public static AudioClip Slide => Get("Slide", () => Rumble(0.38f, 11));

        // 금속 서랍이 레일 위를 미끄러지는 '스르륵' 소리: 낮게 거른 잡음 + 레일 덜컹임
        static float[] Rumble(float seconds, int seed)
        {
            var rng = new System.Random(seed);
            int len = Mathf.CeilToInt(seconds * Rate);
            var data = new float[len];
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.08f;
                float t = (float)i / len;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.2f)) * (1f - t * 0.5f);
                float rattle = (i % 2600 < 120) ? (float)(rng.NextDouble() * 2 - 1) * 0.25f : 0f;
                data[i] = (lp * 2.2f + rattle) * env * 0.5f;
            }
            return data;
        }

        static AudioClip Get(string name, System.Func<float[]> make, bool square = false)
        {
            if (cache.TryGetValue(name, out var c) && c != null) return c;
            var data = make();
            if (square)
                for (int i = 0; i < data.Length; i++) data[i] = Mathf.Sign(data[i]) * Mathf.Min(1f, Mathf.Abs(data[i]) * 3f) * 0.35f;
            c = AudioClip.Create($"UiTone{name}", data.Length, 1, Rate, false);
            c.SetData(data, 0);
            cache[name] = c;
            return c;
        }

        static float[] Sequence(params (float freq, float seconds)[] notes)
        {
            int total = 0;
            foreach (var n in notes) total += Mathf.CeilToInt(n.seconds * Rate);
            var data = new float[total];
            int at = 0;
            foreach (var (freq, seconds) in notes)
            {
                int len = Mathf.CeilToInt(seconds * Rate);
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / Rate;
                    // 시작 · 끝을 짧게 페이드해서 '틱' 잡음을 없앤다.
                    float env = Mathf.Clamp01(i / (Rate * 0.004f)) * Mathf.Clamp01((len - i) / (Rate * 0.012f));
                    data[at + i] = freq <= 0f ? 0f : Mathf.Sin(2f * Mathf.PI * freq * t) * 0.4f * env;
                }
                at += len;
            }
            return data;
        }
    }
}
