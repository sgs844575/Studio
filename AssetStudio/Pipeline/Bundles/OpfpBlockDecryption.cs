using System;

namespace AssetStudio.Pipeline
{
    //The blocks of the OPFP bundles under some folders are encrypted, the key comes from the path of the file
    public sealed class OpfpBlockDecryption : GameStage
    {
        public override bool HandlesBlock(BundleFile bundle, BlockContext block, ReadOnlySpan<byte> data)
        {
            return block.Compression is CompressionType.Lz4 or CompressionType.Lz4HC;
        }

        public override Span<byte> DecryptBlock(BundleFile bundle, BlockContext block, Span<byte> data)
        {
            OPFPUtils.Decrypt(data, block.Path);
            return data;
        }
    }
}
