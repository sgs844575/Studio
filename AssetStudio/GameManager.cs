using System;
using System.Linq;
using System.Collections.Generic;
using AssetStudio.Pipeline;
using static AssetStudio.Crypto;

namespace AssetStudio
{
    public static class GameManager
    {
        private static Dictionary<int, Game> Games = new Dictionary<int, Game>();
        static GameManager()
        {
            //Keep these explicit stages in sync with GameStageDefaults, which restores them for the legacy public constructors
            int index = 0;
            Games.Add(index++, new(GameType.Normal));
            Games.Add(index++, new Game(GameType.UnityCN, [new UnityCnStage()]));
            Games.Add(index++, new Mhy(GameType.GI, GIMhyShiftRow, GIMhyKey, GIMhyMul, GIExpansionKey, GISBox, GIInitVector, GIInitSeed));
            Games.Add(index++, new Mr0k(GameType.GI_Pack, stages: [new PackDecryption(), new DetectBlockFile()], expansionKey: PackExpansionKey, blockKey: PackBlockKey));
            Games.Add(index++, new Mr0k(GameType.GI_CB1, stages: [new MarkDecryption()]));
            Games.Add(index++, new Blk(GameType.GI_CB2, GI_CBXExpansionKey, initVector: GI_CBXInitVector, initSeed: GI_CBXInitSeed));
            Games.Add(index++, new Blk(GameType.GI_CB3, GI_CBXExpansionKey, initVector: GI_CBXInitVector, initSeed: GI_CBXInitSeed));
            Games.Add(index++, new Mhy(GameType.GI_CB3Pre, GI_CBXMhyShiftRow, GI_CBXMhyKey, GI_CBXMhyMul, GI_CBXExpansionKey, GI_CBXSBox, GI_CBXInitVector, GI_CBXInitSeed));
            Games.Add(index++, new Mr0k(GameType.BH3, stages: [new XorShiftHeaderStage(), new DetectBlockFile()], expansionKey: BH3ExpansionKey, sBox: BH3SBox, initVector: BH3InitVector, blockKey: BH3BlockKey));
            Games.Add(index++, new Mr0k(GameType.BH3Pre, stages: [new XorShiftHeaderStage(), new DetectBlockFile()], expansionKey: PackExpansionKey, blockKey: PackBlockKey));
            Games.Add(index++, new Mr0k(GameType.BH3PrePre, stages: [new XorShiftHeaderStage(lengthSeed: true)], expansionKey: PackExpansionKey, blockKey: PackBlockKey));
            Games.Add(index++, new Mr0k(GameType.SR_CB2, stages: [new StarRailStage()], expansionKey: Mr0kExpansionKey, initVector: Mr0kInitVector, blockKey: Mr0kBlockKey));
            Games.Add(index++, new Mr0k(GameType.SR, stages: [new StarRailStage(), new DetectBlockFile()], expansionKey: Mr0kExpansionKey, initVector: Mr0kInitVector, blockKey: Mr0kBlockKey));
            Games.Add(index++, new Mr0k(GameType.ZZZ_CB1, Mr0kExpansionKey, initVector: Mr0kInitVector, blockKey: Mr0kBlockKey));
            Games.Add(index++, new Mr0k(GameType.TOT, stages: [new DetectBlockFile()], expansionKey: Mr0kExpansionKey, initVector: Mr0kInitVector, blockKey: Mr0kBlockKey, postKey: ToTKey));
            Games.Add(index++, new Game(GameType.Naraka, [new NarakaStage()]));
            Games.Add(index++, new Game(GameType.EnsembleStars, [new EnsembleStarsDecryption()]));
            Games.Add(index++, new Game(GameType.OPFP, [new FakeHeaderParser(), new OpfpBlockDecryption()]));
            Games.Add(index++, new Game(GameType.FakeHeader, [new FakeHeaderParser()]));
            Games.Add(index++, new Game(GameType.FantasyOfWind, [new FantasyOfWindDecryption()]));
            Games.Add(index++, new Game(GameType.ShiningNikki, [new FakeHeaderParser()]));
            Games.Add(index++, new Game(GameType.HelixWaltz2, [new HelixWaltz2Parser()]));
            Games.Add(index++, new Game(GameType.NetEase, [new NetEaseStage()]));
            Games.Add(index++, new Game(GameType.AnchorPanic, [new AnchorPanicDecryption()]));
            Games.Add(index++, new Game(GameType.DreamscapeAlbireo, [new DreamscapeAlbireoDecryption()]));
            Games.Add(index++, new Game(GameType.ImaginaryFest, [new ImaginaryFestDecryption()]));
            Games.Add(index++, new Game(GameType.AliceGearAegis, [new AliceGearAegisDecryption()]));
            Games.Add(index++, new Game(GameType.ProjectSekai, [new ProjectSekaiDecryption()]));
            Games.Add(index++, new Game(GameType.CodenameJump, [new CodenameJumpDecryption()]));
            Games.Add(index++, new Game(GameType.GirlsFrontline, [new GirlsFrontlineDecryption()]));
            Games.Add(index++, new Game(GameType.Reverse1999, [new Reverse1999Decryption()]));
            Games.Add(index++, new Game(GameType.ArknightsEndfield, [new ArknightsEndfieldStage(), new DetectBlockFile()]));
            Games.Add(index++, new Game(GameType.JJKPhantomParade, [new JJKPhantomParadeDecryption()]));
            Games.Add(index++, new Game(GameType.MuvLuvDimensions, [new MuvLuvDimensionsDecryption()]));
            Games.Add(index++, new Game(GameType.PartyAnimals, [new PartyAnimalsDecryption()]));
            Games.Add(index++, new Game(GameType.LoveAndDeepspace, [new LoveAndDeepspaceDecryption()]));
            Games.Add(index++, new Game(GameType.SchoolGirlStrikers, [new SchoolGirlStrikersDecryption()]));
            Games.Add(index++, new Game(GameType.ExAstris, [new ExAstrisStage()]));
            Games.Add(index++, new Game(GameType.PerpetualNovelty, [new PerpetualNoveltyStage()]));
        }
        public static Game GetGame(GameType gameType) => GetGame((int)gameType);
        public static Game GetGame(int index)
        {
            if (!Games.TryGetValue(index, out var format))
            {
                throw new ArgumentException("Invalid format !!");
            }

            return format;
        }

