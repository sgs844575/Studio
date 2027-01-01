using System;

namespace AssetStudio.Pipeline
{
    //A step of the pipeline of a game preset. GameManager lists the stages of a preset and the loading runs them in that order at every hook they override, a hook that isn't overridden keeps the behaviour of the standard Unity formats.
    //Stages are reused across files, per-file state belongs in the reader, bundle or block context rather than in stage fields.
    public abstract class GameStage
    {
        //File level, runs before the type of the file is checked again
        public virtual FileReader Preprocess(FileReader reader, Game game) => reader;

        //Bundle level, the header
        //Takes the header of a bundle over before its version fields are read and returns true, or rewrites it in place and returns false to get the fields read the standard way
        public virtual bool ReadBundleHeader(BundleFile bundle, FileReader reader, BundleFile.Header header) => false;
        //Reads the sizes and flags of an encrypted header and returns true, false to read them the standard way
        public virtual bool ReadHeader(BundleFile bundle, FileReader reader, BundleFile.Header header) => false;
        //Whether a header that isn't UnityFS ends with a padding byte
        public virtual bool HasHeaderPadding => true;
        //Adjusts the sizes read from the header
        public virtual void FixHeader(BundleFile bundle, BundleFile.Header header) { }
        //Runs after the header, the reader stands on the blocks info
        public virtual void AfterReadHeader(BundleFile bundle, FileReader reader) { }
        //Whether the blocks info is aligned to 16 bytes before it is read, UnityFS 7 and up aligns it
        public virtual bool AlignsBlocksInfo => true;

        //Bundle level, the blocks info and the blocks
        //Decrypts the compressed blocks info in place and returns the data to decompress, it runs on the LZ4 types
        public virtual Span<byte> DecryptBlocksInfo(BundleFile bundle, Span<byte> blocksInfo, CompressionType compression) => blocksInfo;
        //Names the decoder of a compression flag Unity doesn't define, the flags 4, 5 and 6 mean something else per game
        public virtual BlockDecoder GetBlockDecoder(BundleFile bundle, BlockContext block, BlockDecoder decoder) => decoder;
        //Whether DecryptBlock applies to the block. data is empty for the LZMA blocks because they are streamed, a stage that looks into it has to check the compression first
        public virtual bool HandlesBlock(BundleFile bundle, BlockContext block, ReadOnlySpan<byte> data) => false;
        //Decrypts a compressed block in place and returns the data to decompress
        public virtual Span<byte> DecryptBlock(BundleFile bundle, BlockContext block, Span<byte> data) => data;
    }

    public static class GameStageExtensions
    {
        //The stages followed by one more
        public static GameStage[] Then(this GameStage[] stages, GameStage stage) => stages is null ? [stage] : [.. stages, stage];
    }
}
