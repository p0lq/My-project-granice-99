using UnityEngine;

// Наигрыш домбры (Resources/Audio/Domra, синтез по Карплусу–Стронгу, как в старой игре).
// Звучит изредка и тихо, когда рядом нет погони: раз в 3–6 минут, в «Заре» чаще.
public class MusicPlayer : MonoBehaviour
{
    [SerializeField] float volume = 0.28f;

    AudioSource source;
    float next;

    void Start()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        next = Time.time + Random.Range(25f, 60f);
    }

    void Update()
    {
        if (source.isPlaying)
        {
            // Началась погоня — мелодия стихает.
            float target = Chased() ? 0f : volume * Sfx.Volume;
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * 0.15f);
            if (source.volume <= 0.001f && target == 0f)
                source.Stop();
            return;
        }
        if (Time.time < next || Chased())
            return;
        var clip = Sfx.Clip(SoundId.Domra);
        if (clip == null)
            return;
        source.clip = clip;
        source.volume = volume * Sfx.Volume;
        source.Play();
        next = Time.time + clip.length + Random.Range(180f, 360f);
    }

    static bool Chased()
    {
        foreach (var e in EnemyAI.All)
            if (e != null && e.Current == EnemyAI.State.Chase)
                return true;
        return false;
    }
}
