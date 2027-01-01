using System;

namespace AssetStudio.Pipeline
{
    //The LZ4 blocks info of Perpetual Novelty is XORed over its first bytes with its second byte
    public sealed class PerpetualNoveltyStage : GameStage
    {
        public override Span<byte> DecryptBlocksInfo(BundleFile bundle, Span<byte> blocksInfo, CompressionType compression)
        {
            var key = blocksInfo[1];
            for (int j = 0; j < Math.Min(0x32, blocksInfo.Length); j++)
            {
                blocksInfo[j] ^= key;
            }
            return blocksInfo;
        }
    }
}
