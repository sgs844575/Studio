using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using AssetStudio.CLI.Properties;
using static AssetStudio.CLI.Exporter;

namespace AssetStudio.CLI
{
    [Flags]
    public enum MapOpType
    {
        None,
        Load,
        CABMap,
        AssetMap = 4,
        Both = 8,
        All = Both | Load //build both maps, then export; the CABMap and AssetMap flags are not included
    }

    internal static class Studio
    {
        public static Game Game;
        public static bool SkipContainer = false;
        public static AssetsManager assetsManager = new AssetsManager() { ResolveDependencies = false };
        public static AssemblyLoader assemblyLoader = new AssemblyLoader();
        public static List<AssetRecord> exportableAssets = new List<AssetRecord>();

        //A --types entry: a ClassIDType name, optionally followed by :Parse, :Export or :Both
        public static bool TryParseTypeSwitch(string text, out ClassIDType type, out TypeFlag flag)
        {
            type = ClassIDType.UnknownType;
            flag = TypeFlag.Both;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            text = text.Trim();
            if (text.Contains(':'))
            {
                var param = text.Split(':');
                if (param.Length < 2 || !Enum.TryParse(param[1], true, out flag))
                {
                    return false;
                }

                text = param[0];
            }

            return Enum.TryParse(text, true, out type);
        }

        //The --types option: the parse and export switches of the listed types, the other types keep theirs.
        //GameObject and Animator bring the types their export needs along. Returns the listed types as a filter.
        public static ClassIDType[] ApplyTypeFilter(string[] typeFilter)
        {
            if (typeFilter.IsNullOrEmpty())
            {
                return Array.Empty<ClassIDType>();
            }

            var exportTexture2D = false;
            var exportMaterial = false;
            var classTypeFilterList = new List<ClassIDType>();
            for (int i = 0; i < typeFilter.Length; i++)
            {
                if (!TryParseTypeSwitch(typeFilter[i], out var type, out var flag))
                {
                    Logger.Error($"{typeFilter[i]} has invalid format, skipping...");
                    continue;
                }

                if (type == ClassIDType.Texture2D)
                {
                    exportTexture2D = flag.HasFlag(TypeFlag.Export);
                }
                else if (type == ClassIDType.Material)
                {
                    exportMaterial = flag.HasFlag(TypeFlag.Export);
                }

                TypeFlags.SetType(type, flag.HasFlag(TypeFlag.Parse), flag.HasFlag(TypeFlag.Export));

                classTypeFilterList.Add(type);
            }

            var classTypeFilter = classTypeFilterList.ToArray();

            if (ClassIDType.GameObject.CanExport() || ClassIDType.Animator.CanExport())
            {
                TypeFlags.SetType(ClassIDType.Texture2D, true, exportTexture2D);
                if (Settings.Default.exportMaterials)
                {
                    TypeFlags.SetType(ClassIDType.Material, true, exportMaterial);
                }
                if (ClassIDType.GameObject.CanExport())
                {
                    TypeFlags.SetType(ClassIDType.Animator, true, false);
                }
                else if (ClassIDType.Animator.CanExport())
                {
                    TypeFlags.SetType(ClassIDType.GameObject, true, false);
                }
            }

            return classTypeFilter;
        }

        public static int ExtractFolder(string path, string savePath)
        {
            int extractedCount = 0;
            var files = Directory.GetFiles(path, "*.*", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                var file = files[i];
                var fileOriPath = Path.GetDirectoryName(file);
                var fileSavePath = fileOriPath.Replace(path, savePath);
                extractedCount += ExtractFile(file, fileSavePath);
            }
            return extractedCount;
        }

        public static int ExtractFile(string[] fileNames, string savePath)
        {
            int extractedCount = 0;
            for (var i = 0; i < fileNames.Length; i++)
            {
                var fileName = fileNames[i];
                extractedCount += ExtractFile(fileName, savePath);
            }
            return extractedCount;
        }

        public static int ExtractFile(string fileName, string savePath)
        {
            int extractedCount = 0;
            var reader = new FileReader(fileName);
            reader = reader.PreProcessing(Game);
            if (reader.FileType == FileType.BundleFile)
                extractedCount += ExtractBundleFile(reader, savePath);
            else if (reader.FileType == FileType.WebFile)
                extractedCount += ExtractWebDataFile(reader, savePath);
            else if (reader.FileType == FileType.BlkFile)
                extractedCount += ExtractBlkFile(reader, savePath);
            else if (reader.FileType == FileType.BlockFile)
                extractedCount += ExtractBlockFile(reader, savePath);
            else
                reader.Dispose();
            return extractedCount;
        }

