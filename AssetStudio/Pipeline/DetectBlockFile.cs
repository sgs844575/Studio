using System;

namespace AssetStudio.Pipeline
{
    //Finds the bundle files that hold several bundles one after the other and hands them over as a block file
    public sealed class DetectBlockFile : GameStage
    {
        public override FileReader Preprocess(FileReader reader, Game game)
        {
            if (reader.FileType == FileType.BundleFile)
            {
                reader = Detect(reader);
            }
            return reader;
        }

        //Relabels the bundle as a block file when the size its header names is smaller than the stream
        public static FileReader Detect(FileReader reader)
        {
            Logger.Verbose("File might have multiple bundles !!");
            try
            {
                var signature = reader.ReadStringToNull();
                reader.ReadInt32();
                reader.ReadStringToNull();
                reader.ReadStringToNull();
                var size = reader.ReadInt64();
                if (size != reader.BaseStream.Length)
                {
                    Logger.Verbose($"Found signature {signature}, expected bundle size is 0x{size:X8}, found 0x{reader.BaseStream.Length} instead !!");
                    Logger.Verbose("Loading as block file !!");
                    reader.FileType = FileType.BlockFile;
                }
            }
            catch (Exception) { }
            reader.Position = 0;
            return reader;
        }
    }
}
