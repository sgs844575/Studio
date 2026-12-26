using SkiaSharp;
using StbImageWriteSharp;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace AssetStudio
{
    public static class ImageExtensions
    {
        //the default of the previous encoder, kept so that the files stay comparable in size and quality
        private const int JpegQuality = 75;

        internal static readonly SKSamplingOptions Nearest = new(SKFilterMode.Nearest);

        public static void WriteToStream(this SKBitmap image, Stream stream, ImageFormat imageFormat)
        {
            switch (imageFormat)
            {
                case ImageFormat.Jpeg:
                    Encode(image, stream, SKEncodedImageFormat.Jpeg, JpegQuality);
                    break;
                case ImageFormat.Png:
                    Encode(image, stream, SKEncodedImageFormat.Png, 100);
                    break;
                case ImageFormat.Bmp:
                case ImageFormat.Tga:
                    //SkiaSharp has no encoder for these two, StbImageWriteSharp takes the pixels in RGBA order
                    var pixels = image.GetPixelBytes(SKColorType.Rgba8888);
                    var writer = new ImageWriter();
                    if (imageFormat == ImageFormat.Bmp)
                    {
                        writer.WriteBmp(pixels, image.Width, image.Height, ColorComponents.RedGreenBlueAlpha, stream);
                    }
                    else
                    {
                        writer.WriteTga(pixels, image.Width, image.Height, ColorComponents.RedGreenBlueAlpha, stream);
                    }
                    break;
            }
        }

        public static MemoryStream ConvertToStream(this SKBitmap image, ImageFormat imageFormat)
        {
            var stream = new MemoryStream();
            image.WriteToStream(stream, imageFormat);
            return stream;
        }

        public static byte[] ConvertToBytes(this SKBitmap image)
        {
            return image.Bytes;
        }

        //Returns the pixels converted to another colour type, the alpha type stays as it is
        public static unsafe byte[] GetPixelBytes(this SKBitmap image, SKColorType colorType)
        {
            var info = new SKImageInfo(image.Width, image.Height, colorType, image.Info.AlphaType);
            var data = new byte[info.BytesSize];
            fixed (byte* pointer = data)
            {
                using var pixmap = image.PeekPixels();
                pixmap.ReadPixels(info, (IntPtr)pointer, info.RowBytes);
            }

            return data;
        }

        public static SKBitmap Crop(this SKBitmap image, int x, int y, int width, int height)
        {
            return image.Copy(width, height, (canvas, source, paint) => canvas.DrawBitmap(source, -x, -y, Nearest, paint));
        }

        public static SKBitmap FlipHorizontal(this SKBitmap image)
        {
            return image.Copy(image.Width, image.Height, (canvas, source, paint) =>
            {
                canvas.Scale(-1, 1);
                canvas.Translate(-image.Width, 0);
                canvas.DrawBitmap(source, 0, 0, Nearest, paint);
            });
        }

        public static SKBitmap FlipVertical(this SKBitmap image)
        {
            return image.Copy(image.Width, image.Height, (canvas, source, paint) =>
            {
                canvas.Scale(1, -1);
                canvas.Translate(0, -image.Height);
                canvas.DrawBitmap(source, 0, 0, Nearest, paint);
            });
        }

        public static SKBitmap Rotate180(this SKBitmap image)
        {
            return image.Copy(image.Width, image.Height, (canvas, source, paint) =>
            {
                canvas.RotateDegrees(180, image.Width / 2f, image.Height / 2f);
                canvas.DrawBitmap(source, 0, 0, Nearest, paint);
            });
        }

        //counter-clockwise by 90 degrees, the width and the height are swapped
        public static SKBitmap Rotate270(this SKBitmap image)
        {
            return image.Copy(image.Height, image.Width, (canvas, source, paint) =>
            {
                canvas.RotateDegrees(270, image.Height / 2f, image.Width / 2f);
                canvas.Translate((image.Height - image.Width) / 2f, (image.Width - image.Height) / 2f);
                canvas.DrawBitmap(source, 0, 0, Nearest, paint);
            });
        }

        //Stays close to the previous bicubic Resize: Catmull-Rom when enlarging, mipmapped linear filtering when
        //reducing, because the bicubic sampler of SkiaSharp does not average over the pixels it skips.
        public static SKBitmap Resize(this SKBitmap image, int width, int height)
        {
            var info = new SKImageInfo(width, height, image.ColorType, image.Info.AlphaType);
            var sampling = width < image.Width || height < image.Height
                ? new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
                : new SKSamplingOptions(new SKCubicResampler(0f, 0.5f));
            return image.Resize(info, sampling);
        }

        //Draws the bitmap into a new one of the given size, the caller sets up the canvas and draws the source.
        //SkiaSharp converts unpremultiplied pixels to premultiplied and back whenever it draws, which loses colour
        //information of faint pixels. Both bitmaps are therefore presented as already premultiplied, which turns a
        //draw that does not sample between pixels (integer offsets, flips, rotations by 90 degrees) into an exact copy.
        internal static SKBitmap Copy(this SKBitmap source, int width, int height, Action<SKCanvas, SKBitmap, SKPaint> draw)
        {
            var colorType = source.ColorType;
            var result = new SKBitmap(width, height, colorType, SKAlphaType.Unpremul);
            using (var target = new SKBitmap())
            using (var view = new SKBitmap())
            using (var paint = new SKPaint { BlendMode = SKBlendMode.Src })
            {
                target.InstallPixels(new SKImageInfo(width, height, colorType, SKAlphaType.Premul), result.GetPixels(), result.RowBytes);
                view.InstallPixels(new SKImageInfo(source.Width, source.Height, colorType, SKAlphaType.Premul), source.GetPixels(), source.RowBytes);
                using (var canvas = new SKCanvas(target))
                {
                    canvas.Clear(SKColors.Transparent);
                    draw(canvas, view, paint);
                }
            }

            return result;
        }

        private static void Encode(SKBitmap image, Stream stream, SKEncodedImageFormat format, int quality)
        {
            using var skImage = SKImage.FromBitmap(image);
            using var data = skImage.Encode(format, quality);
            data.SaveTo(stream);
        }
    }
}