        private static int ExtractBundleFile(FileReader reader, string savePath)
        {
            Logger.Info($"Decompressing {reader.FileName} ...");
            try
            {
                var bundleFile = new BundleFile(reader, Game);
                reader.Dispose();
                if (bundleFile.fileList.Count > 0)
                {
                    var extractPath = Path.Combine(savePath, reader.FileName + "_unpacked");
                    return ExtractStreamFile(extractPath, bundleFile.fileList);
                }
            }
            catch (InvalidCastException)
            {
                Logger.Error($"Game type mismatch, Expected {nameof(Mr0k)} but got {Game.Name} ({Game.GetType().Name}) !!");
            }
            return 0;
        }

        private static int ExtractWebDataFile(FileReader reader, string savePath)
        {
            Logger.Info($"Decompressing {reader.FileName} ...");
            var webFile = new WebFile(reader);
            reader.Dispose();
            if (webFile.fileList.Count > 0)
            {
                var extractPath = Path.Combine(savePath, reader.FileName + "_unpacked");
                return ExtractStreamFile(extractPath, webFile.fileList);
            }
            return 0;
        }

        private static int ExtractBlkFile(FileReader reader, string savePath)
        {
            int total = 0;
            Logger.Info($"Decompressing {reader.FileName} ...");
            try
            {
                using var stream = BlkUtils.Decrypt(reader, (Blk)Game);
                do
                {
                    stream.Offset = stream.AbsolutePosition;
                    var dummyPath = Path.Combine(reader.FullPath, stream.AbsolutePosition.ToString("X8"));
                    var subReader = new FileReader(dummyPath, stream, true);
                    var subSavePath = Path.Combine(savePath, reader.FileName + "_unpacked");
                    switch (subReader.FileType)
                    {
                        case FileType.BundleFile:
                            total += ExtractBundleFile(subReader, subSavePath);
                            break;
                        case FileType.MhyFile:
                            total += ExtractMhyFile(subReader, subSavePath);
                            break;
                    }
                } while (stream.Remaining > 0);
            }
            catch (InvalidCastException)
            {
                Logger.Error($"Game type mismatch, Expected {nameof(Blk)} but got {Game.Name} ({Game.GetType().Name}) !!");
            }
            return total;
        }

        private static int ExtractBlockFile(FileReader reader, string savePath)
        {
            int total = 0;
            Logger.Info($"Decompressing {reader.FileName} ...");
            using var stream = new OffsetStream(reader.BaseStream, 0);
            do
            {
                stream.Offset = stream.AbsolutePosition;
                var subSavePath = Path.Combine(savePath, reader.FileName + "_unpacked");
                var dummyPath = Path.Combine(reader.FullPath, stream.AbsolutePosition.ToString("X8"));
                var subReader = new FileReader(dummyPath, stream, true);
                total += ExtractBundleFile(subReader, subSavePath);
            } while (stream.Remaining > 0);
            return total;
        }

        private static int ExtractMhyFile(FileReader reader, string savePath)
        {
            Logger.Info($"Decompressing {reader.FileName} ...");
            try
            {
                var mhy0File = new MhyFile(reader, (Mhy)Game);
                reader.Dispose();
                if (mhy0File.fileList.Count > 0)
                {
                    var extractPath = Path.Combine(savePath, reader.FileName + "_unpacked");
                    return ExtractStreamFile(extractPath, mhy0File.fileList);
                }
            }
            catch (InvalidCastException)
            {
                Logger.Error($"Game type mismatch, Expected {nameof(Mhy)} but got {Game.Name} ({Game.GetType().Name}) !!");
            }
            return 0;
        }

        private static int ExtractStreamFile(string extractPath, List<StreamFile> fileList)
        {
            int extractedCount = 0;
            foreach (var file in fileList)
            {
                var filePath = Path.Combine(extractPath, file.path);
                var fileDirectory = Path.GetDirectoryName(filePath);
                if (!Directory.Exists(fileDirectory))
                {
                    Directory.CreateDirectory(fileDirectory);
                }
                if (!File.Exists(filePath))
                {
                    using (var fileStream = File.Create(filePath))
                    {
                        file.stream.CopyTo(fileStream);
                    }
                    extractedCount += 1;
                }
                file.stream.Dispose();
            }
            return extractedCount;
        }

