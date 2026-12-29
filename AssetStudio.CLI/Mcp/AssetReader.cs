using System;
using System.IO;
using System.Linq;
using System.Text;
using AssetStudio;
using Newtonsoft.Json;
using SkiaSharp;
using static AssetStudio.CLI.Exporter;

namespace AssetStudio.CLI.Mcp
{
    //The views read_asset has of an asset: the converted text, the serialized fields as JSON, the
    //TypeTree dump and the PNG of a texture or sprite. Nothing is written to disk, this is the
    //headless counterpart of the preview of the GUI.
    internal static class AssetReader
    {
        public const int DefaultMaxChars = 60000;
        public const int MaxMaxChars = 400000;
        public const int DefaultMaxImageSize = 1024;

        //Resolves "auto" for the type of the asset and checks that the type has the view
        public static string ResolveView(AssetRecord item, string view)
        {
            switch (view)
            {
                case "auto":
                    switch (item.Asset)
                    {
                        case Texture2D _:
                        case Sprite _:
                            return "image";
                        case TextAsset _:
                        case Shader _:
                        case MonoBehaviour _:
                        case Material _:
                        case AnimationClip _:
                            return "text";
                        case MiHoYoBinData m_BinData:
                            return m_BinData.Type == MiHoYoBinDataType.JSON ? "text" : "json";
                        default:
                            return "json";
                    }
                case "text":
                    switch (item.Asset)
                    {
                        case TextAsset _:
                        case Shader _:
                        case MonoBehaviour _:
                        case Material _:
                        case AnimationClip _:
                            return "text";
                        case MiHoYoBinData m_BinData when m_BinData.Type == MiHoYoBinDataType.JSON:
                            return "text";
                        default:
                            throw new ToolException($"{item.TypeString} has no text view. It is for TextAsset, Shader, MonoBehaviour, Material, AnimationClip and JSON MiHoYoBinData. Use view json, dump, or export_assets for the converted file.");
                    }
                case "image":
                    if (item.Asset is Texture2D || item.Asset is Sprite)
                        return "image";
                    throw new ToolException($"{item.TypeString} has no image view. It is for Texture2D and Sprite.");
                case "json":
                case "dump":
                    return view;
                default:
                    throw new ToolException($"Unknown view '{view}'. Views: auto, text, json, dump, image.");
            }
        }

        //The content of a text view, null when the type has nothing to show (a MonoBehaviour without TypeTree and DummyDlls)
        public static string ReadText(AssetRecord item, string view)
        {
            switch (view)
            {
                case "text":
                    return ReadConvertedText(item);
                case "json":
                    return SerializeJSON(item.Asset is MonoBehaviour m_MonoBehaviour ? Exporter.GetType(m_MonoBehaviour) : item.Asset);
                default:
                    return GetDump(item.Asset);
            }
        }

        //What the Convert export writes as a file, as a string
        private static string ReadConvertedText(AssetRecord item)
        {
            switch (item.Asset)
            {
                case TextAsset m_TextAsset:
                    var text = DecodeText(m_TextAsset.m_Script);
                    if (LooksBinary(text))
                        throw new ToolException($"TextAsset {item.Text} is binary. Export it with export_assets to get the file.");
                    return text;
                case Shader m_Shader:
                    return m_Shader.Convert();
                case AnimationClip m_AnimationClip:
                    return m_AnimationClip.Convert();
                case MonoBehaviour m_MonoBehaviour:
                    return JsonConvert.SerializeObject(Exporter.GetType(m_MonoBehaviour), Formatting.Indented);
                case Material _:
                    return SerializeJSON(item.Asset);
                case MiHoYoBinData m_BinData:
                    return m_BinData.Dump() as string;
                default:
                    return null;
            }
        }

        //Bytes as text: a BOM selects the encoding, otherwise UTF-8
        public static string DecodeText(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return string.Empty;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            return Encoding.UTF8.GetString(bytes);
        }

        //NUL characters or many replacement characters in the first 8 KB: the text is not text
        private static bool LooksBinary(string text)
        {
            var head = text.Length > 8192 ? text.Substring(0, 8192) : text;
            if (head.Contains('\0'))
                return true;
            var replaced = head.Count(c => c == '\uFFFD');
            return head.Length > 0 && replaced * 10 > head.Length;
        }

        //The PNG of a Texture2D or Sprite, scaled down to maxSize on its longer side
        public static (byte[] Png, int Width, int Height) ReadImage(AssetRecord item, int maxSize)
        {
            try
            {
                SKBitmap image;
                var width = 0;
                var height = 0;
                switch (item.Asset)
                {
                    case Texture2D m_Texture2D:
                        width = m_Texture2D.m_Width;
                        height = m_Texture2D.m_Height;
                        image = m_Texture2D.ConvertToImage(true);
                        if (image == null)
                            throw new ToolException($"Texture2D {item.Text} has no image to show ({width}x{height}, {m_Texture2D.m_TextureFormat}). Zero sized textures and textures without data can't be decoded.");
                        break;
                    case Sprite m_Sprite:
                        image = m_Sprite.GetImage();
                        if (image == null)
                            throw new ToolException($"Sprite {item.Text} has no image to show. Its texture is missing, empty or can't be decoded.");
                        break;
                    default:
                        throw new ToolException($"{item.TypeString} has no image view. It is for Texture2D and Sprite.");
                }

                using (image)
                {
                    width = image.Width;
                    height = image.Height;
                    var scale = Math.Min(1d, (double)maxSize / Math.Max(width, height));
                    if (scale >= 1d)
                        return (Encode(image), width, height);

                    using var resized = image.Resize(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)));
                    if (resized == null)
                        throw new ToolException($"{item.TypeString} {item.Text} can't be scaled down.");
                    return (Encode(resized), resized.Width, resized.Height);
                }
            }
            catch (ToolException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new ToolException($"{item.TypeString} {item.Text} can't be shown as an image: {e.Message}");
            }
        }

        private static byte[] Encode(SKBitmap image)
        {
            using var stream = new MemoryStream();
            image.WriteToStream(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }
}
