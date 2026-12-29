using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.CommandLine;
using System.CommandLine.Binding;
using System.CommandLine.Parsing;
using System.Text.RegularExpressions;

namespace AssetStudio.CLI
{
    public static class CommandLine
    {
        public static void Init(string[] args)
        {
            var rootCommand = RegisterOptions();
            rootCommand.Invoke(args);
        }
        public static RootCommand RegisterOptions()
        {
            var optionsBinder = new OptionsBinder();
            var rootCommand = new RootCommand()
            {
                optionsBinder.Silent,
                optionsBinder.LoggerFlags,
                optionsBinder.TypeFilter,
                optionsBinder.NameFilter,
                optionsBinder.ContainerFilter,
                optionsBinder.GameName,
                optionsBinder.KeyIndex,
                optionsBinder.MapOp,
                optionsBinder.MapType,
                optionsBinder.MapName,
                optionsBinder.UnityVersion,
                optionsBinder.GroupAssetsType,
                optionsBinder.AssetExportType,
                optionsBinder.MergeObjects,
                optionsBinder.Key,
                optionsBinder.AIFile,
                optionsBinder.DummyDllFolder,
                optionsBinder.Input,
                optionsBinder.Output
            };

            //The MCP server is a subcommand, so it runs in this exe and shares the settings and the exporters
            var mcpCommand = new Command("mcp", "Serve the assets as tools over the Model Context Protocol (stdio) instead of exporting.");
            mcpCommand.SetHandler(context =>
            {
                context.ExitCode = Mcp.McpServer.Run();
                return Task.CompletedTask;
            });
            rootCommand.AddCommand(mcpCommand);

            rootCommand.SetHandler(Program.Run, optionsBinder);

            return rootCommand;
        }
    }
    public class Options
    {
        public bool Silent { get; set; }
        public LoggerEvent[] LoggerFlags { get; set; }
        public string[] TypeFilter { get; set; }
        public Regex[] NameFilter { get; set; }
        public Regex[] ContainerFilter { get; set; }
        public string GameName { get; set; }
        public int KeyIndex { get; set; }
        public MapOpType MapOp { get; set; }
        public ExportListType MapType { get; set; }
        public string MapName { get; set; }
        public string UnityVersion { get; set; }
        public AssetGroupOption GroupAssetsType { get; set; }
        public ExportType AssetExportType { get; set; }
        public bool MergeObjects { get; set; }
        public byte Key { get; set; }
        public FileInfo AIFile { get; set; }
        public DirectoryInfo DummyDllFolder { get; set; }
        public FileInfo Input { get; set; }
        public DirectoryInfo Output { get; set; }
    }

    public class OptionsBinder : BinderBase<Options>
    {
        public readonly Option<bool> Silent;
        public readonly Option<LoggerEvent[]> LoggerFlags;
        public readonly Option<string[]> TypeFilter;
        public readonly Option<Regex[]> NameFilter;
        public readonly Option<Regex[]> ContainerFilter;
        public readonly Option<string> GameName;
        public readonly Option<int> KeyIndex;
        public readonly Option<MapOpType> MapOp;
        public readonly Option<ExportListType> MapType;
        public readonly Option<string> MapName;
        public readonly Option<string> UnityVersion;
        public readonly Option<AssetGroupOption> GroupAssetsType;
        public readonly Option<ExportType> AssetExportType;
        public readonly Option<bool> MergeObjects;
        public readonly Option<byte> Key;
        public readonly Option<FileInfo> AIFile;
        public readonly Option<DirectoryInfo> DummyDllFolder;
        public readonly Argument<FileInfo> Input;
        public readonly Argument<DirectoryInfo> Output;

        public OptionsBinder()
        {
            Silent = new Option<bool>("--silent", "Hide log messages.");
            LoggerFlags = new Option<LoggerEvent[]>("--logger_flags", "Flags to control toggle log events.") { AllowMultipleArgumentsPerToken = true, ArgumentHelpName = "Verbose|Debug|Info|etc.." };
            TypeFilter = new Option<string[]>("--types", "Specify unity class type(s)") { AllowMultipleArgumentsPerToken = true, ArgumentHelpName = "Texture2D|Shader:Parse|Sprite:Both|etc.." };
            NameFilter = CreateRegexFilterOption("--names", "Specify name regex filter(s).");
            ContainerFilter = CreateRegexFilterOption("--containers", "Specify container regex filter(s).");
            GameName = new Option<string>("--game", $"Specify Game. Run with an invalid name to list the supported ones.") { IsRequired = true, ArgumentHelpName = "game" };
            KeyIndex = new Option<int>("--key_index", "Specify UnityCN key index.") { ArgumentHelpName = "index" };
            MapOp = new Option<MapOpType>("--map_op", "Specify which map to build. Add Load to export afterwards, or to load an existing AssetMap (All = Both + Load).");
            MapType = new Option<ExportListType>("--map_type", "AssetMap output type.");
            MapName = new Option<string>("--map_name", () => "assets_map", "Specify AssetMap file name or path. The extension follows --map_type, the file is looked up in the output folder then the current directory.");
            UnityVersion = new Option<string>("--unity_version", "Specify Unity version.");
            GroupAssetsType = new Option<AssetGroupOption>("--group_assets", "Specify how exported assets should be grouped.");
            AssetExportType = new Option<ExportType>("--export_type", "Specify how assets should be exported.");
            MergeObjects = new Option<bool>("--merge_objects", "With Convert, export the GameObjects of each file as one model instead of one per GameObject.");
            AIFile = new Option<FileInfo>("--ai_file", "Specify asset_index json file path (to recover GI containers).").LegalFilePathsOnly();
            DummyDllFolder = new Option<DirectoryInfo>("--dummy_dlls", "Specify DummyDll path.").LegalFilePathsOnly();
            Input = new Argument<FileInfo>("input_path", "Input file/folder.").LegalFilePathsOnly();
            Output = new Argument<DirectoryInfo>("output_path", "Output folder.").LegalFilePathsOnly();

            Key = new Option<byte>("--key", result =>
            {
                return ParseKey(result.Tokens.Single().Value);
            }, false, "XOR key to decrypt MiHoYoBinData.");

            NameFilter.AddValidator(RegexFilterValidator);
            ContainerFilter.AddValidator(RegexFilterValidator);
            Key.AddValidator(result =>
            {
                var value = result.Tokens.Single().Value;
                try
                {
                    ParseKey(value);
                }
                catch (Exception e)
                {
                    result.ErrorMessage = "Invalid byte value.\n" + e.Message;
                }
            });

            GameName.FromAmong(GameManager.GetGameNames());

            LoggerFlags.SetDefaultValue(new LoggerEvent[] { LoggerEvent.Debug, LoggerEvent.Info, LoggerEvent.Warning, LoggerEvent.Error });
            GroupAssetsType.SetDefaultValue(AssetGroupOption.ByType);
            AssetExportType.SetDefaultValue(ExportType.Convert);
            MapOp.SetDefaultValue(MapOpType.None);
            MapType.SetDefaultValue(ExportListType.XML);
            KeyIndex.SetDefaultValue(0);
        }
        
