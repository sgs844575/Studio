using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using static AssetStudio.CLI.Exporter;

namespace AssetStudio.CLI.Mcp
{
    //The tools of the server over one StudioSession. A tool throws ToolException for a mistake of the
    //caller, anything else is reported as an error too, with the exception type.
    internal static class StudioTools
    {
        //All the tools sorted by name, without export_assets when the server runs with STUDIO_MCP_NO_EXPORT
        public static ToolDefinition[] Create(StudioSession session, McpOptions options)
        {
            var tools = new List<ToolDefinition>
            {
                ListGames(),
                LoadAssets(session),
                Unload(session),
                ListAssets(session),
                ReadAsset(session),
                ExportAssets(session, options)
            };
            if (options.NoExport)
                tools.RemoveAll(x => x.Name == "export_assets");

            var sorted = tools.ToArray();
            Array.Sort(sorted, (a, b) => StringComparer.Ordinal.Compare(a.Name, b.Name));
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var tool in sorted)
            {
                if (!names.Add(tool.Name))
                    throw new InvalidOperationException($"Duplicate tool name: {tool.Name}");
            }
            return sorted;
        }

        static ToolDefinition ListGames() => new ToolDefinition(
            "list_games",
            "List the game presets load_assets takes in game, with the UnityCN keys for its key_index. " +
            "Normal is for Unity files that aren't encrypted, every other preset decrypts the bundles of one game.",
            readOnly: true,
            new Schema().Build(),
            (args, token) => ToolResult.Json(StudioSession.ListGames()));

        static ToolDefinition LoadAssets(StudioSession session) => new ToolDefinition(
            "load_assets",
            "Load a Unity game file or a folder of them with a game preset, replacing the loaded session. " +
            "Every object of the files becomes an asset with an id for list_assets, read_asset and export_assets. " +
            "A folder is read recursively and split files are merged, so the folder of the game's data is the usual input. " +
            "Loading a big folder takes a while.",
            readOnly: false,
            new Schema()
                .Req("path", "File or folder to load.")
                .Req("game", "Game preset, see list_games.")
                .Int("key_index", "UnityCN key index, only for the UnityCN preset.", 0)
                .Opt("unity_version", "Force the Unity version (like 2021.3.28f1) when the files carry none.")
                .StrArray("types", "Type switches like the CLI --types: a class name with an optional :Parse, :Export or :Both. Only the listed types change, the rest keeps its defaults. [\"GameObject\", \"Animator\"] makes the models exportable.")
                .Int("bin_key", "XOR key (0-255) to decrypt MiHoYoBinData, for Genshin Impact.", null, 0, 255)
                .Opt("dummy_dlls", "Folder with the DummyDlls, to read the MonoBehaviours of files without a TypeTree.")
                .Opt("ai_file", "The asset_index json of Genshin Impact, to recover the container paths.")
                .Build(),
            (args, token) => ToolResult.Json(session.Load(
                args.GetRequiredString("path"),
                args.GetRequiredString("game"),
                args.GetInt("key_index", 0),
                args.GetString("unity_version"),
                args.GetStringList("types"),
                args.Has("bin_key") ? args.GetInt("bin_key", 0, 0, 255) : (int?)null,
                args.GetString("dummy_dlls"),
                args.GetString("ai_file"),
                token)), openWorld: true);

        static ToolDefinition Unload(StudioSession session) => new ToolDefinition(
            "unload",
            "Release the loaded files, their handles close and the session ends. load_assets does this on its own before loading.",
            readOnly: false,
            new Schema().Build(),
            (args, token) =>
            {
                var path = session.SourcePath;
                session.Unload();
                return ToolResult.Json(new JObject { ["unloaded"] = path });
            });

