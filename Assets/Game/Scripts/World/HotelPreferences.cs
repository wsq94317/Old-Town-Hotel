using System;
using System.IO;
using UnityEngine;

// Device settings deliberately live outside the hotel slots. Editor play tests
// and the validation player get a separate file alongside their disposable save.
public static class HotelPreferences
{
    [Serializable]
    private sealed class Options
    {
        public bool chinese = true;
        public int music = 4, effects = 4, camera = 1;
        public bool reduceMotion, pauseOnEntry, roomsFromAbove;
    }

    private static Options _values = new Options();
    private static string _file;
    private static bool _custom;
    public static bool WriteFailed { get; private set; }
    public static int Music => _values.music;
    public static int Effects => _values.effects;
    public static int CameraSpeed => _values.camera;
    public static float Sensitivity => CameraSpeed == 0 ? .65f : CameraSpeed == 2 ? 1.45f : 1f;
    public static bool ReduceMotion => _values.reduceMotion;
    public static bool PauseOnEntry => _values.pauseOnEntry;
    public static bool RoomsFromAbove => _values.roomsFromAbove;

    private static string SettingsPath => SaveService.ValidationFile != null
        ? SaveService.ValidationFile + ".options" : Path.Combine(Application.persistentDataPath, "hotel-settings.json");

    public static void Load()
    {
        _file = SettingsPath;
        _values = new Options();
        WriteFailed = _custom = false;
        if (File.Exists(_file))
        {
            try
            {
                JsonUtility.FromJsonOverwrite(File.ReadAllText(_file), _values);
                _values.music = Mathf.Clamp(Music, 0, 4);
                _values.effects = Mathf.Clamp(Effects, 0, 4);
                _values.camera = Mathf.Clamp(CameraSpeed, 0, 2);
                _custom = true;
            }
            catch (Exception ex)
            {
                _values = new Options();
                Debug.LogWarning("Using default hotel settings. " + ex.Message);
            }
        }
        Apply();
    }

    public static void RestoreAudio()
    {
        if (!_custom)
        {
            // Slots created before the settings panel had two independent mute switches.
            var session = HotelSessionState.Current;
            if (!session.musicEnabled || !session.soundEnabled)
            {
                _values.music = session.musicEnabled ? 4 : 0;
                _values.effects = session.soundEnabled ? 4 : 0;
                Commit();
                return;
            }
        }
        Apply();
    }

    private static void Apply()
    {
        GameText.UseChinese = _values.chinese;
        HotelSessionState.Current.soundEnabled = Effects > 0;
        HotelSessionState.Current.musicEnabled = Music > 0;
    }

    public static void Language(bool chinese) { _values.chinese = chinese; Commit(); }
    public static void SetMusic(int level) { _values.music = Mathf.Clamp(level, 0, 4); Commit(); }
    public static void SetEffects(int level) { _values.effects = Mathf.Clamp(level, 0, 4); Commit(); }
    public static void SetCamera(int speed) { _values.camera = Mathf.Clamp(speed, 0, 2); Commit(); }
    public static void SetReduceMotion(bool on) { _values.reduceMotion = on; Commit(); }

    public static void SetPauseOnEntry(bool on) { _values.pauseOnEntry = on; Commit(); }
    public static void SetRoomsFromAbove(bool on) { _values.roomsFromAbove = on; Commit(); }

    private static void Commit()
    {
        _custom = true;
        Apply();
        string path = SettingsPath;
        WriteFailed = true;
        // Do not write across profiles if play mode or a validation session has ended.
        if (path != _file) return;
        try
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(_values));
            SaveService.PublishTemporaryFile(temp, path);
            WriteFailed = false;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Hotel settings could not be saved. " + ex.Message);
        }
    }
}
