#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OldTownHotel.Tests.PlayMode
{
    public sealed class HotelSettingsPlayTest
    {
        private string _original, _slot;
        private WorldManagementHud _hud;

        [UnitySetUp]
        public IEnumerator Begin()
        {
            _original = SaveService.EditorValidationPath;
            Assert.That(_original, Is.Not.Null.And.Not.Empty);
            _slot = _original + ".prefs-" + System.Guid.NewGuid().ToString("N");
            SaveService.EditorValidationPath = _slot;
            yield return Boot();
        }

        private IEnumerator Boot()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return null;
            yield return null;
            _hud = Object.FindFirstObjectByType<WorldManagementHud>();
            yield return Settle();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            WorldManagementHud.ClearWorldSelection();
            Time.timeScale = 1;
            yield return null;
            if (string.IsNullOrEmpty(_slot)) yield break;
            SaveService.EditorValidationPath = _original;
            HotelPreferences.Load();
            File.Delete(_slot);
            File.Delete(_slot + ".options");
            File.Delete(_slot + ".options.tmp");
        }

        private static IEnumerator Settle()
        {
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private void Tap(string id, string needle = null)
        {
            var button = _hud.GetComponentsInChildren<Button>().Single(b =>
                b.name == id && (needle == null || b.GetComponentInChildren<TMP_Text>().text.Contains(needle)));
            HotelHudPointer.Tap(_hud, button);
        }

        [UnityTest]
        public IEnumerator InPlaceSwitchKeepsPausedVisitAndDoesNotSaveTheHotel()
        {
            Tap("MenuAction", "进入酒店");
            yield return Settle();
            Tap("PlanningPause");
            yield return Settle();
            Tap("OpportunityBar");
            yield return Settle();
            var key = _hud.GetComponentsInChildren<Button>().First(b => b.name.StartsWith("GiveKey"));
            int number = int.Parse(key.name.Substring("GiveKey".Length));
            HotelHudPointer.Tap(_hud, key);
            yield return Settle();
            Tap("SeeGuestRoom");
            yield return Settle();
            var bridge = HotelSimSceneBridge.Instance;
            var sim = bridge.Sim;
            int cash = sim.Cash, due = sim.UnsettledRoomRevenue, minute = sim.Clock.CurrentMinute;
            Assert.That(due, Is.Positive);
            Assert.That(RoomSelection.Selected, Is.EqualTo(number));
            Assert.That(Time.timeScale, Is.Zero);
            var before = File.Exists(_slot) ? File.ReadAllText(_slot) : null;
            Tap("SessionMenu");
            yield return Settle();
            Tap("MenuAction", "Settings");
            yield return Settle();
            Tap("English");
            yield return Settle();
            Assert.That(GameText.UseChinese, Is.False);
            CheckSigns();
            Assert.That(bridge.IsSuspended, Is.True);
            Tap("SettingsBack");
            yield return Settle();
            Tap("MenuAction", "CONTINUE");
            yield return Settle();
            Assert.That(HotelSimSceneBridge.Instance.Sim, Is.SameAs(sim));
            Assert.That(bridge.IsSuspended, Is.False);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(sim.Clock.CurrentMinute, Is.EqualTo(minute));
            Assert.That(sim.Cash, Is.EqualTo(cash));
            Assert.That(sim.UnsettledRoomRevenue, Is.EqualTo(due));
            Assert.That(RoomSelection.Selected, Is.EqualTo(number));
            Assert.That(File.Exists(_slot) ? File.ReadAllText(_slot) : null, Is.EqualTo(before));
            Assert.That(_hud.GetComponentsInChildren<Canvas>().Count(c => c.name == "WorldManagementHUD"), Is.EqualTo(1));
            var floorPicker = _hud.GetComponentsInChildren<Button>().Single(b => b.name == "FloorPicker");
            Assert.That(floorPicker.transform.Find("Label").GetComponent<TMP_Text>().text, Does.Contain("Floors"));
            foreach (var label in _hud.GetComponentsInChildren<TMP_Text>())
                CheckEnglish(label.name, label.text);
        }

        private static void CheckEnglish(string id, string value)
        {
            Assert.That(Regex.IsMatch(value ?? "", @"[\u4e00-\u9fff]"), Is.False, id + " · " + value);
        }

        private static void CheckSigns()
        {
            var world = GameObject.Find("World");
            foreach (var sign in world.GetComponentsInChildren<TextMesh>(true)) CheckEnglish(sign.name, sign.text);
            var studio = world.transform.Find("Floor1/RoomDesignDesk/DesignDeskSign");
            if (studio != null) CheckEnglish("DesignDeskSign", studio.GetComponent<TMP_Text>().text);
            var plaques = world.GetComponentsInChildren<HotelLobbyPlaque>(true);
            Assert.That(plaques.Length, Is.GreaterThan(0));
            foreach (var plaque in plaques)
                CheckEnglish(plaque.name, plaque.GetComponentInChildren<TMP_Text>(true).text);
        }

        [UnityTest]
        public IEnumerator MuteLevelsReducedMotionAndLanguageSurviveSceneReload()
        {
            Tap("MenuAction", "Settings");
            yield return Settle();
            foreach (string id in new[] { "MusicDown", "EffectsDown", "EffectsDown", "EffectsDown", "EffectsDown",
                "Speed2", "LessMotion", "English" })
            {
                Tap(id);
                yield return Settle();
            }
            Assert.That(HotelPreferences.WriteFailed, Is.False);
            Assert.That(File.Exists(_slot + ".options"), Is.True);
            yield return Boot();
            Assert.That(GameText.UseChinese, Is.False);
            Assert.That(HotelPreferences.Music, Is.EqualTo(3));
            Assert.That(HotelPreferences.Effects, Is.Zero);
            Assert.That(HotelPreferences.ReduceMotion, Is.True);
            Assert.That(HotelPreferences.Sensitivity, Is.GreaterThan(1));
            Assert.That(HotelSessionState.Current.soundEnabled, Is.False);
            var audio = Object.FindFirstObjectByType<HotelAudio>().GetComponents<AudioSource>();
            Assert.That(audio.Single(s => s.loop).volume, Is.EqualTo(.055f * .75f).Within(.0001f));
            Assert.That(audio.Single(s => !s.loop).volume, Is.Zero);
            CheckSigns();
            Tap("MenuAction", "Settings");
            yield return Settle();
            Tap("Chinese");
            yield return Settle();
            Tap("EffectsUp");
            yield return Settle();
            Assert.That(HotelSessionState.Current.soundEnabled, Is.True);
            Assert.That(HotelPreferences.Effects, Is.EqualTo(1));
            Assert.That(GameText.UseChinese, Is.True);
        }

        [UnityTest]
        public IEnumerator LegacyMuteSeedsSettingsOnceAndAnotherSlotCannotOverrideThem()
        {
            HotelSessionState.Current.musicEnabled = false;
            HotelPreferences.RestoreAudio();
            Assert.That(HotelPreferences.Music, Is.Zero);
            Assert.That(HotelPreferences.Effects, Is.EqualTo(4));
            HotelPreferences.SetEffects(2);
            HotelPreferences.Language(false);
            HotelSessionState.Current = new HotelPresentationState();
            HotelPreferences.RestoreAudio();
            Assert.That(HotelSessionState.Current.musicEnabled, Is.False);
            Assert.That(HotelPreferences.Effects, Is.EqualTo(2));
            Assert.That(GameText.UseChinese, Is.False);
            yield return null;
        }
    }
}
#endif
