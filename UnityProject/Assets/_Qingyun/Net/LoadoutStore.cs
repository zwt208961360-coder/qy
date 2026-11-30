using System;
using System.IO;
using UnityEngine;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    /// <summary>Local library of saved loadouts: JSON file in Application.persistentDataPath (qy_loadouts.json).</summary>
    public static class LoadoutStore
    {
        public const string FileName = "qy_loadouts.json";

        public static string FilePath
        {
            get { return Path.Combine(Application.persistentDataPath, FileName); }
        }

        public static LoadoutLibraryDto Load()
        {
            try
            {
                string p = FilePath;
                if (File.Exists(p))
                {
                    LoadoutLibraryDto lib = JsonUtility.FromJson<LoadoutLibraryDto>(File.ReadAllText(p));
                    if (lib != null && lib.items != null) return lib;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Qingyun.Net] loadout library unreadable: " + e.Message); }
            return new LoadoutLibraryDto();
        }

        public static bool Save(LoadoutLibraryDto lib)
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(lib, true));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[Qingyun.Net] cannot save loadouts: " + e.Message); return false; }
        }
    }
}
