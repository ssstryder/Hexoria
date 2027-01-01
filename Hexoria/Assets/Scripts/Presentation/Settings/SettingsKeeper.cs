using System;
using System.IO;
using Hexoria.Data;
using UnityEngine;

namespace Hexoria.Presentation.Settings
{
    /// <summary>Holds the settings, remembers them in a file and tells everyone when one changes.</summary>
    [DefaultExecutionOrder(-100)] // others read the values when they start
    public sealed class SettingsKeeper : MonoBehaviour
    {
        // Dragging a slider changes a value many times a second. The file is written once it has settled.
        private const float SaveDelay = 0.5f;

        private string _file;
        private float _saveAt = -1f;

        public GameSettings Values { get; private set; } = new GameSettings();
        public event Action Changed;

        private void Awake() => UseFile(Path.Combine(Application.persistentDataPath, "settings.json"));

        /// <summary>Reads another file and saves there from now on. Tests use it to leave the player's own settings alone.</summary>
        public void UseFile(string path)
        {
            Save();
            _file = path;
            Values = Read(path);
            Lang.Set(Values.Language);
            Changed?.Invoke();
        }

        public void Change(Action<GameSettings> change)
        {
            change(Values);
            Values.Repair();
            _saveAt = Time.realtimeSinceStartup + SaveDelay;
            Lang.Set(Values.Language);
            Changed?.Invoke();
        }

        public void Reset()
        {
            Values = new GameSettings();
            Change(_ => { });
        }

        private static GameSettings Read(string path)
        {
            GameSettings settings = null;
            try
            {
                if (File.Exists(path)) settings = JsonUtility.FromJson<GameSettings>(File.ReadAllText(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning($"[Hexoria] The settings could not be read, so the usual ones apply. {e.Message}");
            }
            settings ??= new GameSettings();
            settings.Repair();
            return settings;
        }

        /// <summary>Writes a change that is still waiting.</summary>
        public void Save()
        {
            if (_saveAt < 0f) return;
            _saveAt = -1f;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file) ?? ".");
                // First a new file, then the swap: a crash in between cannot leave half a file.
                string fresh = _file + ".new";
                File.WriteAllText(fresh, JsonUtility.ToJson(Values, true));
                if (File.Exists(_file)) File.Delete(_file);
                File.Move(fresh, _file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Hexoria] The settings could not be saved. {e.Message}");
            }
        }

        private void Update()
        {
            if (_saveAt >= 0f && Time.realtimeSinceStartup >= _saveAt) Save();
        }

        private void OnDisable() => Save();
        private void OnApplicationQuit() => Save();
    }
}
