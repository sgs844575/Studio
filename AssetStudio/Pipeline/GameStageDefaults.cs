namespace AssetStudio.Pipeline
{
    //Default stages for the legacy public constructors, keep in sync with the presets registered in GameManager
    internal static class GameStageDefaults
    {
        public static GameStage[] Create(GameType type) => type switch
        {
            GameType.UnityCN => [new UnityCnStage()],
            GameType.GI_Pack => [new PackDecryption(), new DetectBlockFile()],
            GameType.GI_CB1 => [new MarkDecryption()],
            GameType.BH3 => [new XorShiftHeaderStage(), new DetectBlockFile()],
            GameType.BH3Pre => [new XorShiftHeaderStage(), new DetectBlockFile()],
            GameType.BH3PrePre => [new XorShiftHeaderStage(lengthSeed: true)],
            GameType.SR_CB2 => [new StarRailStage()],
            GameType.SR => [new StarRailStage(), new DetectBlockFile()],
            GameType.TOT => [new DetectBlockFile()],
            GameType.Naraka => [new NarakaStage()],
            GameType.EnsembleStars => [new EnsembleStarsDecryption()],
            GameType.OPFP => [new FakeHeaderParser(), new OpfpBlockDecryption()],
            GameType.FakeHeader => [new FakeHeaderParser()],
            GameType.FantasyOfWind => [new FantasyOfWindDecryption()],
            GameType.ShiningNikki => [new FakeHeaderParser()],
            GameType.HelixWaltz2 => [new HelixWaltz2Parser()],
            GameType.NetEase => [new NetEaseStage()],
            GameType.AnchorPanic => [new AnchorPanicDecryption()],
            GameType.DreamscapeAlbireo => [new DreamscapeAlbireoDecryption()],
            GameType.ImaginaryFest => [new ImaginaryFestDecryption()],
            GameType.AliceGearAegis => [new AliceGearAegisDecryption()],
            GameType.ProjectSekai => [new ProjectSekaiDecryption()],
            GameType.CodenameJump => [new CodenameJumpDecryption()],
            GameType.GirlsFrontline => [new GirlsFrontlineDecryption()],
            GameType.Reverse1999 => [new Reverse1999Decryption()],
            GameType.ArknightsEndfield => [new ArknightsEndfieldStage(), new DetectBlockFile()],
            GameType.JJKPhantomParade => [new JJKPhantomParadeDecryption()],
            GameType.MuvLuvDimensions => [new MuvLuvDimensionsDecryption()],
            GameType.PartyAnimals => [new PartyAnimalsDecryption()],
            GameType.LoveAndDeepspace => [new LoveAndDeepspaceDecryption()],
            GameType.SchoolGirlStrikers => [new SchoolGirlStrikersDecryption()],
            GameType.ExAstris => [new ExAstrisStage()],
            GameType.PerpetualNovelty => [new PerpetualNoveltyStage()],
            _ => [],
        };

        //The base Game record used to run the MHY compression branch too, the derived records add the same stage in their constructors
        public static GameStage[] CreateForGame(GameType type) => type.IsMhyGroup() ? Create(type).Then(new MhyCompressionStage()) : Create(type);
    }
}
