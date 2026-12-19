// 効果音。Resources/Audio/ に同じ名前の音（shoot, hit, kill, item, alarm, heal, death, clear）を置けばそちらを使う
// 置いていない音は、その場で作った簡単なピコピコ音を鳴らす
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Core;

namespace ZombieSurvival.UnityView
{
    public class Sfx : MonoBehaviour
    {
        AudioSource src;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        const int Rate = 44100;

        void Awake() { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; }

        public void Play(GameFx fx)
        {
            string name;
            switch (fx)
            {
                case GameFx.Shoot: name = "shoot"; break;
                case GameFx.PlayerHurt: case GameFx.EnemyHit: name = "hit"; break;
                case GameFx.EnemyKilled: case GameFx.BossKilled: name = "kill"; break;
                case GameFx.Item: case GameFx.Shelter: name = "item"; break;
                case GameFx.Alarm: case GameFx.BossIntro: name = "alarm"; break;
                case GameFx.Heal: name = "heal"; break;
                case GameFx.Death: name = "death"; break;
                case GameFx.Clear: name = "clear"; break;
                default: return;
            }
            src.PlayOneShot(Clip(name), 0.6f);
        }

        AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            c = Resources.Load<AudioClip>("Audio/" + name) ?? Make(name);
            clips[name] = c;
            return c;
        }

        static AudioClip Make(string name)
        {
            float len; System.Func<float, float> f;
            var rnd = new System.Random(name.GetHashCode());
            System.Func<float> Noise = () => (float)rnd.NextDouble() * 2 - 1;
            System.Func<float, float, float> Sq = (t, hz) => Mathf.Sin(2 * Mathf.PI * hz * t) >= 0 ? 1 : -1;
            switch (name)
            {
                case "shoot": len = 0.18f; f = t => Noise() * Mathf.Exp(-t * 30) * 0.8f + Sq(t, 110) * Mathf.Exp(-t * 40) * 0.3f; break;
                case "hit": len = 0.2f; f = t => Sq(t, 90 - t * 200) * Mathf.Exp(-t * 18) * 0.5f + Noise() * Mathf.Exp(-t * 40) * 0.3f; break;
                case "kill": len = 0.35f; f = t => Sq(t, 220 - t * 400) * Mathf.Exp(-t * 8) * 0.4f + Noise() * Mathf.Exp(-t * 14) * 0.3f; break;
                case "item": len = 0.22f; f = t => Sq(t, t < 0.09f ? 880 : 1320) * 0.25f * Mathf.Exp(-t * 6); break;
                case "heal": len = 0.35f; f = t => Mathf.Sin(2 * Mathf.PI * (520 + t * 900) * t) * 0.35f * Mathf.Exp(-t * 5); break;
                case "alarm": len = 0.5f; f = t => Sq(t, Mathf.Floor(t * 8) % 2 == 0 ? 660 : 520) * 0.22f; break;
                case "death": len = 1.0f; f = t => Sq(t, 300 - t * 240) * 0.3f * (1 - t); break;
                default: len = 0.8f; f = t => Sq(t, new[] { 523f, 659f, 784f, 1047f }[Mathf.Min(3, (int)(t * 5))]) * 0.22f * (1 - t * 0.9f); break;
            }
            int n = (int)(Rate * len);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1, 1);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
