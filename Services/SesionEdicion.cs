namespace ControlEstudiantes.Services;

/// <summary>
/// Pequeño "buzón" compartido: la pantalla de Reportes deja aquí la matrícula
/// que el usuario quiere editar y la pantalla de Registro la recoge al aparecer.
/// </summary>
public class SesionEdicion
{
    public string? MatriculaPendiente { get; set; }
}