        public static void BuildAssetData(ClassIDType[] typeFilters, Regex[] nameFilters, Regex[] containerFilters, ref int i)
        {
            var items = AssetEnumerator.Enumerate(assetsManager.assetsFileList, Game, SkipContainer, i).Items;
            i += items.Count;
            exportableAssets.AddRange(items.Where(x =>
            {
                var isMatchRegex = nameFilters.IsNullOrEmpty() || nameFilters.Any(y => y.IsMatch(x.Text));
                var isFilteredType = typeFilters.IsNullOrEmpty() || typeFilters.Contains(x.Type);
                var isContainerMatch = containerFilters.IsNullOrEmpty() || containerFilters.Any(y => y.IsMatch(x.Container));
                return x.Exportable && isMatchRegex && isFilteredType && isContainerMatch;
            }));
        }

        public static void ExportAssets(string savePath, List<AssetRecord> toExportAssets, AssetGroupOption assetGroupOption, ExportType exportType, bool mergeObjects = false)
        {
            int toExportCount = toExportAssets.Count;
            int exportedCount = 0;
            //every GameObject goes into one model per file, its children come with it
            var mergedObjects = mergeObjects && exportType == ExportType.Convert
                ? toExportAssets.Where(x => x.Type == ClassIDType.GameObject).ToArray()
                : null;
            if (mergedObjects is { Length: > 0 })
            {
                if (Exporter.ExportGameObjectMerge(mergedObjects, GetExportPath(savePath, mergedObjects[0], assetGroupOption)))
                {
                    exportedCount += mergedObjects.Length;
                }
            }
            foreach (var asset in toExportAssets)
            {
                if (mergedObjects != null && asset.Type == ClassIDType.GameObject)
                {
                    continue;
                }

                var exportPath = GetExportPath(savePath, asset, assetGroupOption);
                exportPath += Path.DirectorySeparatorChar;
                Logger.Info($"[{exportedCount}/{toExportCount}] Exporting {asset.TypeString}: {asset.Text}");
                try
                {
                    switch (exportType)
                    {
                        case ExportType.Raw:
                            if (ExportRawFile(asset, exportPath))
                            {
                                exportedCount++;
                            }
                            break;
                        case ExportType.Dump:
                            if (ExportDumpFile(asset, exportPath))
                            {
                                exportedCount++;
                            }
                            break;
                        case ExportType.Convert:
                            if (ExportConvertFile(asset, exportPath))
                            {
                                exportedCount++;
                            }
                            break;
                        case ExportType.JSON:
                            if (ExportJSONFile(asset, exportPath))
                            {
                                exportedCount++;
                            }
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error($"Export {asset.Type}:{asset.Text} error\r\n{ex.Message}\r\n{ex.StackTrace}");
                }
            }

            var statusText = exportedCount == 0 ? "Nothing exported." : $"Finished exporting {exportedCount} assets.";

            if (toExportCount > exportedCount)
            {
                statusText += $" {toExportCount - exportedCount} assets skipped (not extractable or files already exist)";
            }

            Logger.Info(statusText);
        }

        //The folder an asset is exported to, without the trailing separator
        private static string GetExportPath(string savePath, AssetRecord asset, AssetGroupOption assetGroupOption)
        {
            switch (assetGroupOption)
            {
                case AssetGroupOption.ByType: //type name
                    return Path.Combine(savePath, asset.TypeString);
                case AssetGroupOption.ByContainer: //container path
                    if (!string.IsNullOrEmpty(asset.Container))
                    {
                        return Path.HasExtension(asset.Container) ? Path.Combine(savePath, Path.GetDirectoryName(asset.Container)) : Path.Combine(savePath, asset.Container);
                    }
                    else
                    {
                        return Path.Combine(savePath, asset.TypeString);
                    }
                case AssetGroupOption.BySource: //source file
                    if (string.IsNullOrEmpty(asset.SourceFile.originalPath))
                    {
                        return Path.Combine(savePath, asset.SourceFile.fileName + "_export");
                    }
                    else
                    {
                        return Path.Combine(savePath, Path.GetFileName(asset.SourceFile.originalPath) + "_export", asset.SourceFile.fileName);
                    }
                default:
                    return savePath;
            }
        }

        public static TypeTree MonoBehaviourToTypeTree(MonoBehaviour m_MonoBehaviour)
        {
            return m_MonoBehaviour.ConvertToTypeTree(assemblyLoader);
        }
    }
}
