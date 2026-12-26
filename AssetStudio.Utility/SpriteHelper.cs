using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace AssetStudio
{
    public static class SpriteHelper
    {
        public static SKBitmap GetImage(this Sprite m_Sprite)
        {
            if (m_Sprite.m_SpriteAtlas != null && m_Sprite.m_SpriteAtlas.TryGet(out var m_SpriteAtlas))
            {
                if (m_SpriteAtlas.m_RenderDataMap.TryGetValue(m_Sprite.m_RenderDataKey, out var spriteAtlasData) && spriteAtlasData.texture.TryGet(out var m_Texture2D))
                {
                    return CutImage(m_Sprite, m_Texture2D, spriteAtlasData.textureRect, spriteAtlasData.textureRectOffset, spriteAtlasData.downscaleMultiplier, spriteAtlasData.settingsRaw);
                }
            }
            else
            {
                if (m_Sprite.m_RD.texture.TryGet(out var m_Texture2D))
                {
                    return CutImage(m_Sprite, m_Texture2D, m_Sprite.m_RD.textureRect, m_Sprite.m_RD.textureRectOffset, m_Sprite.m_RD.downscaleMultiplier, m_Sprite.m_RD.settingsRaw);
                }
            }
            return null;
        }

        private static SKBitmap CutImage(Sprite m_Sprite, Texture2D m_Texture2D, Rectf textureRect, Vector2 textureRectOffset, float downscaleMultiplier, SpriteSettings settingsRaw)
        {
            using var originalImage = m_Texture2D.ConvertToImage(false);
            if (originalImage == null)
            {
                return null;
            }

            using var scaled = downscaleMultiplier > 0f && downscaleMultiplier != 1f
                ? originalImage.Resize((int)(m_Texture2D.m_Width / downscaleMultiplier), (int)(m_Texture2D.m_Height / downscaleMultiplier))
                : null;
            if (downscaleMultiplier > 0f && downscaleMultiplier != 1f && scaled == null)
            {
                return null;
            }
            var fullImage = scaled ?? originalImage;

            var rectX = (int)Math.Floor(textureRect.x);
            var rectY = (int)Math.Floor(textureRect.y);
            var rectRight = (int)Math.Ceiling(textureRect.x + textureRect.width);
            var rectBottom = (int)Math.Ceiling(textureRect.y + textureRect.height);
            rectRight = Math.Min(rectRight, fullImage.Width);
            rectBottom = Math.Min(rectBottom, fullImage.Height);
            var spriteImage = fullImage.Crop(rectX, rectY, rectRight - rectX, rectBottom - rectY);
            try
            {
                if (settingsRaw.packed == 1)
                {
                    //RotateAndFlip
                    var rotated = settingsRaw.packingRotation switch
                    {
                        SpritePackingRotation.FlipHorizontal => spriteImage.FlipHorizontal(),
                        SpritePackingRotation.FlipVertical => spriteImage.FlipVertical(),
                        SpritePackingRotation.Rotate180 => spriteImage.Rotate180(),
                        SpritePackingRotation.Rotate90 => spriteImage.Rotate270(),
                        _ => null
                    };
                    if (rotated != null)
                    {
                        spriteImage.Dispose();
                        spriteImage = rotated;
                    }
                }

                //Tight
                if (settingsRaw.packingMode == SpritePackingMode.Tight)
                {
                    try
                    {
                        var triangles = GetTriangles(m_Sprite.m_RD);
                        var matrix = Matrix3x2.CreateScale(m_Sprite.m_PixelsToUnits);
                        matrix *= Matrix3x2.CreateTranslation(m_Sprite.m_Rect.width * m_Sprite.m_Pivot.X - textureRectOffset.X, m_Sprite.m_Rect.height * m_Sprite.m_Pivot.Y - textureRectOffset.Y);
                        using var masked = ApplyMeshMask(spriteImage, triangles, matrix);
                        return masked.FlipVertical();
                    }
                    catch
                    {
                        // ignored
                    }
                }

                //Rectangle
                return spriteImage.FlipVertical();
            }
            finally
            {
                spriteImage.Dispose();
            }
        }

        //Clears every pixel outside the sprite mesh (tight packing) without antialiasing. Pixels that are fully
        //transparent lose their colour as well, like the polygon fill of SixLabors.ImageSharp.Drawing did.
        private static SKBitmap ApplyMeshMask(SKBitmap image, Vector2[][] triangles, Matrix3x2 matrix)
        {
            var builder = new SKPathBuilder();
            foreach (var triangle in triangles)
            {
                if (triangle.Length < 3)
                {
                    continue;
                }

                var points = new SKPoint[triangle.Length];
                for (int i = 0; i < triangle.Length; i++)
                {
                    points[i] = new SKPoint(triangle[i].X, triangle[i].Y);
                }
                builder.AddPoly(points, true);
            }
            using var path = builder.Detach();
            path.Transform(new SKMatrix(matrix.M11, matrix.M21, matrix.M31, matrix.M12, matrix.M22, matrix.M32, 0, 0, 1));

            var masked = image.Copy(image.Width, image.Height, (canvas, source, paint) =>
            {
                canvas.ClipPath(path, SKClipOperation.Intersect, false);
                canvas.DrawBitmap(source, 0, 0, ImageExtensions.Nearest, paint);
            });
            var pixels = masked.GetPixelSpan();
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] == 0)
                {
                    pixels[i] = pixels[i + 1] = pixels[i + 2] = 0;
                }
            }

            return masked;
        }

        private static Vector2[][] GetTriangles(SpriteRenderData m_RD)
        {
            if (m_RD.vertices != null) //5.6 down
            {
                var vertices = m_RD.vertices.Select(x => (Vector2)x.pos).ToArray();
                var triangleCount = m_RD.indices.Length / 3;
                var triangles = new Vector2[triangleCount][];
                for (int i = 0; i < triangleCount; i++)
                {
                    var first = m_RD.indices[i * 3];
                    var second = m_RD.indices[i * 3 + 1];
                    var third = m_RD.indices[i * 3 + 2];
                    var triangle = new[] { vertices[first], vertices[second], vertices[third] };
                    triangles[i] = triangle;
                }
                return triangles;
            }
            else //5.6 and up
            {
                var triangles = new List<Vector2[]>();
                var m_VertexData = m_RD.m_VertexData;
                var m_Channel = m_VertexData.m_Channels[0]; //kShaderChannelVertex
                var m_Stream = m_VertexData.m_Streams[m_Channel.stream];
                using (var vertexReader = new EndianBinaryReader(new MemoryStream(m_VertexData.m_DataSize), EndianType.LittleEndian))
                {
                    using (var indexReader = new EndianBinaryReader(new MemoryStream(m_RD.m_IndexBuffer), EndianType.LittleEndian))
                    {
                        foreach (var subMesh in m_RD.m_SubMeshes)
                        {
                            vertexReader.BaseStream.Position = m_Stream.offset + subMesh.firstVertex * m_Stream.stride + m_Channel.offset;

                            var vertices = new Vector2[subMesh.vertexCount];
                            for (int v = 0; v < subMesh.vertexCount; v++)
                            {
                                vertices[v] = new Vector3(vertexReader.ReadSingle(), vertexReader.ReadSingle(), vertexReader.ReadSingle());
                                vertexReader.BaseStream.Position += m_Stream.stride - 12;
                            }

                            indexReader.BaseStream.Position = subMesh.firstByte;

                            var triangleCount = subMesh.indexCount / 3u;
                            for (int i = 0; i < triangleCount; i++)
                            {
                                var first = indexReader.ReadUInt16() - subMesh.firstVertex;
                                var second = indexReader.ReadUInt16() - subMesh.firstVertex;
                                var third = indexReader.ReadUInt16() - subMesh.firstVertex;
                                var triangle = new[] { vertices[first], vertices[second], vertices[third] };
                                triangles.Add(triangle);
                            }
                        }
                    }
                }
                return triangles.ToArray();
            }
        }
    }
}
