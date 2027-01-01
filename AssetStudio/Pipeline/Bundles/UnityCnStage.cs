using System;

namespace AssetStudio.Pipeline
{
    //UnityCN reads its key info behind the header and decrypts the blocks it marks
    public sealed class UnityCnStage : GameStage
    {
        private const StorageBlockFlags Encrypted = (StorageBlockFlags)0x100;

        public override void AfterReadHeader(BundleFile bundle, FileReader reader)
        {
            Logger.Verbose($"Attempting to decrypt file {reader.FileName} with UnityCN encryption");
            ArchiveFlags mask;

            var version = bundle.ParseVersion();
            //Flag changed it in these versions
            if (version[0] < 2020 || //2020 and earlier
                (version[0] == 2020 && version[1] == 3 && version[2] <= 34) || //2020.3.34 and earlier
                (version[0] == 2021 && version[1] == 3 && version[2] <= 2) || //2021.3.2 and earlier
                (version[0] == 2022 && version[1] == 3 && version[2] <= 1)) //2022.3.1 and earlier
            {
                mask = ArchiveFlags.BlockInfoNeedPaddingAtStart;
                bundle.HasBlockInfoNeedPaddingAtStart = false;
            }
            else
            {
                mask = ArchiveFlags.UnityCNEncryption;
                bundle.HasBlockInfoNeedPaddingAtStart = true;
            }

            Logger.Verbose($"Mask set to {mask}");

            if ((bundle.m_Header.flags & mask) != 0)
            {
                Logger.Verbose($"Encryption flag exist, file is encrypted, attempting to decrypt");
                bundle.UnityCN = new UnityCN(reader);
            }
        }

        public override bool HandlesBlock(BundleFile bundle, BlockContext block, ReadOnlySpan<byte> data)
        {
            return (block.Flags & Encrypted) != 0 && block.Compression is CompressionType.Lz4 or CompressionType.Lz4HC or CompressionType.Lz4Mr0k;
        }

        public override Span<byte> DecryptBlock(BundleFile bundle, BlockContext block, Span<byte> data)
        {
            Logger.Verbose($"Decrypting block with UnityCN...");
            bundle.UnityCN.DecryptBlock(data, data.Length, block.Index);
            return data;
        }
    }
}
