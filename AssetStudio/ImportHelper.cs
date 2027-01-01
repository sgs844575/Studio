using Org.Brotli.Dec;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using AssetStudio.Pipeline;

namespace AssetStudio
{
    public static class ImportHelper
    {
        public static void MergeSplitAssets(string path, bool allDirectories = false)
        {
            Logger.Verbose($"Processing split assets (.splitX) prior to loading files...");
            var splitFiles = Directory.GetFiles(path, "*.split0", allDirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
            Logger.Verbose($"Found {splitFiles.Length} split files, attempting to merge...");
            foreach (var splitFile in splitFiles)
            {
                var destFile = Path.GetFileNameWithoutExtension(splitFile);
                var destPath = Path.GetDirectoryName(splitFile);
                var destFull = Path.Combine(destPath, destFile);
                if (!File.Exists(destFull))
                {
                    var splitParts = Directory.GetFiles(destPath, destFile + ".split*");
                    Logger.Verbose($"Creating {destFull} where split files will be combined");
                    using (var destStream = File.Create(destFull))
                    {
                        for (int i = 0; i < splitParts.Length; i++)
                        {
                            var splitPart = destFull + ".split" + i;
                            using (var sourceStream = File.OpenRead(splitPart))
                            {
                                sourceStream.CopyTo(destStream);
                                Logger.Verbose($"{splitPart} has been combined into {destFull}");
                            }
                        }
                    }
                }
            }
        }

        public static string[] ProcessingSplitFiles(List<string> selectFile)
        {
            Logger.Verbose("Filter out paths that has .split and has the same name");
            var splitFiles = selectFile.Where(x => x.Contains(".split"))
                .Select(x => Path.Combine(Path.GetDirectoryName(x), Path.GetFileNameWithoutExtension(x)))
                .Distinct()
                .ToList();
            selectFile.RemoveAll(x => x.Contains(".split"));
            foreach (var file in splitFiles)
            {
                if (File.Exists(file))
                {
                    selectFile.Add(file);
                }
            }
            return selectFile.Distinct().ToArray();
        }

        public static FileReader DecompressGZip(FileReader reader)
        {
            Logger.Verbose($"Decompressing GZip file {reader.FileName} into memory");
            using (reader)
            {
                var stream = new MemoryStream();
                using (var gs = new GZipStream(reader.BaseStream, CompressionMode.Decompress))
                {
                    gs.CopyTo(stream);
                }
                stream.Position = 0;
                return new FileReader(reader.FullPath, stream);
            }
        }

        public static FileReader DecompressBrotli(FileReader reader)
        {
            Logger.Verbose($"Decompressing Brotli file {reader.FileName} into memory");
            using (reader)
            {
                var stream = new MemoryStream();
                using (var brotliStream = new BrotliInputStream(reader.BaseStream))
                {
                    brotliStream.CopyTo(stream);
                }
                stream.Position = 0;
                return new FileReader(reader.FullPath, stream);
            }
        }

        //Compatibility entry points for callers of the core library, the loading pipeline uses the stages directly
        public static FileReader DecryptPack(FileReader reader, Game game) => new PackDecryption().Preprocess(reader, game);
        public static FileReader DecryptMark(FileReader reader) => new MarkDecryption().Preprocess(reader, null);
        public static FileReader DecryptEnsembleStar(FileReader reader) => new EnsembleStarsDecryption().Preprocess(reader, null);
        public static FileReader ParseFakeHeader(FileReader reader) => FakeHeaderParser.Parse(reader);
        public static FileReader DecryptFantasyOfWind(FileReader reader) => new FantasyOfWindDecryption().Preprocess(reader, null);
        public static FileReader ParseHelixWaltz2(FileReader reader) => new HelixWaltz2Parser().Preprocess(reader, null);
        public static FileReader DecryptAnchorPanic(FileReader reader) => new AnchorPanicDecryption().Preprocess(reader, null);
        public static FileReader DecryptDreamscapeAlbireo(FileReader reader) => new DreamscapeAlbireoDecryption().Preprocess(reader, null);
        public static FileReader DecryptImaginaryFest(FileReader reader) => new ImaginaryFestDecryption().Preprocess(reader, null);
        public static FileReader DecryptAliceGearAegis(FileReader reader) => new AliceGearAegisDecryption().Preprocess(reader, null);
        public static FileReader DecryptProjectSekai(FileReader reader) => new ProjectSekaiDecryption().Preprocess(reader, null);
        public static FileReader DecryptCodenameJump(FileReader reader) => new CodenameJumpDecryption().Preprocess(reader, null);
        public static FileReader DecryptGirlsFrontline(FileReader reader) => new GirlsFrontlineDecryption().Preprocess(reader, null);
        public static FileReader DecryptReverse1999(FileReader reader) => new Reverse1999Decryption().Preprocess(reader, null);
        public static FileReader DecryptJJKPhantomParade(FileReader reader) => new JJKPhantomParadeDecryption().Preprocess(reader, null);
        public static FileReader DecryptMuvLuvDimensions(FileReader reader) => new MuvLuvDimensionsDecryption().Preprocess(reader, null);
        public static FileReader DecryptPartyAnimals(FileReader reader) => new PartyAnimalsDecryption().Preprocess(reader, null);
        public static FileReader DecryptLoveAndDeepspace(FileReader reader) => new LoveAndDeepspaceDecryption().Preprocess(reader, null);
        public static FileReader DecryptSchoolGirlStrikers(FileReader reader) => new SchoolGirlStrikersDecryption().Preprocess(reader, null);
    }
}
