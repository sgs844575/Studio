using System.IO;

namespace AssetStudio.Pipeline
{
    //Undoes the XOR encryption of the Muv Luv Dimensions bundles
    public sealed class MuvLuvDimensionsDecryption : GameStage
    {
        public override FileReader Preprocess(FileReader reader, Game game)
        {
            Logger.Verbose($"Attempting to decrypt file {reader.FileName} with Muv Luv Dimensions encryption");

            var key = new byte[] { 0xFD, 0x13, 0x7B, 0xEE, 0xC5, 0xFE, 0x50, 0x12, 0x4D, 0x38 };

            var data = reader.ReadBytes((int)reader.Remaining);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] ^= key[i % key.Length];
            }

            Logger.Verbose("Decrypted Muv Luv Dimensions file successfully !!");

            MemoryStream ms = new();
            ms.Write(data);
            ms.Position = 0;
            return new FileReader(reader.FullPath, ms);
        }
    }
}
