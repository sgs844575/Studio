namespace AssetStudio.Pipeline
{
    //Ex Astris names an LZ4 variant with literal runs by the flags 4 and 5
    public sealed class ExAstrisStage : GameStage
    {
        public override BlockDecoder GetBlockDecoder(BundleFile bundle, BlockContext block, BlockDecoder decoder)
        {
            return block.Compression is CompressionType.Lz4Lit4 or CompressionType.Lz4Lit5 ? BlockDecoder.Lz4Lit : decoder;
        }
    }
}
