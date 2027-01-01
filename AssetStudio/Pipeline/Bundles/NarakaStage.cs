namespace AssetStudio.Pipeline
{
    //The bundles of Naraka have their own signature and name sizes that are off by a fixed amount
    public sealed class NarakaStage : GameStage
    {
        //The signature becomes UnityFS before the version fields are read, the fields themselves are the UnityFS ones
        public override bool ReadBundleHeader(BundleFile bundle, FileReader reader, BundleFile.Header header)
        {
            if (header.signature == "UnityFS" || header.signature == "ENCR")
            {
                return false;
            }
            header.signature = "UnityFS";
            return false;
        }

        public override void FixHeader(BundleFile bundle, BundleFile.Header header)
        {
            header.compressedBlocksInfoSize -= 0xCA;
            header.uncompressedBlocksInfoSize -= 0xCA;
        }
    }
}