        public static Game GetGame(string name) => Games.FirstOrDefault(x => x.Value.Name == name).Value;
        public static Game[] GetGames() => Games.Values.ToArray();
        public static string[] GetGameNames() => Games.Values.Select(x => x.Name).ToArray();
        public static string SupportedGames() => $"Supported Games:\n{string.Join("\n", Games.Values.Select(x => x.Name))}";
    }

    //A target preset and the stages of its pipeline, the mhy games add the keys of their container encryption in the derived records
    public record Game
    {
        public string Name { get; set; }
        public GameType Type { get; }
        //The stages of the preset's pipeline, the loading runs them in this order
        public IReadOnlyList<GameStage> Stages { get; }

        public Game(GameType type) : this(type, GameStageDefaults.CreateForGame(type)) { }

        internal Game(GameType type, GameStage[] stages)
        {
            Name = type.ToString();
            Type = type;
            Stages = stages ?? [];
        }

        //Stages are behaviour, not part of the identity the Game record had before the pipeline
        public virtual bool Equals(Game other) => other is not null && EqualityContract == other.EqualityContract && Name == other.Name && Type == other.Type;
        public override int GetHashCode() => HashCode.Combine(EqualityContract, Name, Type);

        public sealed override string ToString() => Name;
    }

    public record Mr0k : Game
    {
        public byte[] ExpansionKey { get; }
        public byte[] SBox { get; }
        public byte[] InitVector { get; }
        public byte[] BlockKey { get; }
        public byte[] PostKey { get; }

