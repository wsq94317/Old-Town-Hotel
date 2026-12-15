#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace OldTownHotel.Tests.PlayMode
{
    [SetUpFixture]
    public sealed class IsolatedHotelTestSession
    {
        private string _directory;
        private HotelScale _previousStart;
        private int _previousSlot;
        [OneTimeSetUp]public void IsolateFromPlayerSaves()
        {
            _previousStart = SaveSlots.DefaultStart;
            _previousSlot = SaveSlots.ActiveSlot;
            // The original regression suite covers the full courtyard and all seven floors.
            // Inn campaign fixtures choose their own starting scale before loading the scene.
            SaveSlots.DefaultStart = HotelScale.Classic;
            SaveSlots.SetActiveSlot(1);
            _directory=Path.Combine(Application.temporaryCachePath,"HotelPlayTests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_directory);
            SaveService.EditorValidationPath=Path.Combine(_directory,"slot.json");SaveSlots.ResetForNewGame();
        }
        [OneTimeTearDown]public void RestorePlayerSaveRouting()
        {
            SaveSlots.DefaultStart = _previousStart;
            SaveSlots.SetActiveSlot(_previousSlot);
            string path=SaveService.EditorValidationPath;SaveService.EditorValidationPath=null;SaveSlots.ResetForNewGame();
            if (_directory == null || !Directory.Exists(_directory)) return;
            if (path == Path.Combine(_directory, "slot.json"))
            {
                File.Delete(path);
                File.Delete(path + ".last-slot");
            }
            if (Directory.GetFileSystemEntries(_directory).Length == 0) Directory.Delete(_directory);
        }
    }
}
#endif
