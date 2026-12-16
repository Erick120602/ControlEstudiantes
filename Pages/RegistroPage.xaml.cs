using System.Text.RegularExpressions;
using Microsoft.Maui.Media;
using ControlEstudiantes.Models;
using ControlEstudiantes.Services;

namespace ControlEstudiantes.Pages;

public partial class RegistroPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly SesionEdicion _sesion;

    private string? _fotoActual;     // foto que se ve ahora en pantalla (puede ser nueva, aún sin guardar)
    private string? _fotoOriginal;   // foto que ya estaba guardada en la BD
    private bool _esEdicion;         // false = registro nuevo, true = editando uno existente

    // Convert.ToDateTime funciona igual si DatePicker.Date es DateTime (.NET 8/9) o DateTime? (.NET 10)
    private DateTime FechaSeleccionada => Convert.ToDateTime(dpFechaNacimiento.Date);

    public RegistroPage(DatabaseService db, SesionEdicion sesion)
    {
        InitializeComponent();
        _db = db;
        _sesion = sesion;

        dpFechaNacimiento.MinimumDate = new DateTime(1920, 1, 1);
        dpFechaNacimiento.MaximumDate = DateTime.Today;
        dpFechaNacimiento.Date = DateTime.Today.AddYears(-18);
        ActualizarEdad();
    }

    // ------------------------------------------------------------------
    //  Ciclo de vida
    // ------------------------------------------------------------------
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await ActualizarTotalAsync();

            // ¿La pantalla de Reportes pidió editar a alguien?
            if (_sesion.MatriculaPendiente is { } matricula)
            {
                _sesion.MatriculaPendiente = null;
                await CargarParaEdicionAsync(matricula);
            }
        }
        catch (Exception ex)
        {
            await Alerta("Error", ex.Message);
        }
    }

    // ------------------------------------------------------------------
    //  Eventos de los controles del formulario
    // ------------------------------------------------------------------
    private void OnMatriculaCompleted(object? sender, EventArgs e) => txtNombre.Focus();

    private void OnFechaSeleccionada(object? sender, DateChangedEventArgs e) => ActualizarEdad();

    private void OnDireccionChanged(object? sender, TextChangedEventArgs e)
        => lblContador.Text = $"{e.NewTextValue?.Length ?? 0}/250";

    private void OnTelefonoUnfocused(object? sender, FocusEventArgs e)
        => txtTelefono.Text = FormatearTelefono(txtTelefono.Text);

    private void OnConfirmarChanged(object? sender, CheckedChangedEventArgs e)
        => btnGuardar.IsEnabled = e.Value;

    private void OnConfirmarTapped(object? sender, TappedEventArgs e)
        => chkConfirmar.IsChecked = !chkConfirmar.IsChecked;

    private void ActualizarEdad()
    {
        var nacimiento = FechaSeleccionada.Date;
        var hoy = DateTime.Today;
        var edad = hoy.Year - nacimiento.Year;
        if (nacimiento > hoy.AddYears(-edad)) edad--;
        lblEdad.Text = $"{edad} años";
    }

    // ------------------------------------------------------------------
    //  Fotografía
    // ------------------------------------------------------------------
    private async void OnFotoClicked(object? sender, EventArgs e)
    {
        var opcion = await DisplayActionSheet(
            "Fotografía del estudiante",
            "Cancelar",
            _fotoActual is null ? null : "Quitar foto",
            "Tomar foto con la cámara",
            "Elegir de la galería");

        switch (opcion)
        {
            case "Tomar foto con la cámara": await TomarFotoAsync(); break;
            case "Elegir de la galería": await ElegirFotoAsync(); break;
            case "Quitar foto": QuitarFoto(); break;
        }
    }

    private async void OnTomarFotoClicked(object? sender, EventArgs e) => await TomarFotoAsync();

    private async void OnElegirFotoClicked(object? sender, EventArgs e) => await ElegirFotoAsync();

    private void OnQuitarFotoClicked(object? sender, EventArgs e) => QuitarFoto();

    private async Task TomarFotoAsync()
    {
        try
        {
            if (!MediaPicker.Default.IsCaptureSupported)
            {
                await Alerta("Cámara no disponible", "Este dispositivo no permite tomar fotos. Use la opción Galería.");
                return;
            }

            var archivo = await MediaPicker.Default.CapturePhotoAsync();
            await AsignarFotoAsync(archivo);
        }
        catch (PermissionException)
        {
            await Alerta("Permiso denegado", "Active el permiso de cámara para esta aplicación en la configuración del dispositivo.");
        }
        catch (FeatureNotSupportedException)
        {
            await Alerta("Cámara no disponible", "Este dispositivo no admite la captura de fotos.");
        }
        catch (Exception ex)
        {
            await Alerta("Error con la cámara", ex.Message);
        }
    }

    private async Task ElegirFotoAsync()
    {
        try
        {
            var archivo = await MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions
            {
                Title = "Seleccione la fotografía"
            });
            await AsignarFotoAsync(archivo);
        }
        catch (PermissionException)
        {
            await Alerta("Permiso denegado", "Active el permiso de acceso a fotos para esta aplicación.");
        }
        catch (Exception ex)
        {
            await Alerta("Error al elegir la foto", ex.Message);
        }
    }

    private async Task AsignarFotoAsync(FileResult? archivo)
    {
        if (archivo is null) return; // el usuario canceló

        var nueva = await AlmacenFotos.GuardarAsync(archivo);

        // Si había una foto nueva todavía sin guardar, se descarta
        if (_fotoActual is not null && _fotoActual != _fotoOriginal)
            AlmacenFotos.Eliminar(_fotoActual);

        _fotoActual = nueva;
        imgFoto.Source = ImageSource.FromFile(AlmacenFotos.RutaCompleta(nueva));
    }

    private void QuitarFoto()
    {
        if (_fotoActual is not null && _fotoActual != _fotoOriginal)
            AlmacenFotos.Eliminar(_fotoActual);

        _fotoActual = null;
        imgFoto.Source = ImageSource.FromFile("avatar.png");
    }

    // ------------------------------------------------------------------
    //  Guardar / Limpiar / Eliminar
    // ------------------------------------------------------------------
    private async void OnGuardarClicked(object? sender, EventArgs e)
    {
        var error = Validar();
        if (error is not null)
        {
            await Alerta("Revise los datos", error);
            return;
        }

        aiGuardando.IsRunning = true;
        btnGuardar.IsEnabled = false;

        try
        {
            var estudiante = new Estudiante
            {
                Matricula = txtMatricula.Text!.Trim().ToUpperInvariant(),
                Nombre = txtNombre.Text!.Trim(),
                FechaNacimiento = FechaSeleccionada.Date,
                Direccion = txtDireccion.Text!.Trim(),
                Telefono = FormatearTelefono(txtTelefono.Text),
                Fotografia = _fotoActual
            };

            if (_esEdicion)
            {
                await _db.ActualizarAsync(estudiante);

                // Si se cambió la foto, se borra el archivo anterior
                if (_fotoOriginal is not null && _fotoOriginal != _fotoActual)
                    AlmacenFotos.Eliminar(_fotoOriginal);
            }
            else
            {
                if (await _db.ExisteAsync(estudiante.Matricula))
                {
                    await Alerta("Matrícula duplicada", $"Ya existe un estudiante con la matrícula {estudiante.Matricula}.");
                    return;
                }
                await _db.InsertarAsync(estudiante);
            }

            _fotoOriginal = _fotoActual; // la foto ya quedó guardada en la BD
            await ActualizarTotalAsync();

            if (_esEdicion)
            {
                await Alerta("Actualizado", $"Los datos de {estudiante.Nombre} fueron actualizados.");
                LimpiarFormulario();
                await Shell.Current.GoToAsync("//Reporte");
            }
            else
            {
                await Alerta("Guardado", $"{estudiante.Nombre} fue registrado correctamente.");
                if (swLimpiar.IsToggled)
                    LimpiarFormulario();
                else
                    CambiarModo(edicion: true); // el registro ya existe: un nuevo "Guardar" lo actualiza
            }
        }
        catch (Exception ex)
        {
            await Alerta("No se pudo guardar", ex.Message);
        }
        finally
        {
            aiGuardando.IsRunning = false;
            btnGuardar.IsEnabled = chkConfirmar.IsChecked;
        }
    }

    private void OnLimpiarClicked(object? sender, EventArgs e) => LimpiarFormulario();

    private async void OnEliminarClicked(object? sender, EventArgs e)
    {
        if (!_esEdicion) return;

        var matricula = txtMatricula.Text?.Trim() ?? string.Empty;
        var confirmado = await DisplayAlert(
            "Eliminar estudiante",
            $"¿Eliminar la matrícula {matricula}? Esta acción no se puede deshacer.",
            "Sí, eliminar",
            "Cancelar");

        if (!confirmado) return;

        try
        {
            await _db.EliminarAsync(matricula);
            AlmacenFotos.Eliminar(_fotoOriginal);
            LimpiarFormulario();
            await ActualizarTotalAsync();
        }
        catch (Exception ex)
        {
            await Alerta("No se pudo eliminar", ex.Message);
        }
    }

    // ------------------------------------------------------------------
    //  Cargar un estudiante para editarlo
    // ------------------------------------------------------------------
    private async Task CargarParaEdicionAsync(string matricula)
    {
        var estudiante = await _db.ObtenerPorMatriculaAsync(matricula);
        if (estudiante is null)
        {
            await Alerta("No encontrado", $"La matrícula {matricula} ya no existe.");
            return;
        }

        LimpiarFormulario();

        txtMatricula.Text = estudiante.Matricula;
        txtNombre.Text = estudiante.Nombre;
        dpFechaNacimiento.Date = estudiante.FechaNacimiento;
        txtDireccion.Text = estudiante.Direccion;
        txtTelefono.Text = estudiante.Telefono;

        _fotoOriginal = estudiante.Fotografia;
        _fotoActual = estudiante.TieneFoto ? estudiante.Fotografia : null;
        imgFoto.Source = estudiante.Foto;

        ActualizarEdad();
        CambiarModo(edicion: true);
    }

    // ------------------------------------------------------------------
    //  Utilidades
    // ------------------------------------------------------------------
    private void CambiarModo(bool edicion)
    {
        _esEdicion = edicion;
        txtMatricula.IsEnabled = !edicion;      // la matrícula es la clave: no se cambia al editar
        btnEliminar.IsVisible = edicion;
        lblModo.Text = edicion
            ? $"Editando la matrícula {txtMatricula.Text}"
            : "Nuevo registro";
    }

    private void LimpiarFormulario()
    {
        // Si se eligió una foto nueva que no llegó a guardarse, se borra el archivo
        if (_fotoActual is not null && _fotoActual != _fotoOriginal)
            AlmacenFotos.Eliminar(_fotoActual);

        _fotoActual = null;
        _fotoOriginal = null;
        imgFoto.Source = ImageSource.FromFile("avatar.png");

        txtMatricula.Text = string.Empty;
        txtNombre.Text = string.Empty;
        txtDireccion.Text = string.Empty;
        txtTelefono.Text = string.Empty;
        dpFechaNacimiento.Date = DateTime.Today.AddYears(-18);
        chkConfirmar.IsChecked = false;

        ActualizarEdad();
        CambiarModo(edicion: false);
    }

    private string? Validar()
    {
        var matricula = txtMatricula.Text?.Trim() ?? string.Empty;
        if (!Regex.IsMatch(matricula, @"^[A-Za-z0-9\-]{3,20}$"))
            return "La matrícula es obligatoria: de 3 a 20 caracteres entre letras, números y guiones.";

        if ((txtNombre.Text?.Trim().Length ?? 0) < 3)
            return "Escriba el nombre completo del estudiante.";

        if (FechaSeleccionada.Date > DateTime.Today)
            return "La fecha de nacimiento no puede ser futura.";

        if (string.IsNullOrWhiteSpace(txtDireccion.Text))
            return "La dirección es obligatoria.";

        if (SoloDigitos(txtTelefono.Text).Length != 10)
            return "El teléfono debe tener 10 dígitos. Ejemplo: 809-555-1234.";

        return null;
    }

    private static string SoloDigitos(string? texto) =>
        new((texto ?? string.Empty).Where(char.IsDigit).ToArray());

    private static string FormatearTelefono(string? texto)
    {
        var d = SoloDigitos(texto);
        return d.Length == 10
            ? $"{d[..3]}-{d.Substring(3, 3)}-{d[6..]}"
            : texto?.Trim() ?? string.Empty;
    }

    private async Task ActualizarTotalAsync()
    {
        var total = await _db.ContarAsync();
        lblTotal.Text = $"Estudiantes registrados: {total}";
    }

    private Task Alerta(string titulo, string mensaje) => DisplayAlert(titulo, mensaje, "Aceptar");
}