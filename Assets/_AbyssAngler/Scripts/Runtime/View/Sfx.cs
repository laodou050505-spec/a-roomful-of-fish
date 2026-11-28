// 声音：全部来自 Resources/Audio（Tools/make_audio.py 原创合成）。事件 → 音效；水声 / 雨声 / 夜虫底噪；四个时段的箏曲慢慢交叉淡入淡出。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public class Sfx : MonoBehaviour
    {
        AAApp app; readonly List<AudioSource> pool = new(); int next; readonly Dictionary<string, AudioClip> clips = new(); readonly Dictionary<string, float> last = new();
        AudioSource water, rain, night, musA, musB, tense; string musName; bool useA;
        public static float Music { get => PlayerPrefs.GetFloat("aa.vol.music", 0.8f); set => PlayerPrefs.SetFloat("aa.vol.music", value); }
        public static float Effects { get => PlayerPrefs.GetFloat("aa.vol.fx", 1f); set => PlayerPrefs.SetFloat("aa.vol.fx", value); }

        AudioClip Clip(string n) { if (!clips.TryGetValue(n, out var c)) clips[n] = c = Resources.Load<AudioClip>("Audio/" + n); return c; }
        AudioSource Src(string n, string clip, bool loop, float spatial = 0) { var s = AA.Node(transform, n).gameObject.AddComponent<AudioSource>(); s.clip = clip != null ? Clip(clip) : null; s.loop = loop; s.playOnAwake = false; s.spatialBlend = spatial; s.volume = 0; s.minDistance = 0.4f; s.maxDistance = 6; s.rolloffMode = AudioRolloffMode.Linear; return s; }

        public void Init(AAApp a)
        {
            app = a; for (int i = 0; i < 12; i++) pool.Add(Src("S" + i, null, false, 0.85f));
            water = Src("Water", "amb_water", true, 0.9f); water.transform.position = AALayout.PondC; rain = Src("Rain", "amb_rain", true); night = Src("Night", "amb_night", true);
            musA = Src("MusA", null, true); musB = Src("MusB", null, true); water.Play(); rain.Play(); night.Play();
        }

        public void Play(string n, Vector3? at = null, float vol = 1, float pitch = 1)
        {
            var c = Clip(n); if (!c) return; var s = pool[next++ % pool.Count]; s.Stop(); s.clip = c; s.volume = vol * Effects; s.pitch = pitch; s.spatialBlend = at.HasValue ? 0.85f : 0; if (at.HasValue) s.transform.position = at.Value; s.Play();
        }
        bool Gate(string k, float gap) { float t = Time.time; if (last.TryGetValue(k, out var v) && t - v < gap) return false; last[k] = t; return true; }

        public void OnEvent(GameEvent e)
        {
            var pond = AALayout.PondC; var fl = app.game.rod.at ?? pond; var L = app.game.L; var cat = L.cat;
            switch (e.type)
            {
                case "intro": Play("intro"); break;
                case "envelop": Play("envelop", null, 0.7f); break;
                case "takeBait": Play("bait", L.baitBox.c); break;
                case "baitBack": Play("bait", L.baitBox.c, 0.6f, 0.9f); break;
                case "cast": Play("cast", fl); break;
                case "stop": Play("button", fl, 0.3f, 1.3f); break;
                case "nibble": Play("nibble", fl, 0.8f); break;
                case "bite": Play("bite", fl); break;
                case "hook": Play((bool)e.data["legend"] ? "hook_legend" : "hook", fl); break;
                case "fight_reel": if (Gate("reel", 0.05f)) Play("reel", fl, 0.5f, Random.Range(0.95f, 1.1f)); break;
                case "fight_warn": Play("warn", fl, 0.8f); break;
                case "fight_state": if ((string)e.data["state"] == "run") Play("run", fl, 0.8f); else if ((string)e.data["state"] == "breath") Play("breath", fl); break;
                case "broke": Play("broke", fl); break;
                case "miss": Play("miss", fl, 0.7f); break;
                case "retrieve": Play("retrieve", fl, 0.5f); break;
                case "landing": Play("splash", fl); if ((bool)e.data["legend"]) Play("legend"); else if ((bool)e.data["isNew"]) Play("newfish", null, 0.8f); break;
                case "grabFish": Play("grab"); break;
                case "toBasket": Play("basket", L.basket.c); break;
                case "toRoom": Play("free", null, 0.7f); break;
                case "sold": Play("sold", L.scalePan); break;
                case "orderDone": Play("order", L.orderBox); break;
                case "orderReject": Play("reject", L.orderBox); break;
                case "bought": Play("bought", cat); break;
                case "buyFail": Play("fail", cat, 0.7f); break;
                case "page": Play("page", L.book); break;
                case "button": case "lang": Play("button"); break;
                case "thunder": Play("thunder", null, 0.8f); break;
                case "day": Play("day", null, 0.7f); break;
                case "dayEnd": Play("dayend", null, 0.7f); break;
                case "allLegends": Play("all"); break;
                case "grabItem": case "itemBack": Play("bait", cat, 0.7f); break;
            }
        }

        public void Tick(float dt)
        {
            var g = app.game; bool open = g.phase is "play" or "dayEnd" or "intro"; float fx = Effects;
            water.volume = AA.Damp(water.volume, open ? 0.35f * fx : 0, 1.5f, dt);
            rain.volume = AA.Damp(rain.volume, open ? (g.weather == "rain" ? 0.16f : g.weather == "thunder" ? 0.24f : 0) * fx : 0, 1, dt);
            night.volume = AA.Damp(night.volume, open ? app.Night * 0.12f * fx : 0, 1, dt);
            string want = g.phase == "title" ? "mus_title" : "mus_" + g.TimeName;
            if (want != musName) { musName = want; useA = !useA; var s = useA ? musA : musB; s.clip = Clip(want); s.volume = 0; s.Play(); }
            var on = useA ? musA : musB; var off = useA ? musB : musA; float mv = 0.42f * Music * (g.rod.state == "fight" ? 0.55f : 1);
            on.volume = AA.Damp(on.volume, mv, 0.6f, dt); off.volume = AA.Damp(off.volume, 0, 0.6f, dt); if (off.isPlaying && off.volume < 0.005f) off.Stop();
        }
    }
}
