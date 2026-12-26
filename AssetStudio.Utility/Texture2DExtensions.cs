using SkiaSharp;
using System;
using System.Buffers;
using System.IO;

namespace AssetStudio
{
    public static class Texture2DExtensions
    {
        //The bitmap holds the decoded pixels as straight (not premultiplied) BGRA, the first row is the top one.
        public static SKBitmap ConvertToImage(this Texture2D m_Texture2D, bool flip)
        {
            var width = m_Texture2D.m_Width;
            var height = m_Texture2D.m_Height;
            if (width <= 0 || height <= 0)
            {
                return null;
            }

            var converter = new Texture2DConverter(m_Texture2D);
            var buff = ArrayPool<byte>.Shared.Rent(width * height * 4);
            try
            {
                if (converter.DecodeTexture2D(buff))
                {
                    var image = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
                    var source = buff.AsSpan(0, width * height * 4);
                    var target = image.GetPixelSpan();
                    var stride = width * 4;
                    //the rows are copied one by one so that the vertical flip needs no second pass
                    for (var y = 0; y < height; y++)
                    {
                        source.Slice((flip ? height - 1 - y : y) * stride, stride).CopyTo(target.Slice(y * stride, stride));
                    }
                    return image;
                }
                return null;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buff, true);
            }
        }

        public static MemoryStream ConvertToStream(this Texture2D m_Texture2D, ImageFormat imageFormat, bool flip)
        {
            var image = ConvertToImage(m_Texture2D, flip);
            if (image != null)
            {
                using (image)
                {
                    return image.ConvertToStream(imageFormat);
                }
            }
            return null;
        }
    }
}
