using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace AssetStudio
{
    //One object of the loaded files with the values the asset list shows, see AssetEnumerator
    public record AssetRecord(Object Asset)
    {
        public SerializedFile SourceFile = Asset.assetsFile;
        public string Container = string.Empty;
        public ClassIDType Type = Asset.type;
        public string TypeString = Asset.type.ToString();
        public long m_PathID = Asset.m_PathID;
        public long FullSize = Asset.byteSize;
        public string InfoText;
        public string UniqueID;
        public string Text = Asset.Name;
        public bool Exportable;
    }

    //Every object of the loaded files, Items and ByAsset hold the same entries
    public sealed record AssetList(List<AssetRecord> Items, Dictionary<Object, AssetRecord> ByAsset, string ProductName);

    public static class AssetEnumerator
    {
        //Lists the objects of the files in order and decides which of them can be exported.
        //UniqueID counts from firstIndex, the container paths of AssetBundles are skipped with skipContainer.
        //Returns null when the token is cancelled.
        public static AssetList Enumerate(IList<SerializedFile> files, Game game, bool skipContainer, int firstIndex = 0, CancellationToken token = default)
        {
            var objectCount = files.Sum(x => x.Objects.Count);
            var items = new List<AssetRecord>(objectCount);
            var byAsset = new Dictionary<Object, AssetRecord>(objectCount);
            var mihoyoBinDataNames = new List<(PPtr<Object>, string)>();
            var containers = new List<(PPtr<Object>, string)>();
            string productName = null;
            Progress.Reset();
            foreach (var assetsFile in files)
            {
                foreach (var asset in assetsFile.Objects)
                {
                    if (token.IsCancellationRequested)
                    {
                        return null;
                    }

                    var item = new AssetRecord(asset) { UniqueID = "#" + firstIndex++ };
                    items.Add(item);
                    byAsset.Add(asset, item);
                    switch (asset)
                    {
                        case GameObject m_GameObject:
                            item.Exportable = ClassIDType.GameObject.CanExport() && m_GameObject.HasModel();
                            break;
                        case Texture2D m_Texture2D:
                            if (!string.IsNullOrEmpty(m_Texture2D.m_StreamData?.path))
                                item.FullSize = asset.byteSize + m_Texture2D.m_StreamData.size;
                            item.Exportable = ClassIDType.Texture2D.CanExport();
                            break;
                        case AudioClip m_AudioClip:
                            if (!string.IsNullOrEmpty(m_AudioClip.m_Source))
                                item.FullSize = asset.byteSize + m_AudioClip.m_Size;
                            item.Exportable = ClassIDType.AudioClip.CanExport();
                            break;
                        case VideoClip m_VideoClip:
                            if (!string.IsNullOrEmpty(m_VideoClip.m_OriginalPath))
                                item.FullSize = asset.byteSize + m_VideoClip.m_ExternalResources.m_Size;
                            item.Exportable = ClassIDType.VideoClip.CanExport();
                            break;
                        case PlayerSettings m_PlayerSettings:
                            productName = m_PlayerSettings.productName;
                            item.Exportable = ClassIDType.PlayerSettings.CanExport();
                            break;
                        case AssetBundle m_AssetBundle:
                            if (!skipContainer)
                            {
                                foreach (var m_Container in m_AssetBundle.m_Container)
                                {
                                    var preloadIndex = m_Container.Value.preloadIndex;
                                    var preloadSize = m_Container.Value.preloadSize;
                                    var preloadEnd = preloadIndex + preloadSize;
                                    for (int k = preloadIndex; k < preloadEnd; k++)
                                    {
                                        containers.Add((m_AssetBundle.m_PreloadTable[k], m_Container.Key));
                                    }
                                }
                            }

                            item.Exportable = ClassIDType.AssetBundle.CanExport();
                            break;
                        case IndexObject m_IndexObject:
                            foreach (var index in m_IndexObject.AssetMap)
                            {
                                mihoyoBinDataNames.Add((index.Value.Object, index.Key));
                            }

                            item.Exportable = ClassIDType.IndexObject.CanExport();
                            break;
                        case ResourceManager m_ResourceManager:
                            foreach (var m_Container in m_ResourceManager.m_Container)
                            {
                                containers.Add((m_Container.Value, m_Container.Key));
                            }

                            item.Exportable = ClassIDType.ResourceManager.CanExport();
                            break;
                        case Mesh _ when ClassIDType.Mesh.CanExport():
                        case TextAsset _ when ClassIDType.TextAsset.CanExport():
                        case AnimationClip _ when ClassIDType.AnimationClip.CanExport():
                        case Font _ when ClassIDType.Font.CanExport():
                        case MovieTexture _ when ClassIDType.MovieTexture.CanExport():
                        case Sprite _ when ClassIDType.Sprite.CanExport():
                        case Material _ when ClassIDType.Material.CanExport():
                        case MiHoYoBinData _ when ClassIDType.MiHoYoBinData.CanExport():
                        case Shader _ when ClassIDType.Shader.CanExport():
                        case Animator _ when ClassIDType.Animator.CanExport():
                        case MonoBehaviour _ when ClassIDType.MonoBehaviour.CanExport():
                            item.Exportable = true;
                            break;
                    }
                    if (item.Text == "")
                    {
                        item.Text = item.TypeString + item.UniqueID;
                    }
                    Progress.Report(items.Count, objectCount);
                }
            }
            foreach ((var pptr, var name) in mihoyoBinDataNames)
            {
                if (token.IsCancellationRequested)
                {
                    return null;
                }

                if (pptr.TryGet<MiHoYoBinData>(out var obj))
                {
                    var item = byAsset[obj];
                    if (int.TryParse(name, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hash))
                    {
                        item.Text = name;
                        item.Container = hash.ToString();
                    }
                    else item.Text = $"BinFile #{item.m_PathID}";
                }
            }
            if (!skipContainer)
            {
                foreach ((var pptr, var container) in containers)
                {
                    if (token.IsCancellationRequested)
                    {
                        return null;
                    }

                    if (pptr.TryGet(out var obj))
                    {
                        byAsset[obj].Container = container;
                    }
                }
                if (game.Type.IsGISubGroup() && items.Count > 0)
                {
                    Logger.Info("Updating Containers...");
                    foreach (var item in items)
                    {
                        if (ResourceIndex.TryGetContainer(item.Container, item.SourceFile.originalPath, out var path))
                        {
                            item.Container = path;
                            if (item.Type == ClassIDType.MiHoYoBinData)
                            {
                                item.Text = Path.GetFileNameWithoutExtension(path);
                            }
                        }
                    }
                    Logger.Info("Updated !!");
                }
            }

            return new AssetList(items, byAsset, productName);
        }
    }
}
