using System;

namespace AssetStudio.Pipeline
{
    //Arknights: Endfield encrypts the first block of a bundle with FairGuard and names an inverted LZ4 with the flag 5
    public sealed class ArknightsEndfieldStage : GameStage
    {
        public override BlockDecoder GetBlockDecoder(BundleFile bundle, BlockContext block, BlockDecoder decoder)
        {
            return block.Compression == CompressionType.Lz4Inv ? BlockDecoder.Lz4Inv : decoder;
        }

        public override bool HandlesBlock(BundleFile bundle, BlockContext block, ReadOnlySpan<byte> data)
        {
            return block.Index == 0 && block.Compression is CompressionType.Lz4 or CompressionType.Lz4HC or CompressionType.Lz4Inv;
        }

        public override Span<byte> DecryptBlock(BundleFile bundle, BlockContext block, Span<byte> data)
        {
            FairGuardUtils.Decrypt(data);
            return data;
        }
    }
}