        //The original constructor is kept for source and binary compatibility
        public Mr0k(GameType type, byte[] expansionKey = null, byte[] sBox = null, byte[] initVector = null, byte[] blockKey = null, byte[] postKey = null)
            : this(type, GameStageDefaults.Create(type), expansionKey, sBox, initVector, blockKey, postKey) { }

        //The Mr0k, Blk and Mhy presets share the compression flags of the mhy games, MhyCompressionStage ends their pipeline
        internal Mr0k(GameType type, GameStage[] stages, byte[] expansionKey = null, byte[] sBox = null, byte[] initVector = null, byte[] blockKey = null, byte[] postKey = null) : base(type, type.IsMhyGroup() ? stages.Then(new MhyCompressionStage()) : stages)
        {
            ExpansionKey = expansionKey ?? Array.Empty<byte>();
            SBox = sBox ?? Array.Empty<byte>();
            InitVector = initVector ?? Array.Empty<byte>();
            BlockKey = blockKey ?? Array.Empty<byte>();
            PostKey = postKey ?? Array.Empty<byte>();
        }
    }

    public record Blk : Game
    {
        public byte[] ExpansionKey { get; }
        public byte[] SBox { get; }
        public byte[] InitVector { get; }
        public ulong InitSeed { get; }

        //The original constructor is kept for source and binary compatibility
        public Blk(GameType type, byte[] expansionKey = null, byte[] sBox = null, byte[] initVector = null, ulong initSeed = 0)
            : this(type, GameStageDefaults.Create(type), expansionKey, sBox, initVector, initSeed) { }

        internal Blk(GameType type, GameStage[] stages, byte[] expansionKey = null, byte[] sBox = null, byte[] initVector = null, ulong initSeed = 0) : base(type, type.IsMhyGroup() ? stages.Then(new MhyCompressionStage()) : stages)
        {
            ExpansionKey = expansionKey ?? Array.Empty<byte>();
            SBox = sBox ?? Array.Empty<byte>();
            InitVector = initVector ?? Array.Empty<byte>();
            InitSeed = initSeed;
        }
    }

    public record Mhy : Blk
    {
        public byte[] MhyShiftRow { get; }
        public byte[] MhyKey { get; }
        public byte[] MhyMul { get; }

        //The original constructor is kept for source and binary compatibility
        public Mhy(GameType type, byte[] mhyShiftRow, byte[] mhyKey, byte[] mhyMul, byte[] expansionKey = null, byte[] sBox = null, byte[] initVector = null, ulong initSeed = 0)
            : this(type, GameStageDefaults.Create(type), mhyShiftRow, mhyKey, mhyMul, expansionKey, sBox, initVector, initSeed) { }

        internal Mhy(GameType type, GameStage[] stages, byte[] mhyShiftRow, byte[] mhyKey, byte[] mhyMul, byte[] expansionKey = null, byte[] sBox = null, byte[] initVector = null, ulong initSeed = 0) : base(type, stages, expansionKey, sBox, initVector, initSeed)
        {
            MhyShiftRow = mhyShiftRow;
            MhyKey = mhyKey;
            MhyMul = mhyMul;
        }
    }

    public enum GameType
    {
        Normal,
        UnityCN,
        GI,
        GI_Pack,
        GI_CB1,
        GI_CB2,
        GI_CB3,
        GI_CB3Pre,
        BH3,
        BH3Pre,
        BH3PrePre,
        ZZZ_CB1,
        SR_CB2,
        SR,
        TOT,
        Naraka,
        EnsembleStars,
        OPFP,
        FakeHeader,
        FantasyOfWind,
        ShiningNikki,
        HelixWaltz2,
        NetEase,
        AnchorPanic,
        DreamscapeAlbireo,
        ImaginaryFest,
        AliceGearAegis,
        ProjectSekai,
        CodenameJump,
        GirlsFrontline,
        Reverse1999,
        ArknightsEndfield,
        JJKPhantomParade,
        MuvLuvDimensions,
        PartyAnimals,
        LoveAndDeepspace,
        SchoolGirlStrikers,
        ExAstris,
        PerpetualNovelty,
    }

