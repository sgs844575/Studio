using System.Windows.Forms;

namespace AssetStudio.GUI
{
    public class AssetItem : ListViewItem
    {
        public Object Asset;
        public SerializedFile SourceFile;
        public string Container = string.Empty;
        public string TypeString;
        public long m_PathID;
        public long FullSize;
        public ClassIDType Type;
        public string InfoText;
        public string UniqueID;
        public GameObjectTreeNode TreeNode;

        public AssetItem(AssetRecord info)
        {
            Asset = info.Asset;
            Text = info.Text;
            SourceFile = info.SourceFile;
            Container = info.Container;
            Type = info.Type;
            TypeString = info.TypeString;
            m_PathID = info.m_PathID;
            FullSize = info.FullSize;
            InfoText = info.InfoText;
            UniqueID = info.UniqueID;
        }

        public AssetItem(Object asset) : this(new AssetRecord(asset))
        {
        }

        public void SetSubItems()
        {
            SubItems.AddRange(new[]
            {
                Container, //Container
                TypeString, //Type
                m_PathID.ToString(), //PathID
                FullSize.ToString(), //Size
            });
        }
    }
}
