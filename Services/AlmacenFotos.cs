namespace ControlEstudiantes.Services;

/// <summary>
/// Guarda las fotografías como archivos dentro de la carpeta privada de la app.
/// En la base de datos solo se guarda el NOMBRE del archivo (no la ruta completa).
/// </summary>
public static class AlmacenFotos
{
    private static string Carpeta
    {
        get
        {
            var carpeta = Path.Combine(FileSystem.AppDataDirectory, "fotos");
            Directory.CreateDirectory(carpeta);
            return carpeta;
        }
    }

    public static string RutaCompleta(string nombreArchivo) => Path.Combine(Carpeta, nombreArchivo);

    public static bool Existe(string? nombreArchivo) =>
        !string.IsNullOrWhiteSpace(nombreArchivo) && File.Exists(RutaCompleta(nombreArchivo));

    /// <summary>Copia la foto elegida/tomada a la carpeta de la app y devuelve el nombre del archivo nuevo.</summary>
    public static async Task<string> GuardarAsync(FileResult archivo)
    {
        var extension = Path.GetExtension(archivo.FileName);
        if (string.IsNullOrWhiteSpace(extension))
            extension = ".jpg";

        var nombre = $"{Guid.NewGuid():N}{extension}";

        await using var origen = await archivo.OpenReadAsync();
        await using var destino = File.Create(RutaCompleta(nombre));
        await origen.CopyToAsync(destino);

        return nombre;
    }

    public static void Eliminar(string? nombreArchivo)
    {
        try
        {
            if (Existe(nombreArchivo))
                File.Delete(RutaCompleta(nombreArchivo!));
        }
        catch
        {
            // Si no se puede borrar el archivo no es crítico para la app.
        }
    }
}