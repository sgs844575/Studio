namespace AssetStudio.Pipeline
{
    //The bundles of Honkai: Star Rail leave out two paddings of the UnityFS format
    public sealed class StarRailStage : GameStage
    {
        public override bool HasHeaderPadding => false;

        public override bool AlignsBlocksInfo => false;
    }
}
