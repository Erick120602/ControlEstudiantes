using ControlEstudiantes.Models;
using SQLite;

namespace ControlEstudiantes.Services;

/// <summary>
/// Acceso a la base de datos SQLite. La conexión y la tabla se crean la primera vez que se usa.
/// </summary>
public class DatabaseService
{
    private const string NombreBD = "estudiantes.db3";

    private const SQLiteOpenFlags Flags =
        SQLiteOpenFlags.ReadWrite |
        SQLiteOpenFlags.Create |
        SQLiteOpenFlags.SharedCache;

    private readonly SemaphoreSlim _candado = new(1, 1);
    private SQLiteAsyncConnection? _db;

    public static string RutaBD => Path.Combine(FileSystem.AppDataDirectory, NombreBD);

    private async Task<SQLiteAsyncConnection> ConexionAsync()
    {
        if (_db is not null)
            return _db;

        await _candado.WaitAsync();
        try
        {
            if (_db is null)
            {
                var conexion = new SQLiteAsyncConnection(RutaBD, Flags);
                await conexion.CreateTableAsync<Estudiante>();
                _db = conexion;
            }
            return _db;
        }
        finally
        {
            _candado.Release();
        }
    }

    public async Task<List<Estudiante>> ObtenerTodosAsync()
    {
        var db = await ConexionAsync();
        return await db.Table<Estudiante>().ToListAsync();
    }

    public async Task<Estudiante?> ObtenerPorMatriculaAsync(string matricula)
    {
        var db = await ConexionAsync();
        return await db.FindAsync<Estudiante>(matricula);
    }

    public async Task<bool> ExisteAsync(string matricula)
    {
        return await ObtenerPorMatriculaAsync(matricula) is not null;
    }

    public async Task<int> ContarAsync()
    {
        var db = await ConexionAsync();
        return await db.Table<Estudiante>().CountAsync();
    }

    public async Task InsertarAsync(Estudiante estudiante)
    {
        var db = await ConexionAsync();
        await db.InsertAsync(estudiante);
    }

    public async Task ActualizarAsync(Estudiante estudiante)
    {
        var db = await ConexionAsync();
        await db.UpdateAsync(estudiante);
    }

    public async Task<int> EliminarAsync(string matricula)
    {
        var db = await ConexionAsync();
        return await db.DeleteAsync<Estudiante>(matricula);
    }
}