        static ToolDefinition ListAssets(StudioSession session) => new ToolDefinition(
            "list_assets",
            "List the loaded assets with their ids, filtered by type, name and container regex. " +
            "The list is paged with offset and limit, total is the count after the filters. The ids stay valid until the next load_assets.",
            readOnly: true,
            new Schema()
                .StrArray("types", "Class names to keep, like Texture2D or Sprite. Omit for every type.")
                .Opt("name", "Case insensitive regex on the asset name.")
                .Opt("container", "Case insensitive regex on the container path.")
                .Bool("exportable", "Only the assets export_assets can write. false lists every object, the ones without a conversion included.", true)
                .Int("offset", "Index of the first asset returned.", 0)
                .Int("limit", "How many assets to return at most.", 100, 1, 1000)
                .Build(),
            (args, token) =>
            {
                var selected = session.Select(args.GetStringList("types"), args.GetString("name"), args.GetString("container"), args.GetBool("exportable", true));
                var offset = args.GetInt("offset", 0);
                var limit = args.GetInt("limit", 100, 1, 1000);
                var items = new JArray();
                for (int i = offset; i < selected.Count && i < offset + limit; i++)
                    items.Add(session.Describe(session.Get(selected[i]), selected[i]));
                return ToolResult.Json(new JObject
                {
                    ["path"] = session.SourcePath,
                    ["game"] = session.Game.Name,
                    ["total"] = selected.Count,
                    ["offset"] = offset,
                    ["items"] = items
                });
            });

        static ToolDefinition ReadAsset(StudioSession session) => new ToolDefinition(
            "read_asset",
            "Read one asset inline, no file is written. " +
            "view auto: an image for Texture2D and Sprite, the converted text for TextAsset, Shader, MonoBehaviour, Material and AnimationClip, JSON for the rest. " +
            "text: the converted text as a file export writes it. json: the serialized fields. dump: the TypeTree. " +
            "image: a Texture2D or Sprite as PNG, scaled down to max_size. Text longer than max_chars is cut, continue with offset = nextOffset.",
            readOnly: true,
            new Schema()
                .ReqInt("id", "The asset id from list_assets.", 0)
                .Opt("view", "What to read.", "auto", new[] { "auto", "text", "json", "dump", "image" })
                .Int("offset", "Character offset into the text, 0 to start.", 0)
                .Int("max_chars", "How many characters to return at most.", AssetReader.DefaultMaxChars, 1, AssetReader.MaxMaxChars)
                .Int("max_size", "Longest side of the image in pixels.", AssetReader.DefaultMaxImageSize, 16, 4096)
                .Build(),
            (args, token) =>
            {
                var id = args.GetRequiredInt("id", 0);
                var item = session.Get(id);
                var view = AssetReader.ResolveView(item, args.GetString("view") ?? "auto");
                if (view == "image")
                {
                    var (png, width, height) = AssetReader.ReadImage(item, args.GetInt("max_size", AssetReader.DefaultMaxImageSize, 16, 4096));
                    return ToolResult.Png(png, new JObject { ["id"] = id, ["name"] = item.Text, ["type"] = item.TypeString, ["width"] = width, ["height"] = height, ["mimeType"] = "image/png" });
                }

                var text = AssetReader.ReadText(item, view);
                if (text == null)
                    throw new ToolException(view == "dump"
                        ? $"{item.TypeString} {item.Text} has no TypeTree to dump, the file was built without one. view json shows its fields."
                        : $"{item.TypeString} {item.Text} has no {view} view. A MonoBehaviour without a TypeTree needs its DummyDlls: load_assets again with dummy_dlls.");
                var offset = args.GetInt("offset", 0);
                if (offset > text.Length)
                    offset = text.Length;
                var maxChars = args.GetInt("max_chars", AssetReader.DefaultMaxChars, 1, AssetReader.MaxMaxChars);
                var length = Math.Min(maxChars, text.Length - offset);
                var data = new JObject
                {
                    ["id"] = id,
                    ["name"] = item.Text,
                    ["type"] = item.TypeString,
                    ["view"] = view,
                    ["length"] = text.Length,
                    ["offset"] = offset,
                    ["nextOffset"] = offset + length < text.Length ? offset + length : null,
                    ["truncated"] = offset + length < text.Length
                };
                //Without a TypeTree or the DummyDlls only the header of a MonoBehaviour can be read
                if (item.Asset is MonoBehaviour m_MonoBehaviour && m_MonoBehaviour.serializedType?.m_Type == null && !Studio.assemblyLoader.Loaded)
                    data["note"] = "The file of this MonoBehaviour has no TypeTree and no DummyDlls are loaded, so only its header could be read. load_assets again with dummy_dlls to get its fields.";
                return ToolResult.Json(data, text.Substring(offset, length));
            });

