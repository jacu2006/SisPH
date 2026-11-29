using SisPH.Negocio.Interfaces;
using SkiaSharp;

namespace SisPH.Negocio.Servicios;

public class ServicioArchivos : IServicioArchivos
{
    private const long MaxBytes = 2L * 1024 * 1024; // 2 MB según sección 4.3
    private static readonly HashSet<string> ExtensionesPermitidas = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public async Task<ResultadoArchivo> GuardarImagenAsync(
        Stream contenido,
        string nombreOriginal,
        long tamanioBytes,
        string subcarpeta,
        string rutaFisicaWwwroot,
        bool generarThumbnail = false,
        int anchoThumbnailPx = 200)
    {
        if (tamanioBytes <= 0)
            throw new InvalidOperationException("El archivo seleccionado está vacío.");

        if (tamanioBytes > MaxBytes)
            throw new InvalidOperationException("La imagen supera el tamaño máximo permitido de 2 MB.");

        var extension = Path.GetExtension(nombreOriginal);
        if (string.IsNullOrWhiteSpace(extension) || !ExtensionesPermitidas.Contains(extension))
            throw new InvalidOperationException("Formato de imagen no permitido. Solo se aceptan archivos JPG, PNG o WEBP.");

        var subcarpetaLimpia = Path.GetFileName(subcarpeta);
        var carpetaDestino = Path.Combine(rutaFisicaWwwroot, "uploads", subcarpetaLimpia);
        Directory.CreateDirectory(carpetaDestino);

        var nombreBase = Guid.NewGuid().ToString("N");
        var extensionLower = extension.ToLowerInvariant();
        var nombreArchivo = $"{nombreBase}{extensionLower}";
        var rutaFisica = Path.Combine(carpetaDestino, nombreArchivo);
        string? rutaFisicaThumb = null;

        try
        {
            using var buffer = new MemoryStream();
            await contenido.CopyToAsync(buffer);
            if (buffer.Length == 0 || buffer.Length > MaxBytes)
                throw new InvalidOperationException("La imagen está vacía o supera el tamaño máximo permitido de 2 MB.");

            var bytesImagen = buffer.ToArray();
            using var bitmap = SKBitmap.Decode(bytesImagen);
            if (bitmap is null || bitmap.Width <= 0 || bitmap.Height <= 0)
                throw new InvalidOperationException("El archivo proporcionado no es una imagen válida o está dañado.");

            var formatoSalida = extensionLower switch
            {
                ".png" => SKEncodedImageFormat.Png,
                ".webp" => SKEncodedImageFormat.Webp,
                _ => SKEncodedImageFormat.Jpeg
            };

            using (var imagenOriginal = SKImage.FromBitmap(bitmap))
            using (var datosCodificados = imagenOriginal.Encode(formatoSalida, 90))
            {
                if (datosCodificados is null)
                    throw new InvalidOperationException("No se pudo procesar el formato de la imagen seleccionada.");

                await using var fs = new FileStream(rutaFisica, FileMode.Create, FileAccess.Write, FileShare.None);
                datosCodificados.SaveTo(fs);
            }

            var rutaRelativa = $"/uploads/{subcarpetaLimpia}/{nombreArchivo}";
            string? rutaThumbnailRelativa = null;

            if (generarThumbnail)
            {
                var nombreThumb = $"{nombreBase}_thumb.jpg";
                rutaFisicaThumb = Path.Combine(carpetaDestino, nombreThumb);

                int nuevoAncho = Math.Min(anchoThumbnailPx, bitmap.Width);
                int nuevoAlto = Math.Max(1, (int)Math.Round(bitmap.Height * (nuevoAncho / (double)bitmap.Width)));

                using var bitmapThumb = bitmap.Resize(
                    new SKImageInfo(nuevoAncho, nuevoAlto),
                    new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

                if (bitmapThumb is null)
                    throw new InvalidOperationException("No se pudo generar la miniatura de la imagen.");

                using var imagenThumb = SKImage.FromBitmap(bitmapThumb);
                using var datosThumb = imagenThumb.Encode(SKEncodedImageFormat.Jpeg, 85);
                if (datosThumb is null)
                    throw new InvalidOperationException("No se pudo codificar la miniatura de la imagen.");

                await using var fsThumb = new FileStream(rutaFisicaThumb, FileMode.Create, FileAccess.Write, FileShare.None);
                datosThumb.SaveTo(fsThumb);

                rutaThumbnailRelativa = $"/uploads/{subcarpetaLimpia}/{nombreThumb}";
            }

            return new ResultadoArchivo(rutaRelativa, rutaThumbnailRelativa);
        }
        catch (InvalidOperationException)
        {
            IntentarEliminarRutaFisica(rutaFisica);
            IntentarEliminarRutaFisica(rutaFisicaThumb);
            throw;
        }
        catch (Exception ex)
        {
            IntentarEliminarRutaFisica(rutaFisica);
            IntentarEliminarRutaFisica(rutaFisicaThumb);
            throw new InvalidOperationException("El archivo proporcionado no es una imagen válida o está dañado.", ex);
        }
    }

    public void EliminarArchivo(string? rutaRelativa, string rutaFisicaWwwroot)
    {
        if (string.IsNullOrWhiteSpace(rutaRelativa) || string.IsNullOrWhiteSpace(rutaFisicaWwwroot))
            return;

        var relativaLimpia = rutaRelativa.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
        var carpetaUploads = Path.GetFullPath(Path.Combine(rutaFisicaWwwroot, "uploads"));
        var rutaCompleta = Path.GetFullPath(Path.Combine(rutaFisicaWwwroot, relativaLimpia));

        // Verificar estrictamente que la ruta resuelta esté dentro de wwwroot/uploads/
        if (!rutaCompleta.StartsWith(carpetaUploads + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return;

        IntentarEliminarRutaFisica(rutaCompleta);
    }

    private static void IntentarEliminarRutaFisica(string? rutaFisica)
    {
        if (string.IsNullOrWhiteSpace(rutaFisica))
            return;

        try
        {
            if (File.Exists(rutaFisica))
                File.Delete(rutaFisica);
        }
        catch
        {
            // Evitar enmascarar la excepción original durante limpieza de archivos huérfanos
        }
    }
}
