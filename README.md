# Studio

# NOTICE: Project has been temporarily suspended till further notice.

Check out the [original AssetStudio project](https://github.com/Perfare/AssetStudio) for more information.

Note: Requires Internet connection to fetch asset_index jsons.

Game compatibility:
- This fork supports 39 game presets. Use `Normal` for standard Unity files, or select the preset that matches the game when loading its files.
- Preset-specific file preprocessing and bundle container handling run as ordered `GameStage` pipelines in `AssetStudio/Pipeline/`, registered in `GameManager`. Unity class field differences remain in the corresponding `Classes/*.cs` readers.
- The legacy `ImportHelper.Decrypt*` / `Parse*` helpers and `GameTypes` predicates remain available as compatibility entry points for existing core-library consumers.
_____________________________________________________________________________________________________________________________
How to use:

Check the tutorial [here](https://gist.github.com/Modder4869/0f5371f8879607eb95b8e63badca227e) (Thanks to Modder4869 for the tutorial)
_____________________________________________________________________________________________________________________________
CLI Version:
```
Description:

Usage:
  AssetStudio.CLI <input_path> <output_path> [command] [options]

Arguments:
  <input_path>   Input file/folder.
  <output_path>  Output folder.

Options:
  --silent                                            Hide log messages.
  --logger_flags <Verbose|Debug|Info|etc..>           Flags to control toggle log events. [default: Debug|Info|Warning|Error]
  --types <Texture2D|Shader:Parse|Sprite:Both|etc..>  Specify unity class type(s)
  --names <names>                                     Specify name regex filter(s). A file with one regex per line can be passed instead.
  --containers <containers>                           Specify container regex filter(s). A file with one regex per line can be passed instead.
  --game <game> (REQUIRED)                            Specify Game. Run with an invalid name to list the supported ones.
  --key_index <index>                                 Specify UnityCN key index. [default: 0]
  --map_op <All|AssetMap|Both|CABMap|Load|None>       Specify which map to build. Add Load to export afterwards, or to load an existing AssetMap (All = Both + Load). [default: None]
  --map_type <JSON|MessagePack|None|XML>              AssetMap output type. [default: XML]
  --map_name <map_name>                               Specify AssetMap file name or path. The extension follows --map_type, the file is looked up in the output folder then the current directory. [default: assets_map]
  --unity_version <unity_version>                     Specify Unity version.
  --group_assets <ByContainer|BySource|ByType|None>   Specify how exported assets should be grouped. [default: ByType]
  --export_type <Convert|Dump|JSON|Raw>               Specify how assets should be exported. [default: Convert]
  --merge_objects                                     With Convert, export the GameObjects of each file as one model instead of one per GameObject.
  --key <key>                                         XOR key to decrypt MiHoYoBinData.
  --ai_file <ai_file>                                 Specify asset_index json file path (to recover GI containers).
  --dummy_dlls <dummy_dlls>                           Specify DummyDll path.
  --version                                           Show version information
  -?, -h, --help                                      Show help and usage information

Commands:
  mcp  Serve the assets as tools over the Model Context Protocol (stdio) instead of exporting.
```
Notes:
- `--game` takes a preset name; run once with an invalid name to print every supported one.
- `AssetStudio.CLI mcp` runs the same exe as a [Model Context Protocol](https://modelcontextprotocol.io) server on stdio, for AI agents: `list_games`, `load_assets`, `list_assets`, `read_asset` (textures and sprites come back as PNG), `export_assets` and `unload`, one session at a time. Only stdout carries the protocol. The environment variables `STUDIO_MCP_NO_EXPORT=1` (drops `export_assets`), `STUDIO_MCP_OUT_DIR` (base folder of relative `output_dir` paths) and `STUDIO_MCP_LOG` (diagnostics file) configure it.
- `--names` / `--containers` take one or more regexes, or a single path to a text file with one regex per line.
- `--map_op` values:

  | Value | Effect |
  |---|---|
  | `None` | Export only. |
  | `CABMap` | Load the existing CABMap `Maps/<map_name>.bin`. |
  | `CABMap,Load` | Build the CABMap, then export. |
  | `AssetMap` | Build the AssetMap into the output folder. |
  | `AssetMap,Load` | Load an existing AssetMap, then export the assets it lists. |
  | `Both` | Build both maps. |
  | `All` | Build both maps, then export. |

- When loading, `--map_name` gets the extension of every `--map_type` flag and is looked up in the output folder, then in the current directory. A full path can be given instead, its format follows its extension.
- The CLI output folder is its own (`AssetStudio.CLI/bin`), it ships the native libraries and can be distributed on its own.

Examples:
```
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --types Texture2D Sprite AudioClip
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --names "^ui_" "^icon"
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --map_op AssetMap --map_type XML,JSON,MessagePack
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --map_op AssetMap,Load --map_type XML --map_name assets_map
```
_____________________________________________________________________________________________________________________________
NOTES:
```
- in case of any "MeshRenderer/SkinnedMeshRenderer" errors, make sure to enable "Disable Renderer" option in "Export Options" before loading assets.
- in case of need to export models/animators without fetching all animations, make sure to enable "Ignore Controller Anim" option in "Options -> Export Options" before loading assets.
```
_____________________________________________________________________________________________________________________________
Special Thank to:
- Perfare: Original author.
- Khang06: [Project](https://github.com/khang06/genshinblkstuff) for extraction.
- Radioegor146: [Asset-indexes](https://github.com/radioegor146/gi-asset-indexes) for recovered/updated asset_index's.
- Ds5678: [AssetRipper](https://github.com/AssetRipper/AssetRipper)[[discord](https://discord.gg/XqXa53W2Yh)] for information about Asset Formats & Parsing.
- mafaca: [uTinyRipper](https://github.com/mafaca/UtinyRipper) for `YAML` and `AnimationClipConverter`. 
