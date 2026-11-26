using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public enum SfxType
{
    Shoot,
    Laser,
    Bomb,
    Hit,
    EnemyDie,
    PlayerHurt,
    Pickup,
    BagFull,
    Deliver,
    Purchase,
    Deny,
    AreaCleared,
    Win,
    Lose,
    UIClick,
    UIOpen,
    Warning,
    EnemyShoot,
    Spawn,
}

/// <summary>
/// Efeitos sonoros sintetizados em runtime (sem arquivos de áudio).
/// Saída roteada pro grupo "SFX" do AudioMixer quando existir, então
/// respeita o slider de volume de efeitos.
///
///   Sfx.Play(SfxType.Hit);
///   Sfx.Play(SfxType.Pickup, pitch: 1.2f);
/// </summary>
public class Sfx : MonoBehaviour
{
    private static Sfx _instance;

    private readonly Dictionary<SfxType, AudioClip> _clips = new Dictionary<SfxType, AudioClip>();
    private readonly Dictionary<SfxType, float> _lastPlayed = new Dictionary<SfxType, float>();
    private AudioSource[] _sources;
    private int _next;

    private const int SampleRate = 22050;
    private const int Voices = 10;

    private static Sfx Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[Sfx]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<Sfx>();
            }
            return _instance;
        }
    }

    /// <summary>Gera os clipes antecipadamente (evita engasgo no primeiro som).</summary>
    public static void Warmup() => _ = Instance;

    void Awake()
    {
        _sources = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = false;
            _sources[i] = src;
        }

        foreach (SfxType t in System.Enum.GetValues(typeof(SfxType)))
            _clips[t] = Build(t);

        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => RouteToMixer();
        RouteToMixer();
    }

    // ─────────────────────────────────────────────
    // API
    // ─────────────────────────────────────────────

    public static void Play(SfxType type, float volume = 1f, float pitch = 1f, bool ignorePause = false)
    {
        var s = Instance;

        // Evita "metralhadora" do mesmo som no mesmo frame
        float now = Time.unscaledTime;
        if (s._lastPlayed.TryGetValue(type, out float last) && now - last < 0.035f) return;
        s._lastPlayed[type] = now;

        if (!s._clips.TryGetValue(type, out AudioClip clip) || clip == null) return;

        AudioSource src = s._sources[s._next];
        s._next = (s._next + 1) % s._sources.Length;

        src.pitch = pitch * Random.Range(0.96f, 1.04f);
        src.ignoreListenerPause = ignorePause;
        src.volume = Mathf.Clamp01(volume) * GameAudioSettings.SfxVolumeIfNoMixer(src);
        src.clip = clip;
        src.Play();
    }

    // ─────────────────────────────────────────────
    // MIXER
    // ─────────────────────────────────────────────

    private void RouteToMixer()
    {
        AudioMixerGroup group = GameAudioSettings.FindSfxGroup();
        if (group == null) return;
        foreach (var src in _sources) src.outputAudioMixerGroup = group;
    }

    // ─────────────────────────────────────────────
    // SÍNTESE
    // ─────────────────────────────────────────────

    private enum Wave { Sine, Square, Triangle, Saw, Noise }

    private AudioClip Build(SfxType type)
    {
        switch (type)
        {
            case SfxType.Shoot:
                return Make("shoot", Mix(
                    Tone(0.16f, 900, 260, Wave.Triangle, 0.55f, attack: 0.002f),
                    Tone(0.10f, 0, 0, Wave.Noise, 0.25f, attack: 0.001f)));

            case SfxType.Laser:
                return Make("laser", Mix(
                    Tone(0.22f, 1800, 400, Wave.Square, 0.25f, attack: 0.002f),
                    Tone(0.22f, 1200, 300, Wave.Sine, 0.4f, attack: 0.002f)));

            case SfxType.Bomb:
                return Make("bomb", Mix(
                    Tone(0.45f, 160, 40, Wave.Sine, 0.9f, attack: 0.003f),
                    Tone(0.35f, 0, 0, Wave.Noise, 0.45f, attack: 0.002f, lowpass: 0.15f)));

            case SfxType.Hit:
                return Make("hit", Mix(
                    Tone(0.09f, 420, 180, Wave.Square, 0.35f, attack: 0.001f),
                    Tone(0.07f, 0, 0, Wave.Noise, 0.35f, attack: 0.001f, lowpass: 0.4f)));

            case SfxType.EnemyDie:
                return Make("enemy_die", Concat(
                    Mix(Tone(0.12f, 520, 180, Wave.Square, 0.35f),
                        Tone(0.14f, 0, 0, Wave.Noise, 0.4f, lowpass: 0.3f)),
                    Tone(0.22f, 300, 60, Wave.Triangle, 0.5f)));

            case SfxType.PlayerHurt:
                return Make("player_hurt", Mix(
                    Tone(0.22f, 260, 90, Wave.Saw, 0.35f, attack: 0.002f, lowpass: 0.25f),
                    Tone(0.12f, 0, 0, Wave.Noise, 0.3f, lowpass: 0.3f)));

            case SfxType.Pickup:
                return Make("pickup", Concat(
                    Tone(0.05f, 880, 880, Wave.Triangle, 0.4f),
                    Tone(0.09f, 1320, 1400, Wave.Triangle, 0.4f)));

            case SfxType.BagFull:
                return Make("bag_full", Concat(
                    Tone(0.08f, 330, 330, Wave.Square, 0.25f, lowpass: 0.3f),
                    Tone(0.12f, 247, 247, Wave.Square, 0.25f, lowpass: 0.3f)));

            case SfxType.Deliver:
                return Make("deliver", Tone(0.08f, 700, 1050, Wave.Sine, 0.45f));

            case SfxType.Purchase:
                return Make("purchase", Concat(
                    Tone(0.07f, 523, 523, Wave.Triangle, 0.45f),
                    Tone(0.07f, 659, 659, Wave.Triangle, 0.45f),
                    Tone(0.07f, 784, 784, Wave.Triangle, 0.45f),
                    Tone(0.22f, 1047, 1047, Wave.Triangle, 0.5f)));

            case SfxType.Deny:
                return Make("deny", Tone(0.18f, 200, 150, Wave.Square, 0.25f, lowpass: 0.25f));

            case SfxType.AreaCleared:
                return Make("area_cleared", Concat(
                    Tone(0.1f, 392, 392, Wave.Triangle, 0.45f),
                    Tone(0.1f, 523, 523, Wave.Triangle, 0.45f),
                    Tone(0.1f, 659, 659, Wave.Triangle, 0.45f),
                    Mix(Tone(0.45f, 784, 784, Wave.Triangle, 0.45f),
                        Tone(0.45f, 1047, 1047, Wave.Sine, 0.25f))));

            case SfxType.Win:
                return Make("win", Concat(
                    Tone(0.12f, 523, 523, Wave.Triangle, 0.45f),
                    Tone(0.12f, 659, 659, Wave.Triangle, 0.45f),
                    Tone(0.12f, 784, 784, Wave.Triangle, 0.45f),
                    Tone(0.12f, 1047, 1047, Wave.Triangle, 0.45f),
                    Mix(Tone(0.7f, 784, 784, Wave.Sine, 0.35f),
                        Tone(0.7f, 1047, 1047, Wave.Triangle, 0.35f),
                        Tone(0.7f, 1319, 1319, Wave.Sine, 0.2f))));

            case SfxType.Lose:
                return Make("lose", Concat(
                    Tone(0.22f, 392, 370, Wave.Triangle, 0.45f),
                    Tone(0.22f, 330, 311, Wave.Triangle, 0.45f),
                    Tone(0.6f, 262, 196, Wave.Triangle, 0.5f)));

            case SfxType.UIClick:
                return Make("ui_click", Tone(0.04f, 1100, 900, Wave.Sine, 0.35f, attack: 0.001f));

            case SfxType.UIOpen:
                return Make("ui_open", Tone(0.12f, 500, 900, Wave.Sine, 0.35f));

            case SfxType.Warning:
                return Make("warning", Concat(
                    Tone(0.09f, 880, 880, Wave.Sine, 0.3f),
                    Silence(0.05f),
                    Tone(0.09f, 880, 880, Wave.Sine, 0.3f)));

            case SfxType.EnemyShoot:
                return Make("enemy_shoot", Tone(0.14f, 300, 600, Wave.Sine, 0.35f));

            case SfxType.Spawn:
                return Make("spawn", Mix(
                    Tone(0.25f, 200, 500, Wave.Sine, 0.35f),
                    Tone(0.25f, 0, 0, Wave.Noise, 0.12f, lowpass: 0.1f)));
        }
        return null;
    }

    private static AudioClip Make(string name, float[] data)
    {
        // normaliza pico pra não estourar
        float peak = 0f;
        foreach (float f in data) peak = Mathf.Max(peak, Mathf.Abs(f));
        if (peak > 0.95f)
            for (int i = 0; i < data.Length; i++) data[i] *= 0.95f / peak;

        var clip = AudioClip.Create("sfx_" + name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float[] Tone(float duration, float freqStart, float freqEnd, Wave wave, float volume,
                                float attack = 0.004f, float lowpass = 1f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        float phase = 0f;
        float lp = 0f;
        uint seed = 0x9E3779B9u ^ (uint)n;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float freq = Mathf.Lerp(freqStart, freqEnd, t);
            phase += freq / SampleRate;
            phase -= Mathf.Floor(phase);

            float s;
            switch (wave)
            {
                case Wave.Square: s = phase < 0.5f ? 1f : -1f; break;
                case Wave.Triangle: s = 1f - 4f * Mathf.Abs(phase - 0.5f); break;
                case Wave.Saw: s = 2f * phase - 1f; break;
                case Wave.Noise:
                    seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                    s = (seed / (float)uint.MaxValue) * 2f - 1f;
                    break;
                default: s = Mathf.Sin(phase * Mathf.PI * 2f); break;
            }

            // filtro passa-baixa simples (suaviza ondas ásperas)
            lp += (s - lp) * Mathf.Clamp01(lowpass);
            s = lp;

            float time = (float)i / SampleRate;
            float env = Mathf.Clamp01(time / Mathf.Max(0.0005f, attack));
            env *= Mathf.Pow(1f - t, 2.2f);

            data[i] = s * env * volume;
        }
        return data;
    }

    private static float[] Silence(float duration) => new float[Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate))];

    private static float[] Mix(params float[][] layers)
    {
        int len = 0;
        foreach (var l in layers) len = Mathf.Max(len, l.Length);
        var data = new float[len];
        foreach (var l in layers)
            for (int i = 0; i < l.Length; i++) data[i] += l[i];
        return data;
    }

    private static float[] Concat(params float[][] parts)
    {
        int len = 0;
        foreach (var p in parts) len += p.Length;
        var data = new float[len];
        int o = 0;
        foreach (var p in parts)
        {
            System.Array.Copy(p, 0, data, o, p.Length);
            o += p.Length;
        }
        return data;
    }
}
