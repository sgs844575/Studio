using System;

namespace AssetStudio.Pipeline
{
    //The first block of the NetEase bundles is encrypted, with or without a header of its own depending on the compression
    public sealed class NetEaseStage : GameStage
    {
        public override bool HandlesBlock(BundleFile bundle, BlockContext block, ReadOnlySpan<byte> data)
        {
            return block.Index == 0 && block.Compression is CompressionType.Lzma or CompressionType.Lz4 or CompressionType.Lz4HC;
        }

        public override Span<byte> DecryptBlock(BundleFile bundle, BlockContext block, Span<byte> data)
        {
            if (block.Compression == CompressionType.Lzma)
            {
                NetEaseUtils.DecryptWithoutHeader(data);
            }
            else
            {
                NetEaseUtils.DecryptWithHeader(data);
            }
            return data;
        }
    }
}