        public byte ParseKey(string value)
        {
            if (value.StartsWith("0x"))
            {
                value = value[2..];
                return Convert.ToByte(value, 0x10);
            }
            else
            {
                return byte.Parse(value);
            }
        }

        //A single token that points to an existing file is read as a list file, one regex per line
        private static Option<Regex[]> CreateRegexFilterOption(string name, string description)
        {
            var option = new Option<Regex[]>(name, ParseRegexFilter, false, description + " A file with one regex per line can be passed instead.") { AllowMultipleArgumentsPerToken = true };
            option.AddValidator(RegexFilterValidator);
            return option;
        }

        private static bool IsRegexListFile(SymbolResult result) => result.Tokens.Count == 1 && File.Exists(result.Tokens[0].Value);

        private static Regex[] ParseRegexFilter(ArgumentResult result) =>
            IsRegexListFile(result)
                ? File.ReadLines(result.Tokens[0].Value).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => new Regex(x, RegexOptions.IgnoreCase)).ToArray()
                : result.Tokens.Select(x => new Regex(x.Value, RegexOptions.IgnoreCase)).ToArray();

        public static void RegexFilterValidator(OptionResult result)
        {
            string[] patterns;
            var isListFile = IsRegexListFile(result);
            if (isListFile)
            {
                try
                {
                    patterns = File.ReadLines(result.Tokens[0].Value).ToArray();
                }
                catch (Exception e)
                {
                    result.ErrorMessage = $"Unable to read {result.Tokens[0].Value}.\n" + e.Message;
                    return;
                }
            }
            else
            {
                patterns = result.Tokens.Select(x => x.Value).ToArray();
            }

            for (int i = 0; i < patterns.Length; i++)
            {
                var pattern = patterns[i];
                if (string.IsNullOrWhiteSpace(pattern))
                {
                    if (isListFile)
                    {
                        continue;
                    }

                    result.ErrorMessage = "Empty string.";
                    return;
                }

                try
                {
                    Regex.Match("", pattern, RegexOptions.IgnoreCase);
                }
                catch (ArgumentException e)
                {
                    var location = isListFile ? $"line {i + 1} of {result.Tokens[0].Value}" : pattern;
                    result.ErrorMessage = $"Invalid Regex at {location}.\n" + e.Message;
                    return;
                }
            }
        }

        protected override Options GetBoundValue(BindingContext bindingContext) =>
        new()
        {
            Silent = bindingContext.ParseResult.GetValueForOption(Silent),
            LoggerFlags = bindingContext.ParseResult.GetValueForOption(LoggerFlags),
            TypeFilter = bindingContext.ParseResult.GetValueForOption(TypeFilter),
            NameFilter = bindingContext.ParseResult.GetValueForOption(NameFilter),
            ContainerFilter = bindingContext.ParseResult.GetValueForOption(ContainerFilter),
            GameName = bindingContext.ParseResult.GetValueForOption(GameName),
            KeyIndex = bindingContext.ParseResult.GetValueForOption(KeyIndex),
            MapOp = bindingContext.ParseResult.GetValueForOption(MapOp),
            MapType = bindingContext.ParseResult.GetValueForOption(MapType),
            MapName = bindingContext.ParseResult.GetValueForOption(MapName),
            UnityVersion = bindingContext.ParseResult.GetValueForOption(UnityVersion),
            GroupAssetsType = bindingContext.ParseResult.GetValueForOption(GroupAssetsType),
            AssetExportType = bindingContext.ParseResult.GetValueForOption(AssetExportType),
            MergeObjects = bindingContext.ParseResult.GetValueForOption(MergeObjects),
            Key = bindingContext.ParseResult.GetValueForOption(Key),
            AIFile = bindingContext.ParseResult.GetValueForOption(AIFile),
            DummyDllFolder = bindingContext.ParseResult.GetValueForOption(DummyDllFolder),
            Input = bindingContext.ParseResult.GetValueForArgument(Input),
            Output = bindingContext.ParseResult.GetValueForArgument(Output)
        };
    }
}
