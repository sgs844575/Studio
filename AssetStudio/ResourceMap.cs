using System;
using System.Collections.Generic;
using System.IO;

namespace AssetStudio
{
    public static class ResourceMap
    {
        private static AssetMap Instance = new() { GameType = GameType.Normal, AssetEntries = new List<AssetEntry>() };
        public static List<AssetEntry> GetEntries() => Instance.AssetEntries;
        public static void FromFile(string path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                Logger.Info(string.Format("Parsing...."));
                var mapType = AssetsHelper.GetAssetMapType(path);
                if (mapType == ExportListType.None)
                {
                    Logger.Error($"AssetMap was not loaded, unsupported file type {Path.GetExtension(path)}");
                    return;
                }
                try
                {
                    Instance = AssetsHelper.ReadAssetMap(path, mapType);
                }
                catch (Exception e)
                {
                    Logger.Error("AssetMap was not loaded");
                    Console.WriteLine(e.ToString());
                    return;
                }
                Instance.AssetEntries ??= new List<AssetEntry>();
                Logger.Info("Loaded !!");
            }
        }

        public static void Clear()
        {
            Instance.GameType = GameType.Normal;
            Instance.AssetEntries = new List<AssetEntry>();
        }
    }
}
