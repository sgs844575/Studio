namespace AssetStudio.Pipeline
{
    //Reads the header the BH3 games encrypt with XORShift, the seed is a key in the header or the length of the file
    public sealed class XorShiftHeaderStage : GameStage
    {
        private readonly bool lengthSeed;

        public XorShiftHeaderStage(bool lengthSeed = false)
        {
            this.lengthSeed = lengthSeed;
        }

        public override bool ReadBundleHeader(BundleFile bundle, FileReader reader, BundleFile.Header header)
        {
            if (header.signature != "UnityFS")
            {
                return false;
            }
            if (lengthSeed)
            {
                Logger.Verbose($"Encrypted bundle header with key {reader.Length}");
                XORShift128.InitSeed((uint)reader.Length);
            }
            else
            {
                var key = reader.ReadUInt32();
                if (key <= 11)
                {
                    reader.Position -= 4;
                    return false;
                }
                Logger.Verbose($"Encrypted bundle header with key {key}");
                XORShift128.InitSeed(key);
            }
            header.version = 6;
            header.unityVersion = "5.x.x";
            header.unityRevision = "2017.4.18f1";
            return true;
        }

        public override bool ReadHeader(BundleFile bundle, FileReader reader, BundleFile.Header header)
        {
            if (!XORShift128.Init)
            {
                return false;
            }
            if (lengthSeed)
            {
                header.uncompressedBlocksInfoSize = reader.ReadUInt32() ^ XORShift128.NextDecryptUInt();
                header.compressedBlocksInfoSize = reader.ReadUInt32() ^ XORShift128.NextDecryptUInt();
                header.flags = (ArchiveFlags)(reader.ReadUInt32() ^ XORShift128.NextDecryptInt());
                header.size = reader.ReadInt64() ^ XORShift128.NextDecryptLong();
                reader.ReadUInt32(); // version
            }
            else
            {
                header.flags = (ArchiveFlags)(reader.ReadUInt32() ^ XORShift128.NextDecryptInt());
                header.size = reader.ReadInt64() ^ XORShift128.NextDecryptLong();
                header.uncompressedBlocksInfoSize = reader.ReadUInt32() ^ XORShift128.NextDecryptUInt();
                header.compressedBlocksInfoSize = reader.ReadUInt32() ^ XORShift128.NextDecryptUInt();
            }
            XORShift128.Init = false;
            Logger.Verbose($"Bundle header decrypted");

            var encUnityVersion = reader.ReadStringToNull();
            var encUnityRevision = reader.ReadStringToNull();
            return true;
        }
    }
}
