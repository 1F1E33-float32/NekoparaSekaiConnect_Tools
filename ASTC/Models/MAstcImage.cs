namespace ASTC.Models
{
    public readonly record struct MAstcImage(
        int Width,
        int Height,
        int Depth,
        int BlockX,
        int BlockY,
        int BlockZ,
        int PaddedWidth,
        int PaddedHeight,
        MAstcTextureFormat TextureFormat,
        byte[] RawTextureData);
}