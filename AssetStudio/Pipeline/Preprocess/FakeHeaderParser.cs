using System.IO;

namespace AssetStudio.Pipeline
{
    //Skips the fake UnityFS header some games put in front of the real one
    public sealed class FakeHeaderParser : GameStage
    {
        public override FileReader Preprocess(FileReader reader, Game game) => Parse(reader);

        //The first UnityFS signature is the fake header when a second one follows, otherwise it is the real header
        public static FileReader Parse(FileReader reader)
        {
            Logger.Verbose($"Attempting to parse file {reader.FileName} with fake header");

            var stream = reader.BaseStream;
            var data = reader.ReadBytes(0x1000);
            var idx = data.Search("UnityFS");
            if (idx != -1)
            {
                Logger.Verbose($"Found fake header at offset 0x{idx:X8}");
                var idx2 = data[(idx + 1)..].Search("UnityFS");
                if (idx2 != -1)
                {
                    Logger.Verbose($"Found real header at offset 0x{idx + idx2 + 1:X8}");
                    stream = new OffsetStream(stream, idx + idx2 + 1);
                }
                else
                {
                    Logger.Verbose("Real header was not found, assuming fake header is the real one");
                    stream = new OffsetStream(stream, idx);
                }
            }

            Logger.Verbose("Parsed fake header file successfully !!");
            return new FileReader(reader.FullPath, stream);
        }
    }
}
