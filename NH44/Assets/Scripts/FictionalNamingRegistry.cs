using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NH44
{
    /// <summary>
    /// Centralized runtime loader for FICTIONAL_NAMING_REGISTRY.json.
    /// Separates immutable internal entity IDs from public-facing fictional display names
    /// so locations, organizations, currency, and characters can be renamed without
    /// breaking save files, quests, or Blood ABI v1 references.
    /// </summary>
    public static class FictionalNamingRegistry
    {
        [Serializable]
        private class RegistryRoot
        {
            public CurrencyEntry currency;
            public HighwayEntry[] highways;
            public CityEntry[] cities;
            public LandmarkEntry[] landmarks;
            public ProtagonistEntry[] protagonists;
        }

        [Serializable]
        private class CurrencyEntry
        {
            public string internal_id;
            public string display_name;
            public string symbol;
        }

        [Serializable]
        private class HighwayEntry
        {
            public string internal_id;
            public string display_name;
        }

        [Serializable]
        private class CityEntry
        {
            public uint city_id;
            public string internal_id;
            public string display_name;
        }

        [Serializable]
        private class LandmarkEntry
        {
            public uint landmark_id;
            public string internal_id;
            public string display_name;
        }

        [Serializable]
        private class ProtagonistEntry
        {
            public string internal_id;
            public string display_name;
        }

        // Provisional fictional fallback defaults matching FICTIONAL_NAMING_REGISTRY.json
        // so real-world names never leak even if StreamingAssets JSON is unavailable.
        private static readonly string[] FallbackCities =
        {
            "Vayantara", "Arvex District", "Solis Sector",
            "Meruvan South", "Meruvan Crossing", "Dharvanta",
            "Keshvara", "Tirthavara", "Narthaka Junction",
            "Avarnagar", "Avarnagar West", "Velmora"
        };

        private static readonly string[] FallbackLandmarks =
        {
            "Vayantara Ring Plaza", "Meridian Arch", "Vayantara Central Station",
            "Arvex Glass Campus", "Arvex Atrium Hub",
            "Solis Sector 4 Tech Park", "Solis Fringe Anomaly",
            "Meruvan Grain Exchange", "Meruvan South Transit Hub",
            "Crossing Kitchens Row", "Meruvan Toll Gate",
            "Dharvanta Old Ground", "Dharvanta Toll Gate", "Dharvanta Loom Market",
            "Keshvara Central Bazaar", "Keshvara Copper Hearth", "Keshvara Tech Enclave Site",
            "Keshvara South Toll Gate", "Keshvara Reservoir Anomaly",
            "Tirthavara Step Basin", "Sunken Basin Anomaly", "Tirthavara Crossroads",
            "Narthaka Rail Junction", "Narthaka Border Toll", "Narthaka Textile Arcade",
            "Avarnagar Civic Plaza", "Avarnagar Shard Garden", "Avarnagar North Tech Park",
            "Avarnagar West Campus", "Velmora Ridge Anomaly"
        };

        private static bool _loaded;
        private static readonly Dictionary<uint, string> _cityNames = new Dictionary<uint, string>();
        private static readonly Dictionary<uint, string> _landmarkNames = new Dictionary<uint, string>();
        private static string _highwayName = "The Meridian Corridor";
        private static string _currencySymbol = "MC";
        private static string _currencyName = "Meridian Credit";
        private static string _protagonistName = "Arnav Verma";
        private static string _loadedSource = "fallback";

        public static string LoadedSource
        {
            get { EnsureLoaded(); return _loadedSource; }
        }

        public static string HighwayName
        {
            get { EnsureLoaded(); return _highwayName; }
        }

        public static string CurrencySymbol
        {
            get { EnsureLoaded(); return _currencySymbol; }
        }

        public static string CurrencyName
        {
            get { EnsureLoaded(); return _currencyName; }
        }

        public static string ProtagonistName
        {
            get { EnsureLoaded(); return _protagonistName; }
        }

        public static int CityCount => FallbackCities.Length;

        public static void EnsureLoaded(bool forceReload = false)
        {
            if (_loaded && !forceReload) return;
            _loaded = true;
            _cityNames.Clear();
            _landmarkNames.Clear();

            string path = Path.Combine(Application.streamingAssetsPath, "FICTIONAL_NAMING_REGISTRY.json");
            try
            {
                if (!File.Exists(path))
                {
                    _loadedSource = "fallback (json missing)";
                    return;
                }
                string json = File.ReadAllText(path);
                var root = JsonUtility.FromJson<RegistryRoot>(json);
                if (root == null)
                {
                    _loadedSource = "fallback (parse empty)";
                    return;
                }
                if (root.currency != null)
                {
                    if (!string.IsNullOrEmpty(root.currency.symbol)) _currencySymbol = root.currency.symbol;
                    if (!string.IsNullOrEmpty(root.currency.display_name)) _currencyName = root.currency.display_name;
                }
                if (root.highways != null && root.highways.Length > 0 && !string.IsNullOrEmpty(root.highways[0].display_name))
                {
                    _highwayName = root.highways[0].display_name;
                }
                if (root.cities != null)
                {
                    for (int i = 0; i < root.cities.Length; i++)
                    {
                        var c = root.cities[i];
                        if (!string.IsNullOrEmpty(c.display_name))
                            _cityNames[c.city_id] = c.display_name;
                    }
                }
                if (root.landmarks != null)
                {
                    for (int i = 0; i < root.landmarks.Length; i++)
                    {
                        var lm = root.landmarks[i];
                        if (!string.IsNullOrEmpty(lm.display_name))
                            _landmarkNames[lm.landmark_id] = lm.display_name;
                    }
                }
                if (root.protagonists != null && root.protagonists.Length > 0 && !string.IsNullOrEmpty(root.protagonists[0].display_name))
                {
                    _protagonistName = root.protagonists[0].display_name;
                }
                _loadedSource = "StreamingAssets/FICTIONAL_NAMING_REGISTRY.json";
            }
            catch (Exception e)
            {
                _loadedSource = "fallback (error)";
                Debug.LogWarning($"[NH44] Failed to load FICTIONAL_NAMING_REGISTRY.json, using fictional fallbacks: {e.Message}");
            }
        }

        public static string GetCityName(uint cityId)
        {
            EnsureLoaded();
            if (_cityNames.TryGetValue(cityId, out string name))
                return name;
            return cityId < FallbackCities.Length ? FallbackCities[cityId] : $"City_{cityId}";
        }

        public static string GetLandmarkName(uint landmarkId)
        {
            EnsureLoaded();
            if (_landmarkNames.TryGetValue(landmarkId, out string name))
                return name;
            return landmarkId < FallbackLandmarks.Length ? FallbackLandmarks[landmarkId] : $"POI_{landmarkId}";
        }

        public static string FormatCurrency(long amount)
        {
            EnsureLoaded();
            return $"{_currencySymbol} {amount:N0}";
        }
    }
}
