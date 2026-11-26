using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Volumes persistentes (Geral / Música / Efeitos) salvos em PlayerPrefs e
/// aplicados em toda cena: AudioListener (geral) + parâmetros expostos do
/// AudioMixer ("MUSICS" e "SFX").
///
/// Também liga automaticamente os sliders do painel de Opções do menu,
/// identificando cada um pelo nome dele / do pai / do texto ao lado.
/// </summary>
public static class GameAudioSettings
{
    private const string KeyMaster = "vol_master";
    private const string KeyMusic  = "vol_music";
    private const string KeySfx    = "vol_sfx";

    private const string MixerMusicParam = "MUSICS";
    private const string MixerSfxParam   = "SFX";

    public static float Master { get; private set; } = 1f;
    public static float Music  { get; private set; } = 0.8f;
    public static float Effects { get; private set; } = 0.8f;

    private static AudioMixer _mixer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Master  = PlayerPrefs.GetFloat(KeyMaster, 1f);
        Music   = PlayerPrefs.GetFloat(KeyMusic, 0.8f);
        Effects = PlayerPrefs.GetFloat(KeySfx, 0.8f);

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _mixer = null;
        ApplyAll();
        WireSliders();
    }

    // ─────────────────────────────────────────────
    // SETTERS
    // ─────────────────────────────────────────────

    public static void SetMaster(float v)
    {
        Master = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeyMaster, Master);
        AudioListener.volume = Master;
    }

    public static void SetMusic(float v)
    {
        Music = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeyMusic, Music);
        SetMixer(MixerMusicParam, Music);
    }

    public static void SetEffects(float v)
    {
        Effects = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeySfx, Effects);
        SetMixer(MixerSfxParam, Effects);
    }

    public static void ApplyAll()
    {
        AudioListener.volume = Master;
        SetMixer(MixerMusicParam, Music);
        SetMixer(MixerSfxParam, Effects);
    }

    // ─────────────────────────────────────────────
    // MIXER
    // ─────────────────────────────────────────────

    private static AudioMixer Mixer
    {
        get
        {
            if (_mixer != null) return _mixer;
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (src.outputAudioMixerGroup != null)
                {
                    _mixer = src.outputAudioMixerGroup.audioMixer;
                    break;
                }
            }
            return _mixer;
        }
    }

    private static void SetMixer(string param, float linear)
    {
        AudioMixer m = Mixer;
        if (m == null) return;
        m.SetFloat(param, Mathf.Log10(Mathf.Max(linear, 0.0001f)) * 20f);
    }

    public static AudioMixerGroup FindSfxGroup()
    {
        AudioMixer m = Mixer;
        if (m == null) return null;
        var groups = m.FindMatchingGroups("SFX");
        return groups != null && groups.Length > 0 ? groups[0] : null;
    }

    /// <summary>Volume extra pros efeitos quando não há mixer (senão o mixer já aplica).</summary>
    public static float SfxVolumeIfNoMixer(AudioSource src)
    {
        return src.outputAudioMixerGroup != null ? 1f : Effects;
    }

    // ─────────────────────────────────────────────
    // SLIDERS DO MENU
    // ─────────────────────────────────────────────

    private enum Channel { None, Master, Music, Sfx }

    private static void WireSliders()
    {
        foreach (var slider in Object.FindObjectsByType<Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Channel ch = Identify(slider);
            if (ch == Channel.None) continue;

            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;

            switch (ch)
            {
                case Channel.Master:
                    slider.SetValueWithoutNotify(Master);
                    slider.onValueChanged.AddListener(SetMaster);
                    break;
                case Channel.Music:
                    slider.SetValueWithoutNotify(Music);
                    slider.onValueChanged.AddListener(SetMusic);
                    break;
                case Channel.Sfx:
                    slider.SetValueWithoutNotify(Effects);
                    slider.onValueChanged.AddListener(SetEffects);
                    slider.onValueChanged.AddListener(_ => Sfx.Play(SfxType.UIClick, 0.6f, ignorePause: true));
                    break;
            }
        }
    }

    private static Channel Identify(Slider slider)
    {
        // 1) nome do próprio slider e dos pais
        Transform t = slider.transform;
        for (int depth = 0; depth < 3 && t != null; depth++, t = t.parent)
        {
            Channel c = Classify(t.name);
            if (c != Channel.None) return c;
        }

        // 2) textos irmãos (label ao lado do slider)
        Transform parent = slider.transform.parent;
        if (parent != null)
        {
            foreach (Transform sibling in parent)
            {
                if (sibling == slider.transform) continue;
                Channel c = Classify(sibling.name);
                if (c != Channel.None) return c;

                var tmp = sibling.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null)
                {
                    c = Classify(tmp.text);
                    if (c != Channel.None) return c;
                }
            }
        }
        return Channel.None;
    }

    private static Channel Classify(string s)
    {
        if (string.IsNullOrEmpty(s)) return Channel.None;
        s = s.ToLowerInvariant();
        if (s.Contains("master") || s.Contains("geral") || s.Contains("principal")) return Channel.Master;
        if (s.Contains("music") || s.Contains("músic") || s.Contains("musica")) return Channel.Music;
        if (s.Contains("sfx") || s.Contains("efeito") || s.Contains("effect") || s.Contains("som")) return Channel.Sfx;
        return Channel.None;
    }
}
