using System;
using System.IO;
using UnityEngine;

namespace NH44.Core
{
    [Serializable]
    public class Nh44SaveEnvelope
    {
        public int schemaVersion = 1;
        public string savedAtUtc;
        public uint day = 1;
        public float minuteOfDay = 995f;
        public string heroEntityId = "char.npc_0";
        public string heroLocationId = "city.keshvara";
        public float heroPosX;
        public float heroPosZ;
        public bool techEnclaveEnabled;
        public bool recessionActive;
    }

    /// <summary>
    /// Versioned local save system with atomic temp-file replacement, backup recovery (.bak),
    /// and corruption handling so an existing save is never silently destroyed.
    /// </summary>
    public static class LocalSaveSystem
    {
        public const int CurrentSchemaVersion = 1;

        public static bool SaveAtomic(string filePath, Nh44SaveEnvelope data, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(filePath) || data == null)
            {
                error = "Invalid save path or null save payload.";
                return false;
            }

            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                data.schemaVersion = CurrentSchemaVersion;
                data.savedAtUtc = DateTime.UtcNow.ToString("O");
                string json = JsonUtility.ToJson(data, true);

                string tmpPath = filePath + ".tmp";
                string bakPath = filePath + ".bak";

                File.WriteAllText(tmpPath, json);

                if (File.Exists(filePath))
                {
                    File.Copy(filePath, bakPath, true);
                    File.Replace(tmpPath, filePath, bakPath);
                }
                else
                {
                    File.Move(tmpPath, filePath);
                }

                Nh44Logger.Info("Persistence", $"Saved schema v{data.schemaVersion} atomically.", data.heroEntityId, filePath);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                Nh44Logger.Error("Persistence", $"Atomic save failed: {e.Message}", data?.heroEntityId, filePath);
                return false;
            }
        }

        public static bool LoadWithRecovery(string filePath, out Nh44SaveEnvelope data, out bool recoveredFromBackup, out string error)
        {
            data = null;
            recoveredFromBackup = false;
            error = null;

            if (TryLoadFile(filePath, out data, out string primaryErr))
                return true;

            string bakPath = filePath + ".bak";
            if (TryLoadFile(bakPath, out data, out string bakErr))
            {
                recoveredFromBackup = true;
                Nh44Logger.Warn("Persistence", $"Primary save failed ({primaryErr}); recovered from backup.", data.heroEntityId, bakPath);
                return true;
            }

            error = $"Primary: {primaryErr}; Backup: {bakErr}";
            return false;
        }

        private static bool TryLoadFile(string path, out Nh44SaveEnvelope data, out string error)
        {
            data = null;
            error = null;
            try
            {
                if (!File.Exists(path))
                {
                    error = "file_not_found";
                    return false;
                }
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    error = "empty_file";
                    return false;
                }
                var parsed = JsonUtility.FromJson<Nh44SaveEnvelope>(json);
                if (parsed == null || parsed.schemaVersion <= 0 || parsed.schemaVersion > CurrentSchemaVersion)
                {
                    error = "invalid_or_unsupported_schema";
                    return false;
                }
                data = parsed;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }
    }
}
