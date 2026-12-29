using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using AssetStudio.CLI.Properties;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AssetStudio.CLI.Mcp
{
    //The files loaded by the MCP server: the game preset, the path and every object of the files as an
    //AssetRecord. The position of a record in the list is the id the tools take. There is one session at
    //a time, the state it uses is static (the AssetsManager, TypeFlags, the keys).
    internal sealed class StudioSession
    {
        readonly McpLogger logger;
        List<AssetRecord> items = new List<AssetRecord>();

        public Game Game { get; private set; }
        public string SourcePath { get; private set; }
        public string ProductName { get; private set; }
        public bool IsLoaded => Game != null;

        public StudioSession(McpLogger logger) => this.logger = logger;

        public void RequireLoaded()
        {
            if (!IsLoaded)
                throw new ToolException("Nothing is loaded. Call load_assets first.");
        }

        public AssetRecord Get(int id)
        {
            RequireLoaded();
            if (id < 0 || id >= items.Count)
                throw new ToolException($"There is no asset with id {id}. The ids of this session go from 0 to {items.Count - 1}, list_assets returns them.");
            return items[id];
        }

        public static JObject ListGames()
        {
            var games = new JArray();
            foreach (var name in GameManager.GetGameNames())
                games.Add(name);

            //The key table is read from Keys.json next to the exe, only the names leave the process
            var keys = new JArray();
            var entries = UnityCNManager.GetEntries();
            for (int i = 0; i < entries.Length; i++)
                keys.Add($"{i}: {entries[i].Name}");

            return new JObject
            {
                ["games"] = games,
                ["unityCNKeys"] = keys,
                ["note"] = "Normal is for Unity files that aren't encrypted. The other presets decrypt the bundles of one game, pick the one matching the files. " +
                           "UnityCN files need one of unityCNKeys as load_assets key_index."
            };
        }

        //Loads a file or a folder in place of the previous session and returns its summary
        public JObject Load(string path, string gameName, int keyIndex, string unityVersion, string[] types, int? binKey, string dummyDllFolder, string aiFile, CancellationToken token)
        {
            Unload();

            if (string.IsNullOrWhiteSpace(path))
                throw new ToolException("Missing required argument 'path'");
            path = Path.GetFullPath(path);
            if (!File.Exists(path) && !Directory.Exists(path))
                throw new ToolException($"Path not found: {path}");

            var game = string.IsNullOrWhiteSpace(gameName) ? null : GameManager.GetGame(gameName);
            if (game == null)
                throw new ToolException($"Unknown game '{gameName}'. Supported games: {string.Join(", ", GameManager.GetGameNames())}");
            foreach (var type in types)
            {
                if (!Studio.TryParseTypeSwitch(type, out _, out _))
                    throw new ToolException($"Invalid type switch '{type}'. Use a class name like Texture2D, optionally followed by :Parse, :Export or :Both.");
            }

            if (game.Type.IsUnityCN())
            {
                if (!UnityCNManager.TryGetEntry(keyIndex, out var unityCN))
                    throw new ToolException($"Invalid UnityCN key index {keyIndex}. Available keys:\n{UnityCNManager.ToString()}");
                UnityCN.SetKey(unityCN);
            }

            Studio.Game = game;
            AssetsHelper.Minimal = Settings.Default.minimalAssetMap;
            AssetsHelper.SetUnityVersion(unityVersion);
            TypeFlags.SetTypes(JsonConvert.DeserializeObject<Dictionary<ClassIDType, (bool, bool)>>(Settings.Default.types));
            Studio.ApplyTypeFilter(types);

            var manager = Studio.assetsManager;
            manager.Silent = false;
            manager.Game = game;
            manager.SpecifyUnityVersion = unityVersion;
            if (binKey.HasValue)
            {
                MiHoYoBinData.Encrypted = true;
                MiHoYoBinData.Key = unchecked((byte)binKey.Value);
            }
            if (aiFile != null && game.Type.IsGISubGroup())
                ResourceIndex.FromFile(aiFile);
            if (dummyDllFolder != null)
                Studio.assemblyLoader.Load(dummyDllFolder);

            var stopwatch = Stopwatch.StartNew();
            try
            {
                //A cancelled call stops the loading between the files and between the objects
                using (token.Register(() => manager.tokenSource.Cancel()))
                {
                    if (Directory.Exists(path))
                        manager.LoadFolder(path);
                    else
                        manager.LoadFiles(path);
                    token.ThrowIfCancellationRequested();
                    var list = AssetEnumerator.Enumerate(manager.assetsFileList, game, false, 0, token);
                    items = list.Items;
                    ProductName = list.ProductName;
                }
            }
            catch
            {
                Unload();
                throw;
            }

            Game = game;
            SourcePath = path;
            return Summary(stopwatch.ElapsedMilliseconds);
        }

        //Releases the files of the session, the records become invalid
        public void Unload()
        {
            items = new List<AssetRecord>();
            Game = null;
            SourcePath = null;
            ProductName = null;
            Studio.exportableAssets.Clear();
            Studio.assetsManager.Clear();
            AssetsHelper.Clear();
            ResourceIndex.Clear();
            Studio.assemblyLoader.Clear();
            MiHoYoBinData.Encrypted = false;
        }

        //The ids of the records matching the filters, in the order of the session. Invalid types and regexes
        //throw, so do unknown ones
        public List<int> Select(string[] types, string name, string container, bool exportableOnly)
        {
            RequireLoaded();

            HashSet<ClassIDType> typeSet = null;
            if (types.Length > 0)
            {
                typeSet = new HashSet<ClassIDType>();
                foreach (var text in types)
                {
                    if (!Studio.TryParseTypeSwitch(text, out var type, out _) || !Enum.IsDefined(typeof(ClassIDType), type))
                        throw new ToolException($"Unknown type '{text}'. Types: {string.Join(", ", Enum.GetNames(typeof(ClassIDType)))}");
                    typeSet.Add(type);
                }
            }

            var nameRegex = CreateRegex("name", name);
            var containerRegex = CreateRegex("container", container);
            var ids = new List<int>();
            for (int i = 0; i < items.Count; i++)
            {
                var x = items[i];
                if ((typeSet == null || typeSet.Contains(x.Type)) &&
                    (nameRegex == null || nameRegex.IsMatch(x.Text)) &&
                    (containerRegex == null || containerRegex.IsMatch(x.Container)) &&
                    (x.Exportable || !exportableOnly))
                    ids.Add(i);
            }
            return ids;
        }

        public JObject Describe(AssetRecord item, int id)
        {
            return new JObject
            {
                ["id"] = id,
                ["name"] = item.Text,
                ["type"] = item.TypeString,
                ["container"] = item.Container,
                ["sourceFile"] = string.IsNullOrEmpty(item.SourceFile.originalPath) ? item.SourceFile.fileName : Path.GetFileName(item.SourceFile.originalPath),
                ["pathId"] = item.m_PathID,
                ["size"] = item.FullSize,
                ["exportable"] = item.Exportable
            };
        }

        private JObject Summary(long durationMs)
        {
            var byType = new JObject();
            foreach (var group in items.GroupBy(x => x.Type).OrderByDescending(x => x.Count()))
                byType[group.Key.ToString()] = group.Count();

            var files = Studio.assetsManager.assetsFileList;
            var result = new JObject
            {
                ["path"] = SourcePath,
                ["game"] = Game.Name,
                ["unityVersion"] = files.Count > 0 ? files[0].unityVersion : null,
                ["files"] = files.Count,
                ["objects"] = items.Count,
                ["exportable"] = items.Count(x => x.Exportable),
                ["byType"] = byType,
                ["durationMs"] = durationMs
            };
            if (!string.IsNullOrEmpty(ProductName))
                result["productName"] = ProductName;
            if (files.Count == 0)
                result["note"] = "No Unity files were found. Check the path and the game preset (list_games): files a preset can't decrypt are skipped without an error.";
            return result;
        }

        private static Regex CreateRegex(string argument, string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                return null;
            try
            {
                //The timeout keeps a pattern with heavy backtracking from hanging the server
                return new Regex(pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(5));
            }
            catch (ArgumentException e)
            {
                throw new ToolException($"Invalid regex in '{argument}': {e.Message}");
            }
        }
    }
}
