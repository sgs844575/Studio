# Studio

Studio is a fork of [Perfare/AssetStudio](https://github.com/Perfare/AssetStudio) for browsing, unpacking and exporting Unity game assets. It extends the original tool with 39 game presets, a WinForms GUI, a command-line frontend and an MCP server for AI agents.

The presets cover private bundle encryption, custom container layouts and game-specific serialization differences. Preset-specific file preprocessing and bundle handling are implemented as ordered pipelines, while the core asset model and exporters remain shared by every frontend.

- Original project: [Perfare/AssetStudio](https://github.com/Perfare/AssetStudio)
- Upstream fork: [RazTools/Studio](https://github.com/RazTools/Studio)
- Current repository: [sgs844575/Studio](https://github.com/sgs844575/Studio)
- Builds: [GitHub Releases](https://github.com/sgs844575/Studio/releases)
- License: [MIT](LICENSE)

## Features

- Load Unity serialized files, bundles, block files, `blk` files, MHY files, web files, ZIP/GZip/Brotli archives and split assets.
- Browse assets through a scene tree, filter by type/name/container and preview supported resources in the GUI.
- Export models, textures, sprites, audio, shaders, animation clips, meshes, fonts, text and raw asset data.
- Build and load binary CABMap indexes and AssetMap indexes in XML, JSON or MessagePack formats.
- Run the same loading and export pipeline from the CLI or over MCP.
- Recover GI container paths from an `asset_index` JSON.
- Read `MonoBehaviour` data without a TypeTree by supplying DummyDlls.

## Supported game presets

Use `Normal` for standard, unencrypted Unity files. For a game with private encryption or layout changes, select the preset that matches the files.

```text
Normal
UnityCN
GI
GI_Pack
GI_CB1
GI_CB2
GI_CB3
GI_CB3Pre
BH3
BH3Pre
BH3PrePre
ZZZ_CB1
SR_CB2
SR
TOT
Naraka
EnsembleStars
OPFP
FakeHeader
FantasyOfWind
ShiningNikki
HelixWaltz2
NetEase
AnchorPanic
DreamscapeAlbireo
ImaginaryFest
AliceGearAegis
ProjectSekai
CodenameJump
GirlsFrontline
Reverse1999
ArknightsEndfield
JJKPhantomParade
MuvLuvDimensions
PartyAnimals
LoveAndDeepspace
SchoolGirlStrikers
ExAstris
PerpetualNovelty
```

Preset-specific notes:

- `UnityCN` also needs a key index (`--key_index` in the CLI, `key_index` in MCP).
- GI presets can use `--ai_file` / `ai_file` to recover container paths from an asset index.
- `--key` / `bin_key` is the XOR key used by `MiHoYoBinData`.
- A `Game type mismatch` message means the selected preset does not match the file; it is not a parser defect.
- Preset order is part of the saved GUI settings. New presets must be appended, never inserted or renamed.

## Requirements

- Windows 10/11 for the GUI and the bundled native dependencies.
- .NET SDK 11.0.x to build (`global.json` selects the SDK version band).
- .NET 11 runtime to run the CLI.
- .NET 11 Desktop Runtime to run the GUI.
- Internet access is only needed when fetching GI asset-index data.

The repository includes precompiled native libraries. Rebuilding `AssetStudio.FBXNative` additionally requires Visual Studio 2022 with the C++ workload and Autodesk FBX SDK 2020.3.2.

## Build and run

Run these commands from the repository root:

```bash
dotnet build AssetStudio.GUI -c Release
dotnet build AssetStudio.CLI -c Release

dotnet run --project AssetStudio.GUI
dotnet run --project AssetStudio.CLI -- --help
```

The two frontends have separate output directories and can be published independently:

```bash
dotnet publish AssetStudio.GUI -c Release
dotnet publish AssetStudio.CLI -c Release
```

To keep build output outside the repository:

```bash
dotnet build AssetStudio.CLI -c Release --artifacts-path D:\StudioBuild
```

## GUI

The WinForms frontend provides:

- A scene tree and asset list with type, name and container filters.
- Preview for textures, sprites, audio, shaders, text, meshes and supported models.
- Per-type parse/export switches and texture/FBX export options.
- AssetMap browsing and filtered loading/export.
- CABMap/AssetMap building and direct extraction.

When a renderer cannot be parsed, try disabling the `Renderer` parse option in **Export Options** before loading the files. To export models without fetching all animations, enable **Ignore Controller Anim** in **Options → Export Options**.

## CLI

```text
AssetStudio.CLI <input_path> <output_path> [command] [options]
```

- `input_path`: a file or folder; folders are read recursively.
- `output_path`: destination folder.
- `command`: optional; `mcp` starts the MCP server instead of exporting.

Current `--help` output:

```text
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

### Type switches

`--types` accepts Unity class names with an optional switch:

- `Texture2D` — use the default parse/export behavior.
- `Texture2D:Parse` — parse only.
- `Texture2D:Export` — export only.
- `Texture2D:Both` — parse and export.

Only the listed types change; all other types keep their defaults.

### Map operations

| `--map_op` | Effect |
|---|---|
| `None` | Export only. |
| `CABMap` | Load the existing CABMap `Maps/<map_name>.bin`. |
| `CABMap,Load` | Build the CABMap, then export. |
| `AssetMap` | Build the AssetMap into the output folder. |
| `AssetMap,Load` | Load an existing AssetMap, then export the assets it lists. |
| `Both` | Build both maps. |
| `All` | Build both maps, then export. |

`--map_type` accepts `XML`, `JSON`, `MessagePack`, or a comma-separated combination. When loading, `--map_name` gets the extension of every selected map type and is looked up in the output folder, then in the current directory. A full path can also be supplied.

### Examples

```bash
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --types Texture2D Sprite AudioClip
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --names "^ui_" "^icon"
AssetStudio.CLI "C:\Game" "D:\Export" --game GI --ai_file "C:\asset_index.json"
AssetStudio.CLI "C:\Game" "D:\Export" --game UnityCN --key_index 0
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --map_op AssetMap --map_type XML,JSON,MessagePack
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --map_op AssetMap,Load --map_type XML --map_name assets_map
AssetStudio.CLI "C:\Game" "D:\Export" --game Normal --merge_objects --types GameObject Animator
```

## MCP server

`AssetStudio.CLI mcp` runs the same executable as a [Model Context Protocol](https://modelcontextprotocol.io) server over stdio. Only stdout carries protocol messages; diagnostics go to stderr or the configured log file.

```bash
AssetStudio.CLI mcp
```

The server exposes six tools:

| Tool | Purpose |
|---|---|
| `list_games` | List game presets and UnityCN key names. |
| `load_assets` | Load a file or folder and replace the current session. |
| `list_assets` | List loaded assets with their session IDs and filters. |
| `read_asset` | Read text, JSON, TypeTree dumps or image previews. |
| `export_assets` | Export selected assets to a folder. |
| `unload` | Release loaded files and end the session. |

Tool calls are serial because the underlying loader uses process-wide state. `load_assets` automatically unloads the previous session.

Environment variables:

| Variable | Effect |
|---|---|
| `STUDIO_MCP_NO_EXPORT=1` | Remove the `export_assets` tool. |
| `STUDIO_MCP_OUT_DIR` | Base folder for relative `output_dir` paths. |
| `STUDIO_MCP_LOG` | Diagnostics log file. |

## Export formats

`--export_type` selects the export mode:

| Mode | Output |
|---|---|
| `Convert` | Convert supported assets to their normal interchange format; other types fall back to raw bytes. |
| `Dump` | TypeTree text dump. |
| `JSON` | Serialized object JSON. |
| `Raw` | Original object bytes. |

Common `Convert` outputs:

| Asset | Format |
|---|---|
| `GameObject` / `Animator` | FBX, optionally with material JSON |
| `Texture2D` / `Sprite` | PNG, JPEG, WebP, BMP or TGA, depending on settings |
| `AudioClip` | WAV, or raw data when the format is unsupported |
| `AnimationClip` | YAML `.anim` |
| `Mesh` | OBJ |
| `Shader` | Shader text |
| `Material` / `MonoBehaviour` | JSON |
| `TextAsset` | Text |
| `MiHoYoBinData` | Text, JSON or binary |
| `Font` | TTF or OTF |
| `VideoClip` | Original video data |
| `MovieTexture` | OGV |

## Pipeline architecture

Game-specific compatibility is split into two layers:

1. **Pipeline stages** — `AssetStudio/Pipeline/`
   - `Preprocess/`: file-level decryption and fake-header handling.
   - `Bundles/`: bundle headers, blocks info, block decryption and compression-flag differences.
   - `GameStage` defines the hook points; `GameManager` registers each preset's stages in execution order.
   - `GameStageDefaults` restores the same defaults for legacy public constructors.
2. **Class field readers** — `AssetStudio/Classes/`
   - Unity-version and game-specific field layout differences remain next to the fields they affect.

`FileReader.PreProcessing` and `BundleFile` contain no preset-specific branches; they only invoke the registered hooks. The old `ImportHelper.Decrypt*` / `Parse*` methods and loading-related `GameTypes` predicates remain as compatibility entry points for existing core-library consumers.

## Project layout

| Path | Responsibility |
|---|---|
| `AssetStudio/` | Core loader, containers, serialization, object model, game presets and pipeline stages |
| `AssetStudio.Utility/` | Texture, model, audio, shader, animation and MonoBehaviour conversion |
| `AssetStudio.FBXWrapper/` | Managed FBX exporter wrapper |
| `AssetStudio.PInvoke/` | Native library loading |
| `AssetStudio.FBXNative/` | C++ FBX SDK exporter |
| `AssetStudio.GUI/` | WinForms frontend |
| `AssetStudio.CLI/` | CLI and MCP frontend |

Dependencies flow from the frontends through `AssetStudio.Utility` and the FBX wrappers into `AssetStudio`. The core library does not depend on either frontend.

## Known limitations

- The project has no automated test suite. Parser changes must be validated against real game files.
- Some Unity types have no converter and are exported as raw data.
- Zero-sized textures, including runtime-generated font atlases, have no image to export; `Raw` and `JSON` may still work.
- `UnityArchive` files and standalone `Blb`/`ENCR` containers are not currently supported.
- Some game-specific layouts remain unsupported; the affected object is logged and skipped rather than parsed with a shifted stream position.
- FBX output is not byte-for-byte deterministic because the FBX SDK writes new timestamps and IDs on every export.
- The CLI prints runtime errors but may still exit with code 0.

## Credits

- [Perfare](https://github.com/Perfare): original AssetStudio author.
- [RazTools](https://github.com/RazTools/Studio): fork maintainers and contributors.
- [Khang06](https://github.com/khang06/genshinblkstuff): extraction research.
- [Radioegor146](https://github.com/radioegor146/gi-asset-indexes): recovered and updated asset indexes.
- [Ds5678](https://github.com/AssetRipper/AssetRipper): asset format and parsing information.
- [mafaca](https://github.com/mafaca/UtinyRipper): YAML and `AnimationClipConverter`.
