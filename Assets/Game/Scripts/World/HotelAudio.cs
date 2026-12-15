using UnityEngine;

public static class HotelSessionState
{
    public static HotelPresentationState Current = new HotelPresentationState();
    // One-shot presentation only. All keys and economic benefits already belong
    // to the expanded save before the next scene opens.
    public static HotelScale? Arrival;
    public static float ArrivalSpeed;

    // Unity may enter Play Mode without a domain reload. Clear the previous
    // run's camera, tutorial and victory flags before SaveCoordinator loads a slot.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void BeginSession()
    {
        Current = new HotelPresentationState();
        Arrival = null;
    }
}

// Original synthesized audio: no external downloads or missing clip references.
public sealed class HotelAudio : MonoBehaviour
{
    private static HotelAudio _instance;
    private AudioSource _effects, _music;
    private AudioClip _click, _coin, _work, _bell;
    private AudioClip _hotel, _garden, _salon;
    private HouseVenue _playing;
    private const float MusicLevel = .055f;
    private int _cash = int.MinValue, _construction = -1, _day = -1;

    public static void Ensure()
    {
        if (_instance != null) return;
        new GameObject("HotelSoundscape").AddComponent<HotelAudio>();
    }

    private void Awake()
    {
        _instance = this;
        _effects = gameObject.AddComponent<AudioSource>(); _effects.volume = .18f * HotelPreferences.Effects / 4;
        _music = gameObject.AddComponent<AudioSource>(); _music.volume = MusicLevel * HotelPreferences.Music / 4; _music.loop = true;
        _click = Tone("Wooden button", new[] { 420f, 310f }, .045f);
        _coin = Tone("Receipt coins", new[] { 659f, 880f, 1318f }, .08f);
        _work = Tone("Construction starts", new[] { 180f, 240f, 360f }, .08f);
        _bell = Tone("Front desk bell", new[] { 880f, 1108f, 1318f }, .18f);
        _music.mute = !HotelSessionState.Current.musicEnabled;
        _music.clip = _hotel = Tone("Old town evening", new[] { 261.63f, 329.63f, 392f, 329.63f,
            220f, 261.63f, 329.63f, 261.63f, 174.61f, 220f, 261.63f, 220f,
            196f, 246.94f, 293.66f, 246.94f }, .5f);
        _music.Play();
    }

    public static void RingBell()
    {
        if (_instance != null && HotelSessionState.Current.soundEnabled)
            _instance._effects.PlayOneShot(_instance._bell);
    }

    public static void Click()
    {
        if (_instance != null && HotelSessionState.Current.soundEnabled)
            _instance._effects.PlayOneShot(_instance._click);
    }

    private void Update()
    {
        _music.mute = !HotelSessionState.Current.musicEnabled;
        _effects.volume = .18f * HotelPreferences.Effects / 4;
        var bridge = HotelSimSceneBridge.Instance;
        if (bridge == null || bridge.Sim == null) return;
        var sim = bridge.Sim;
        if (!_music.mute) UpdateMusic(sim.EventIsLive ? sim.HouseEvent.venue : HouseVenue.None);
        if (HotelSessionState.Current.soundEnabled)
        {
            if (_cash != int.MinValue && sim.Cash > _cash) _effects.PlayOneShot(_coin);
            if (_construction >= 0 && sim.Renovations.RoomsUnderRenovation > _construction) _effects.PlayOneShot(_work);
            if (_day >= 0 && sim.Clock.CurrentDay > _day) _effects.PlayOneShot(_bell);
        }
        _cash = sim.Cash; _construction = sim.Renovations.RoomsUnderRenovation; _day = sim.Clock.CurrentDay;
    }

    private void UpdateMusic(HouseVenue venue)
    {
        // Keep the performance audible during a planning pause. Only confirmed
        // bookings change the score, so browsing prices never restarts a song.
        float target = venue == _playing ? MusicLevel * HotelPreferences.Music / 4 : 0f;
        _music.volume = Mathf.MoveTowards(_music.volume, target, Time.unscaledDeltaTime * .2f);
        if (venue == _playing || _music.volume > 0) return;
        if (venue == HouseVenue.GardenTea && _garden == null) _garden = HotelVenueMusic.Create(venue);
        if (venue == HouseVenue.Piano && _salon == null) _salon = HotelVenueMusic.Create(venue);
        _playing = venue;
        _music.clip = venue == HouseVenue.Piano ? _salon : venue == HouseVenue.GardenTea ? _garden : _hotel;
        _music.Play();
    }

    private static AudioClip Tone(string name, float[] notes, float secondsPerNote)
    {
        const int rate = 22050;
        int count = Mathf.RoundToInt(rate * secondsPerNote);
        var data = new float[count * notes.Length];
        for (int n = 0; n < notes.Length; n++)
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float envelope = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 6f / secondsPerNote);
                data[n * count + i] = (Mathf.Sin(t * notes[n] * Mathf.PI * 2)
                    + .18f * Mathf.Sin(t * notes[n] * Mathf.PI * 4)) * envelope * .45f;
            }
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0); return clip;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        foreach (var clip in new[] { _click, _coin, _work, _bell, _hotel, _garden, _salon })
            if (clip != null) Destroy(clip);
    }
}
