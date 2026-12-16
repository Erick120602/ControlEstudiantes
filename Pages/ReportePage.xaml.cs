using ControlEstudiantes.Models;
using ControlEstudiantes.Services;
using static Microsoft.Maui.ApplicationModel.Permissions;

namespace ControlEstudiantes.Pages;

public partial class ReportePage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly SesionEdicion _sesion;
    private List<Estudiante> _todos = new();

    private static readonly string[] TiposReporte =
    {
        "Listado general",
        "Cumpleañeros del mes",
        "Menores de 18 años",
        "Mayores de edad (18+)"
    };

    private static readonly string[] Ordenes =
    {
        "Matrícula",
        "Nombre (A-Z)",
        "Más jóvenes primero",
        "Mayores primero"
    };

    public ReportePage(DatabaseService db, SesionEdicion sesion)
    {
        InitializeComponent();
        _db = db;
        _sesion = sesion;

        pkReporte.ItemsSource = TiposReporte;
        pkOrden.ItemsSource = Ordenes;
        pkReporte.SelectedIndex = 0;
        pkOrden.SelectedIndex = 0;
        rbLista.IsChecked = true;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync();
    }

    // ------------------------------------------------------------------
    //  Carga de datos desde SQLite
    // ------------------------------------------------------------------
    private async Task CargarAsync()
    {
        aiCargando.IsRunning = true;
        try
        {
            _todos = await _db.ObtenerTodosAsync();
            AplicarFiltros();
        }
        catch (Exception ex)
        {
            await Alerta("Error al cargar", ex.Message);
        }
        finally
        {
            aiCargando.IsRunning = false;
            rvEstudiantes.IsRefreshing = false;
        }
    }

    private async void OnRefreshing(object? sender, EventArgs e) => await CargarAsync();

    // ------------------------------------------------------------------
    //  Filtros y ordenamiento (se calculan en memoria sobre la lista cargada)
    // ------------------------------------------------------------------
    private void OnBuscarTextChanged(object? sender, TextChangedEventArgs e) => AplicarFiltros();

    private void OnFiltroChanged(object? sender, EventArgs e) => AplicarFiltros();

    private void OnSoloFotoToggled(object? sender, ToggledEventArgs e) => AplicarFiltros();

    private void AplicarFiltros()
    {
        IEnumerable<Estudiante> consulta = _todos;

        var texto = sbBuscar.Text?.Trim();
        if (!string.IsNullOrEmpty(texto))
        {
            consulta = consulta.Where(e =>
                e.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
                e.Matricula.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
                e.Telefono.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
                e.Direccion.Contains(texto, StringComparison.OrdinalIgnoreCase));
        }

        if (swSoloFoto.IsToggled)
            consulta = consulta.Where(e => e.TieneFoto);

        consulta = pkReporte.SelectedIndex switch
        {
            1 => consulta.Where(e => e.FechaNacimiento.Month == DateTime.Today.Month),
            2 => consulta.Where(e => e.Edad < 18),
            3 => consulta.Where(e => e.Edad >= 18),
            _ => consulta
        };

        consulta = pkOrden.SelectedIndex switch
        {
            1 => consulta.OrderBy(e => e.Nombre),
            2 => consulta.OrderByDescending(e => e.FechaNacimiento),
            3 => consulta.OrderBy(e => e.FechaNacimiento),
            _ => consulta.OrderBy(e => e.Matricula)
        };

        var lista = consulta.ToList();
        cvEstudiantes.ItemsSource = lista;
        ActualizarResumen(lista);
    }

    private void ActualizarResumen(List<Estudiante> lista)
    {
        lblTotal.Text = $"👥 Mostrando {lista.Count} de {_todos.Count} estudiantes registrados";

        if (lista.Count == 0)
        {
            lblPromedio.Text = "🎂 Edad promedio: —";
            lblExtremos.Text = "↕ Menor / mayor: —";
            lblConFoto.Text = "📷 Con fotografía: 0 de 0";
            _ = pbFotos.ProgressTo(0, 250, Easing.CubicOut);
            return;
        }

        var promedio = lista.Average(e => e.Edad);
        var menor = lista.OrderBy(e => e.Edad).First();
        var mayor = lista.OrderByDescending(e => e.Edad).First();
        var conFoto = lista.Count(e => e.TieneFoto);

        lblPromedio.Text = $"🎂 Edad promedio: {promedio:F1} años";
        lblExtremos.Text = $"↕ Menor: {menor.Nombre} ({menor.Edad}) | Mayor: {mayor.Nombre} ({mayor.Edad})";
        lblConFoto.Text = $"📷 Con fotografía: {conFoto} de {lista.Count}";
        _ = pbFotos.ProgressTo((double)conFoto / lista.Count, 300, Easing.CubicOut);
    }

    // ------------------------------------------------------------------
    //  Opciones de vista
    // ------------------------------------------------------------------
    private void OnOpcionesClicked(object? sender, EventArgs e)
    {
        panelOpciones.IsVisible = !panelOpciones.IsVisible;
        btnOpciones.Text = panelOpciones.IsVisible
            ? "▲ Ocultar opciones de vista"
            : "▼ Mostrar opciones de vista";
    }

    private void OnVistaChanged(object? sender, CheckedChangedEventArgs e)
    {
        // Este evento se dispara en los dos RadioButton; solo actuamos con el que quedó marcado
        if (cvEstudiantes is null || sender is RadioButton { IsChecked: false })
            return;

        cvEstudiantes.ItemsLayout = rbCuadricula.IsChecked
            ? new GridItemsLayout(2, ItemsLayoutOrientation.Vertical)
            {
                VerticalItemSpacing = 8,
                HorizontalItemSpacing = 8
            }
            : new LinearItemsLayout(ItemsLayoutOrientation.Vertical)
            {
                ItemSpacing = 8
            };
    }

    // ------------------------------------------------------------------
    //  Acciones sobre un estudiante (tocar la tarjeta o deslizar)
    // ------------------------------------------------------------------
    private async void OnSeleccion(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not Estudiante estudiante)
            return;

        cvEstudiantes.SelectedItem = null; // permite volver a tocar el mismo elemento

        var opcion = await DisplayActionSheet(
            $"{estudiante.Nombre} ({estudiante.Matricula})",
            "Cancelar",
            "Eliminar",
            "Editar");

        if (opcion == "Editar")
            await EditarAsync(estudiante);
        else if (opcion == "Eliminar")
            await EliminarAsync(estudiante);
    }

    private async void OnEditarSwipe(object? sender, EventArgs e)
    {
        if ((sender as SwipeItem)?.BindingContext is Estudiante estudiante)
            await EditarAsync(estudiante);
    }

    private async void OnEliminarSwipe(object? sender, EventArgs e)
    {
        if ((sender as SwipeItem)?.BindingContext is Estudiante estudiante)
            await EliminarAsync(estudiante);
    }

    private async Task EditarAsync(Estudiante estudiante)
    {
        // Se deja la matrícula en el "buzón" y se cambia a la pestaña Registro
        _sesion.MatriculaPendiente = estudiante.Matricula;
        await Shell.Current.GoToAsync("//Registro");
    }

    private async Task EliminarAsync(Estudiante estudiante)
    {
        var confirmado = await DisplayAlert(
            "Eliminar estudiante",
            $"¿Eliminar a {estudiante.Nombre} ({estudiante.Matricula})? Esta acción no se puede deshacer.",
            "Sí, eliminar",
            "Cancelar");

        if (!confirmado) return;

        try
        {
            await _db.EliminarAsync(estudiante.Matricula);
            AlmacenFotos.Eliminar(estudiante.Fotografia);
            await CargarAsync();
        }
        catch (Exception ex)
        {
            await Alerta("No se pudo eliminar", ex.Message);
        }
    }

    private Task Alerta(string titulo, string mensaje) => DisplayAlert(titulo, mensaje, "Aceptar");
}