    public static class GameTypes
    {
        //The loading-specific predicates stay for source and binary compatibility, the pipeline stages own those decisions now
        public static bool IsNormal(this GameType type) => type == GameType.Normal;
        public static bool IsUnityCN(this GameType type) => type == GameType.UnityCN;
        public static bool IsGI(this GameType type) => type == GameType.GI;
        public static bool IsGIPack(this GameType type) => type == GameType.GI_Pack;
        public static bool IsGICB1(this GameType type) => type == GameType.GI_CB1;
        public static bool IsGICB2(this GameType type) => type == GameType.GI_CB2;
        public static bool IsGICB3(this GameType type) => type == GameType.GI_CB3;
        public static bool IsGICB3Pre(this GameType type) => type == GameType.GI_CB3Pre;
        public static bool IsBH3(this GameType type) => type == GameType.BH3;
        public static bool IsBH3Pre(this GameType type) => type == GameType.BH3Pre;
        public static bool IsBH3PrePre(this GameType type) => type == GameType.BH3PrePre;
        public static bool IsZZZCB1(this GameType type) => type == GameType.ZZZ_CB1;
        public static bool IsSRCB2(this GameType type) => type == GameType.SR_CB2;
        public static bool IsSR(this GameType type) => type == GameType.SR;
        public static bool IsTOT(this GameType type) => type == GameType.TOT;
        public static bool IsNaraka(this GameType type) => type == GameType.Naraka;
        public static bool IsOPFP(this GameType type) => type == GameType.OPFP;
        public static bool IsNetEase(this GameType type) => type == GameType.NetEase;
        public static bool IsArknightsEndfield(this GameType type) => type == GameType.ArknightsEndfield;
        public static bool IsLoveAndDeepspace(this GameType type) => type == GameType.LoveAndDeepspace;
        public static bool IsExAstris(this GameType type) => type == GameType.ExAstris;
        public static bool IsPerpetualNovelty(this GameType type) => type == GameType.PerpetualNovelty;
        public static bool IsGIGroup(this GameType type) => type switch
        {
            GameType.GI or GameType.GI_Pack or GameType.GI_CB1 or GameType.GI_CB2 or GameType.GI_CB3 or GameType.GI_CB3Pre => true,
            _ => false,
        };

        public static bool IsGISubGroup(this GameType type) => type switch
        {
            GameType.GI or GameType.GI_CB2 or GameType.GI_CB3 or GameType.GI_CB3Pre => true,
            _ => false,
        };

        public static bool IsBH3Group(this GameType type) => type switch
        {
            GameType.BH3 or GameType.BH3Pre => true,
            _ => false,
        };

        public static bool IsSRGroup(this GameType type) => type switch
        {
            GameType.SR_CB2 or GameType.SR => true,
            _ => false,
        };

        public static bool IsBlockFile(this GameType type) => type switch
        {
            GameType.BH3 or GameType.BH3Pre or GameType.SR or GameType.GI_Pack or GameType.TOT or GameType.ArknightsEndfield => true,
            _ => false,
        };

        public static bool IsMhyGroup(this GameType type) => type switch
        {
            GameType.GI or GameType.GI_Pack or GameType.GI_CB1 or GameType.GI_CB2 or GameType.GI_CB3 or GameType.GI_CB3Pre or GameType.BH3 or GameType.BH3Pre or GameType.BH3PrePre or GameType.SR_CB2 or GameType.SR or GameType.ZZZ_CB1 or GameType.TOT => true,
            _ => false,
        };
    }
}
