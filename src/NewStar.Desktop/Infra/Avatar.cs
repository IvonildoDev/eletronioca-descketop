using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NewStar.Desktop.Infra;

/// <summary>Foto de perfil do usuário: recorta o centro em quadrado e reduz para 128 px (PNG), para caber leve no banco.</summary>
public static class Avatar
{
    public const int Size = 128;
    const long MaxBytes = 15 * 1024 * 1024;

    public static byte[] FromFile(string path)
    {
        if (new FileInfo(path).Length > MaxBytes) throw new InvalidOperationException("A imagem é muito grande (máximo 15 MB).");
        BitmapImage bmp;
        try
        {
            bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
        }
        catch { throw new InvalidOperationException("Não foi possível abrir essa imagem. Use um arquivo PNG, JPG ou BMP."); }

        var side = Math.Min(bmp.PixelWidth, bmp.PixelHeight);
        var square = new CroppedBitmap(bmp, new Int32Rect((bmp.PixelWidth - side) / 2, (bmp.PixelHeight - side) / 2, side, side));
        var scale = (double)Size / side;
        var small = new TransformedBitmap(square, new ScaleTransform(scale, scale));

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(small));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    public static ImageSource? ToImage(byte[]? bytes)
    {
        if (bytes is not { Length: > 0 }) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }
}
