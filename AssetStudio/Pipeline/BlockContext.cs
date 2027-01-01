namespace AssetStudio.Pipeline
{
    //How the compressed blocks of a bundle are decoded
    public enum BlockDecoder
    {
        None,
        Lzma,
        Lz4,
        Lz4Inv,
        Lz4Lit,
        Zstd,
        Unsupported,
    }

    //A block of a bundle while the block hooks run: its index, its flags, the compression its flags name and the path of the bundle file
    public record BlockContext(int Index, StorageBlockFlags Flags, CompressionType Compression, string Path);
}