        static ToolDefinition ExportAssets(StudioSession session, McpOptions options) => new ToolDefinition(
            "export_assets",
            "Export assets to a folder with the exporters of the CLI. " +
            "mode convert writes the usual files (PNG textures and sprites, FBX models, WAV audio, shader and text files, JSON of MonoBehaviours and materials), " +
            "raw the object bytes as .dat, dump the TypeTree as .txt, json the serialized fields. " +
            "Select the assets by ids, or by the same filters as list_assets. Files that exist are left alone and count as skipped. Returns the files written.",
            readOnly: false,
            new Schema()
                .IntArray("ids", "Asset ids from list_assets. Omit to select by the filters instead.")
                .StrArray("types", "Class names to keep, like Texture2D or Sprite.")
                .Opt("name", "Case insensitive regex on the asset name.")
                .Opt("container", "Case insensitive regex on the container path.")
                .Req("output_dir", "Folder to write to. A relative path is resolved against out_dir, or the working directory.")
                .Opt("mode", "How to export.", "convert", new[] { "convert", "dump", "json", "raw" })
                .Opt("group", "Sub folders of the export: by type, by container path, by source file, or none.", "type", new[] { "type", "container", "source", "none" })
                .Bool("merge_objects", "With mode convert, export the GameObjects of each file as one model instead of one per GameObject.", false)
                .Build(),
            (args, token) =>
            {
                if (options.NoExport)
                    throw new ToolException("Export is disabled on this server (STUDIO_MCP_NO_EXPORT).");
                session.RequireLoaded();

                var ids = args.GetIntList("ids");
                var selection = ids.Length > 0 ? (IEnumerable<int>)ids : session.Select(args.GetStringList("types"), args.GetString("name"), args.GetString("container"), true);
                var selected = selection.Select(session.Get).ToList();
                if (selected.Count == 0)
                    throw new ToolException("No asset matches. list_assets shows the ids and names of the session.");

                var outputDir = options.ResolveOutputDir(args.GetRequiredString("output_dir"));
                var mode = ParseEnum(args.GetString("mode") ?? "convert", "mode",
                    ("convert", ExportType.Convert), ("dump", ExportType.Dump), ("json", ExportType.JSON), ("raw", ExportType.Raw));
                var group = ParseEnum(args.GetString("group") ?? "type", "group",
                    ("type", AssetGroupOption.ByType), ("container", AssetGroupOption.ByContainer), ("source", AssetGroupOption.BySource), ("none", AssetGroupOption.None));
                Directory.CreateDirectory(outputDir);

                //The exporters don't return the paths: the files written are the ones that appear in the folder
                var before = Snapshot(outputDir);
                var exportable = selected.Where(x => x.Exportable).ToList();
                Studio.ExportAssets(outputDir, exportable, group, mode, args.GetBool("merge_objects", false) && mode == ExportType.Convert);
                var written = Snapshot(outputDir).Where(x => !before.Contains(x)).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();

                var data = new JObject
                {
                    ["outputDir"] = outputDir,
                    ["mode"] = mode.ToString().ToLowerInvariant(),
                    ["selected"] = selected.Count,
                    ["notExportable"] = selected.Count - exportable.Count,
                    ["filesWritten"] = written.Length
                };
                if (written.Length > 0)
                    data["files"] = new JArray(written.Take(MaxFiles));
                if (written.Length > MaxFiles)
                    data["filesTruncated"] = written.Length - MaxFiles;
                return ToolResult.Json(data);
            }, openWorld: true);

        const int MaxFiles = 500;

        static HashSet<string> Snapshot(string dir) =>
            new HashSet<string>(Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(x => Path.GetRelativePath(dir, x)), StringComparer.OrdinalIgnoreCase);

        //A value of an option, one of the lowercase names given with the member it selects
        private static T ParseEnum<T>(string text, string name, params (string Name, T Value)[] values)
        {
            foreach (var (valueName, value) in values)
            {
                if (string.Equals(valueName, text, StringComparison.OrdinalIgnoreCase))
                    return value;
            }
            throw new ToolException($"Invalid {name} '{text}'. Values: {string.Join(", ", values.Select(x => x.Name))}.");
        }
    }
}
