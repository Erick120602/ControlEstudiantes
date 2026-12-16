using System.Data.SqlTypes;
using ControlEstudiantes.Services;

namespace ControlEstudiantes.Models;

/// <summary>
/// Tabla "Estudiante" de la base de datos SQLite.
/// </summary>
public class Estudiante
{
    // ---------- Columnas guardadas en la base de datos ----------

    [SQLite.PrimaryKey]
    public string Matricula { get; set; } = string.Empty;

    public string Nombre { get; set; } = string.Empty;

    public DateTime FechaNacimiento { get; set; } = DateTime.Today.AddYears(-18);

    public string Direccion { get; set; } = string.Empty;

    public string Telefono { get; set; } = string.Empty;

    /// <summary>Nombre del archivo de la fotografía (la imagen vive en AppDataDirectory/fotos).</summary>
    public string? Fotografia { get; set; }

    // ---------- Propiedades calculadas (no se guardan) ----------

    [SQLite.Ignore]
    public int Edad
    {
        get
        {
            var hoy = DateTime.Today;
            var edad = hoy.Year - FechaNacimiento.Year;
            if (FechaNacimiento.Date > hoy.AddYears(-edad)) edad--;
            return edad;
        }
    }

    [SQLite.Ignore]
    public bool TieneFoto => AlmacenFotos.Existe(Fotografia);

    [SQLite.Ignore]
    public ImageSource Foto => TieneFoto
        ? ImageSource.FromFile(AlmacenFotos.RutaCompleta(Fotografia!))
        : ImageSource.FromFile("avatar.png");

    [SQLite.Ignore]
    public string InfoNacimiento => $"Nació el {FechaNacimiento:dd/MM/yyyy} ({Edad} años)";
}