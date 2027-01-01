using System;

namespace AssetStudio.Pipeline
{
    //The compression flags of the mhy games: 6 is an LZ4 wrapped in mr0k and 5 isn't Zstd. Only the Mr0k presets hold the key of mr0k.
    public sealed class MhyCompressionStage : GameStage
    {
        public override Span<byte> DecryptBlocksInfo(BundleFile bundle, Span<byte> blocksInfo, CompressionType compression)
        {
            if (compression == CompressionType.Lz4Mr0k && Mr0kUtils.IsMr0k(blocksInfo))
            {
                Logger.Verbose($"Header encrypted with mr0k, decrypting...");
                return Mr0kUtils.Decrypt(blocksInfo, (Mr0k)bundle.Game).ToArray();
            }
            return blocksInfo;
        }

        public override BlockDecoder GetBlockDecoder(BundleFile bundle, BlockContext block, BlockDecoder decoder)
        {
            if (block.Compression == CompressionType.Lz4Mr0k)
            {
                return BlockDecoder.Lz4;
            }
            if (block.Compression == CompressionType.Zstd)
            {
                return BlockDecoder.Unsupported;
            }
            return decoder;
        }

        public override bool HandlesBlock(BundleFile bundle, BlockContext block, ReadOnlySpan<byte> data)
        {
            return block.Compression == CompressionType.Lz4Mr0k && Mr0kUtils.IsMr0k(data);
        }

        public override Span<byte> DecryptBlock(BundleFile bundle, BlockContext block, Span<byte> data)
        {
            Logger.Verbose($"Block encrypted with mr0k, decrypting...");
            return Mr0kUtils.Decrypt(data, (Mr0k)bundle.Game);
        }
    }
}
