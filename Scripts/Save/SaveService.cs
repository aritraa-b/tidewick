using System;
using System.IO;
using UnityEngine;

namespace Tidewick
{
    /// <summary>
    /// Reads and writes the save file, and keeps the one before it. A file it cannot use is set aside, never deleted. A full
    /// disk or a locked folder never stops the game.
    /// </summary>
    public class SaveService
    {
        const string Older = ".before";

        readonly string _path;

        public SaveService(string path) => _path = path;

        /// <summary>What was wrong at the last Load, in words for the player, or null.</summary>
        public string Problem { get; private set; }

        /// <summary>False when the file could not be written. The old one is still there then.</summary>
        public bool Save(SaveData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                // Write beside the old file first, so a crash cannot leave half a save.
                string temporary = _path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
                if (File.Exists(_path)) File.Replace(temporary, _path, _path + Older);
                else File.Move(temporary, _path);
                return true;
            }
            catch (Exception problem) when (IsAboutFiles(problem))
            {
                Debug.LogWarning($"The game could not be saved. {problem.Message}");
                return false;
            }
        }

        /// <summary>The saved game, or null when there is none that this version can read.</summary>
        public SaveData Load()
        {
            Problem = null;
            try
            {
                if (!File.Exists(_path)) return null;
                if (TryRead(_path, out SaveData data)) return data;
                bool isNewer = data != null && data.Version > SaveData.CurrentVersion;
                MoveAway(_path);
                if (isNewer) Problem = "Your saved game is from a newer Tidewick. It is kept in the save folder.";
                else if (File.Exists(_path + Older) && TryRead(_path + Older, out data))
                {
                    // From now on it is the save, even if the player leaves again at once.
                    File.Copy(_path + Older, _path);
                    Problem = "Your saved game was damaged, so an older one is back. It may miss the last few minutes.";
                    return data;
                }
                else Problem = "Your saved game was damaged and could not be opened. It is kept in the save folder.";
            }
            catch (Exception problem) when (IsAboutFiles(problem))
            {
                Problem = "Your saved game could not be read. Close the game, and see whether something else is using its file.";
            }
            return null;
        }

        /// <summary>Moves the current save out of the way, so that the next start is a new game.</summary>
        /// <returns>False when the files are locked.</returns>
        public bool SetAside()
        {
            try
            {
                MoveAway(_path);
                // Or a damaged new game would bring back the old one.
                MoveAway(_path + Older);
                return true;
            }
            catch (Exception problem) when (IsAboutFiles(problem))
            {
                Debug.LogWarning($"The old game stays where it is. {problem.Message}");
                return false;
            }
        }

        static void MoveAway(string path)
        {
            if (File.Exists(path)) File.Move(path, $"{path}.{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.old");
        }

        /// <param name="data">Null when the file is damaged.</param>
        static bool TryRead(string path, out SaveData data)
        {
            data = null;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            }
            catch (ArgumentException)
            {
                // Not a save at all.
            }
            if (data != null && data.Version < 1) data = null;
            return data != null && data.Version <= SaveData.CurrentVersion;
        }

        static bool IsAboutFiles(Exception problem) => problem is IOException or UnauthorizedAccessException;
    }
}
