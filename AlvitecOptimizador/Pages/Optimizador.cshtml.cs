using AlvitecOptimizador.Helpers;
using AlvitecOptimizador.Models;
using AlvitecOptimizador.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace AlvitecOptimizador.Pages
{
    public class OptimizadorModel : PageModel
    {
        private readonly AlvitecContext _context;
        public OptimizadorModel(AlvitecContext context)
        {
            _context = context;
        }

        [BindProperty] public List<int?> AnchoLamina { get; set; }
        [BindProperty] public List<int?> AltoLamina { get; set; }
        [BindProperty] public List<int?> LaminasCantidad { get; set; }
        [BindProperty] public Proyecto Proyecto { get; set; }
        [BindProperty] public List<int?> CortesAncho { get; set; }
        [BindProperty] public List<int?> CortesAlto { get; set; }
        [BindProperty] public List<int?> CortesCantidad { get; set; }
        [BindProperty] public string ProyectoNombreEditado { get; set; }
        [BindProperty] public DateTime ProyectoFechaEditada { get; set; }
        [BindProperty] public string NombreProyecto { get; set; }
        [BindProperty] public int IdProyecto { get; set; }
        public List<UbicacionCorte> UbicacionesCorte { get; set; } = new();
        public List<Proyecto> Proyectos { get; set; } = new();
        public List<Lamina> LaminasOptimizadas { get; set; } = new();
        public List<Corte> CortesNoUbicados { get; set; } = new();
        [BindProperty]
        public bool MostrarBotonModificar { get; set; }

        // Una sola bandera por sesión/usuario, compartida por todos los métodos
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _banderas = new();

        // Clave por sesión (o por usuario si preferís)
        private string ClaveBanderaSesion => HttpContext.Session.Id ?? HttpContext.Connection.Id;

        //  Propiedad pública para que la vista sepa si hay operación en curso
        public bool OperacionEnCurso => _banderas.ContainsKey(ClaveBanderaSesion);

        // Toma atómica: true si la bandera se tomó; false si ya estaba ocupada
        private bool TryTomarBandera()
        {
            return _banderas.TryAdd(ClaveBanderaSesion, 1);
        }

        // Libera la bandera (idempotente)
        private void LiberarBandera()
        {
            _banderas.TryRemove(ClaveBanderaSesion, out _);
        }

        private async Task<IActionResult> EjecutarOperacion(Func<Task<IActionResult>> operacion)
        {
            if (!TryTomarBandera())
            {
                // Ya hay otra operación en curso , pedimos confirmación
                TempData["OperacionPendiente"] = true;
                return RedirectToPage();
            }

            try
            {
                return await operacion();
            }
            finally
            {
                LiberarBandera();
            }
        }

        public IActionResult OnPostConfirmar(bool continuar)
        {
            if (continuar)
            {
                // Cancela la operación actual para que se pueda ejecutar la nueva
                LiberarBandera();
            }

            // Redirige para que el usuario vuelva a hacer clic en Optimizar
            return RedirectToPage();
        }


        public void OnGet()
        {
            UbicacionesCorte = HttpContext.Session.GetObject<List<UbicacionCorte>>("Ubicaciones") ?? new List<UbicacionCorte>();
            LaminasOptimizadas = HttpContext.Session.GetObject<List<Lamina>>("Laminas") ?? new List<Lamina>();
            CortesNoUbicados = HttpContext.Session.GetObject<List<Corte>>("CortesNoUbicados") ?? new List<Corte>();
            AnchoLamina = HttpContext.Session.GetObject<List<int?>>("Form_AnchoLamina") ?? new();
            AltoLamina = HttpContext.Session.GetObject<List<int?>>("Form_AltoLamina") ?? new();
            LaminasCantidad = HttpContext.Session.GetObject<List<int?>>("Form_LaminasCantidad") ?? new();
            CortesAncho = HttpContext.Session.GetObject<List<int?>>("Form_CortesAncho") ?? new();
            CortesAlto = HttpContext.Session.GetObject<List<int?>>("Form_CortesAlto") ?? new();
            CortesCantidad = HttpContext.Session.GetObject<List<int?>>("Form_CortesCantidad") ?? new();
            NombreProyecto = HttpContext.Session.GetString("NombreProyecto") ?? string.Empty;
            IdProyecto = HttpContext.Session.GetInt32("IdProyecto") ?? 0;

            MostrarBotonModificar = HttpContext.Session.GetString("MostrarBotonModificar") == "true";

            try
            {
                Proyectos = _context.Proyecto
                .AsNoTracking()
                .AsSplitQuery()
                .ToList();
            }
            catch
            {
                Proyectos = new List<Proyecto>();
            }

            inputsHtmlFormulario();
        }
        public async Task<IActionResult> OnPostOptimizar()
        {
            return await EjecutarOperacion(async () =>
            {
                // Construcción de listas de cortes
                var listaCortes = Enumerable.Range(0, CortesAncho?.Count ?? 0)
                    .Where(i => CortesAncho[i].GetValueOrDefault() > 0
                             && CortesAlto[i].GetValueOrDefault() > 0
                             && CortesCantidad[i].GetValueOrDefault() > 0)
                    .SelectMany(i => Enumerable.Range(0, CortesCantidad[i].Value)
                        .Select(_ => new Corte(CortesAncho[i].Value, CortesAlto[i].Value)))
                    .ToList();

                // Construcción de listas de láminas
                var listaLaminas = Enumerable.Range(0, AnchoLamina?.Count ?? 0)
                    .Where(i => AnchoLamina[i].GetValueOrDefault() > 0
                             && AltoLamina[i].GetValueOrDefault() > 0
                             && LaminasCantidad[i].GetValueOrDefault() > 0)
                    .SelectMany(i => Enumerable.Range(0, LaminasCantidad[i].Value)
                        .Select(_ => new Lamina(AnchoLamina[i].Value, AltoLamina[i].Value)))
                    .ToList();

                // Ejecutar optimización
                var servicio = new ServicioOptimizador();
                UbicacionesCorte = servicio.OptimizarCortesEnLaminas(listaLaminas, listaCortes);
                LaminasOptimizadas = listaLaminas;
                CortesNoUbicados = listaCortes;

                // Guardar en sesión
                HttpContext.Session.SetObject("Ubicaciones", UbicacionesCorte);
                HttpContext.Session.SetObject("Laminas", LaminasOptimizadas);
                HttpContext.Session.SetObject("CortesNoUbicados", CortesNoUbicados);
                HttpContext.Session.SetObject("Form_AnchoLamina", AnchoLamina);
                HttpContext.Session.SetObject("Form_AltoLamina", AltoLamina);
                HttpContext.Session.SetObject("Form_LaminasCantidad", LaminasCantidad);
                HttpContext.Session.SetObject("Form_CortesAncho", CortesAncho);
                HttpContext.Session.SetObject("Form_CortesAlto", CortesAlto);
                HttpContext.Session.SetObject("Form_CortesCantidad", CortesCantidad);

                return RedirectToPage();
            });
        }




        public async Task<IActionResult> OnPostAgregarProyecto()
        {
            return await EjecutarOperacion(async () =>
            {
                try
                {

                    var laminasSesion = HttpContext.Session.GetObject<List<Lamina>>("Laminas") ?? new();
                    var ubicacionesSesion = HttpContext.Session.GetObject<List<UbicacionCorte>>("Ubicaciones") ?? new();

                    if (laminasSesion.Count == 0 || ubicacionesSesion.Count == 0)
                    {
                        return RedirectToPage();
                    }

                    // Crear proyecto
                    var proyectoDb = new Proyecto
                    {
                        Nombre = string.IsNullOrWhiteSpace(Proyecto?.Nombre) ? "Proyecto sin nombre" : Proyecto.Nombre,
                        Fecha = Proyecto?.Fecha ?? DateTime.Now,
                        colLaminas = new List<Lamina>()
                    };

                    // Mapear TempId → Lamina
                    var mapaLaminas = laminasSesion.ToDictionary(
                        l => l.TempId,
                        l => new Lamina
                        {
                            Ancho = l.Ancho,
                            Alto = l.Alto,
                            colCortes = new List<Corte>()
                        }
                    );

                    proyectoDb.colLaminas.AddRange(mapaLaminas.Values);

                    // Mapear TempId → Corte para evitar duplicados
                    var mapaCortes = new Dictionary<Guid, Corte>();
                    var todasUbicaciones = new List<UbicacionCorte>();

                    foreach (var ubicacion in ubicacionesSesion)
                    {
                        var corteOriginal = ubicacion.CorteOriginal;
                        if (corteOriginal?.Lamina?.TempId == null) continue;

                        if (!mapaLaminas.TryGetValue(corteOriginal.Lamina.TempId, out var laminaDb))
                            continue;

                        if (!mapaCortes.TryGetValue(corteOriginal.TempId, out var corteDb))
                        {
                            corteDb = new Corte
                            {
                                Ancho = corteOriginal.Ancho,
                                Alto = corteOriginal.Alto,
                                colUbicaciones = new List<UbicacionCorte>()
                            };
                            laminaDb.colCortes.Add(corteDb);
                            mapaCortes[corteOriginal.TempId] = corteDb;
                        }

                        // Crear UbicacionCorte sin referencia circular a CorteOriginal
                        var ubic = new UbicacionCorte
                        {
                            X = ubicacion.X,
                            Y = ubicacion.Y
                        };
                        corteDb.colUbicaciones.Add(ubic);
                        todasUbicaciones.Add(ubic);
                    }

                    // Insertar todo en lote
                    _context.Proyecto.Add(proyectoDb);
                    await _context.SaveChangesAsync(); // EF insertará en cascada las láminas, cortes y ubicaciones

                    return RedirectToPage();

                }
                catch (ArgumentException ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostAgregarAsync - ArgumentException: {ex}");
                    TempData["MensajeError"] = "Se recibió un parámetro inválido al agregar el proyecto.";
                    return RedirectToPage();
                }
                catch (InvalidOperationException ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostAgregarAsync - InvalidOperationException: {ex}");
                    TempData["MensajeError"] = "Ocurrió un problema al guardar los datos del proyecto.";
                    return RedirectToPage();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostAgregarAsync - Excepción inesperada: {ex}");
                    TempData["MensajeError"] = "Ocurrió un error inesperado al agregar el proyecto.";
                    return RedirectToPage();
                }
            });
        }

        public async Task<IActionResult> OnPostSeleccionarAsync(int id)
        {
            return await EjecutarOperacion(async () =>
            {

                try
                {
                    var proyectoData = await _context.Proyecto
                        .AsNoTracking()
                        .Where(p => p.Id == id)
                        .Select(p => new
                        {
                            p.Id,
                            p.Nombre,
                            Laminas = p.colLaminas.Select(l => new
                            {
                                l.Ancho,
                                l.Alto,
                                Cortes = l.colCortes.Select(c => new
                                {
                                    c.Ancho,
                                    c.Alto,
                                    Ubicaciones = c.colUbicaciones.Select(u => new { u.X, u.Y }).ToList()
                                }).ToList()
                            }).ToList()
                        })
                        .FirstOrDefaultAsync();

                    if (proyectoData == null)
                    {
                        TempData["MensajeError"] = "El proyecto seleccionado ya no existe (posiblemente fue eliminado).";
                        return RedirectToPage();
                    }

                    IdProyecto = proyectoData.Id;
                    NombreProyecto = proyectoData.Nombre;

                    var laminasLista = new List<Lamina>();
                    var ubicacionesLista = new List<UbicacionCorte>();
                    var cortesNoUbicados = new List<Corte>();

                    var laminasAgrupadas = new Dictionary<(int Ancho, int Alto), int>();
                    var cortesAgrupados = new Dictionary<(int Ancho, int Alto), int>();

                    foreach (var laminaDto in proyectoData.Laminas)
                    {
                        var lamina = new Lamina { Ancho = laminaDto.Ancho, Alto = laminaDto.Alto, TempId = Guid.NewGuid() };
                        laminasLista.Add(lamina);

                        var keyLamina = (lamina.Ancho, lamina.Alto);
                        laminasAgrupadas[keyLamina] = laminasAgrupadas.TryGetValue(keyLamina, out var countL) ? countL + 1 : 1;

                        foreach (var corteDto in laminaDto.Cortes)
                        {
                            var corte = new Corte { Ancho = corteDto.Ancho, Alto = corteDto.Alto, Lamina = lamina };

                            var keyCorte = (corte.Ancho, corte.Alto);
                            cortesAgrupados[keyCorte] = cortesAgrupados.TryGetValue(keyCorte, out var countC) ? countC + 1 : 1;

                            if (corteDto.Ubicaciones.Any())
                            {
                                foreach (var u in corteDto.Ubicaciones)
                                    ubicacionesLista.Add(new UbicacionCorte(u.X, u.Y, corte));
                            }
                            else
                            {
                                cortesNoUbicados.Add(corte);
                            }
                        }
                    }

                    HttpContext.Session.SetObject("Laminas", laminasLista);
                    HttpContext.Session.SetObject("Ubicaciones", ubicacionesLista);
                    HttpContext.Session.SetObject("CortesNoUbicados", cortesNoUbicados);

                    HttpContext.Session.SetObject("Form_AnchoLamina", laminasAgrupadas.Keys.Select(k => (int?)k.Ancho).ToList());
                    HttpContext.Session.SetObject("Form_AltoLamina", laminasAgrupadas.Keys.Select(k => (int?)k.Alto).ToList());
                    HttpContext.Session.SetObject("Form_LaminasCantidad", laminasAgrupadas.Values.Select(v => (int?)v).ToList());

                    HttpContext.Session.SetObject("Form_CortesAncho", cortesAgrupados.Keys.Select(k => (int?)k.Ancho).ToList());
                    HttpContext.Session.SetObject("Form_CortesAlto", cortesAgrupados.Keys.Select(k => (int?)k.Alto).ToList());
                    HttpContext.Session.SetObject("Form_CortesCantidad", cortesAgrupados.Values.Select(v => (int?)v).ToList());

                    HttpContext.Session.SetString("NombreProyecto", NombreProyecto);
                    HttpContext.Session.SetInt32("IdProyecto", IdProyecto);

                    MostrarBotonModificar = true;
                    HttpContext.Session.SetString("MostrarBotonModificar", "true");

                    return RedirectToPage();
                }
                catch (ArgumentException ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostSeleccionarAsync - ArgumentException: {ex}");
                    TempData["MensajeError"] = "Se recibió un parámetro inválido al seleccionar el proyecto.";
                    return RedirectToPage();
                }
                catch (InvalidOperationException ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostSeleccionarAsync - InvalidOperationException: {ex}");
                    TempData["MensajeError"] = "Ocurrió un problema al consultar los datos del proyecto.";
                    return RedirectToPage();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostSeleccionarAsync - Excepción inesperada: {ex}");
                    TempData["MensajeError"] = "Ocurrió un error inesperado al seleccionar el proyecto.";
                    return RedirectToPage();
                }
            });
        }

        public IActionResult OnPostReset()
        {
            UbicacionesCorte = new List<UbicacionCorte>();
            LaminasOptimizadas = new List<Lamina>();
            CortesNoUbicados = new List<Corte>();
            AnchoLamina = new List<int?>();
            AltoLamina = new List<int?>();
            LaminasCantidad = new List<int?>();
            CortesAncho = new List<int?>();
            CortesAlto = new List<int?>();
            CortesCantidad = new List<int?>();
            NombreProyecto = string.Empty;
            IdProyecto = 0;

            // Botón en false
            MostrarBotonModificar = false;

            // Limpiar todas las claves de sesión relacionadas
            HttpContext.Session.Remove("Ubicaciones");
            HttpContext.Session.Remove("Laminas");
            HttpContext.Session.Remove("CortesNoUbicados");
            HttpContext.Session.Remove("Form_AnchoLamina");
            HttpContext.Session.Remove("Form_AltoLamina");
            HttpContext.Session.Remove("Form_LaminasCantidad");
            HttpContext.Session.Remove("Form_CortesAncho");
            HttpContext.Session.Remove("Form_CortesAlto");
            HttpContext.Session.Remove("Form_CortesCantidad");
            HttpContext.Session.Remove("NombreProyecto");
            HttpContext.Session.Remove("IdProyecto");
            HttpContext.Session.Remove("MostrarBotonModificar");

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostEliminar(int id)
        {
            try
            {
                if (!await VerificarConexionBDAsync())
                {
                    return RedirectToPage();
                }

                var proyecto = await _context.Proyecto.FindAsync(id);
                if (proyecto != null)
                {
                    _context.Proyecto.Remove(proyecto);
                    await _context.SaveChangesAsync();
                    TempData["MensajeExito"] = "Proyecto eliminado correctamente.";
                }
                else
                {
                    TempData["MensajeInfo"] = "No se encontró el proyecto especificado.";
                }

                return RedirectToPage();
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
            {
                System.Diagnostics.Trace.TraceError($"OnPostEliminar - DbUpdateException: {ex}");
                TempData["MensajeError"] = "Ocurrió un error al actualizar la base de datos al intentar eliminar el proyecto.";
                return RedirectToPage();
            }
            catch (ArgumentException ex)
            {
                System.Diagnostics.Trace.TraceError($"OnPostEliminar - ArgumentException: {ex}");
                TempData["MensajeError"] = "Se recibió un parámetro inválido.";
                return RedirectToPage();
            }
            catch (InvalidOperationException ex)
            {
                System.Diagnostics.Trace.TraceError($"OnPostEliminar - InvalidOperationException: {ex}");
                TempData["MensajeError"] = "La operación de eliminación no se pudo completar.";
                return RedirectToPage();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError($"OnPostEliminar - Excepción inesperada: {ex}");
                TempData["MensajeError"] = "Ocurrió un error inesperado al eliminar el proyecto.";
                return RedirectToPage();
            }
        }


        public async Task<IActionResult> OnPostModificarAsync()
        {
            return await EjecutarOperacion(async () =>
            {
                try
                {
                    var idProyecto = HttpContext.Session.GetInt32("IdProyecto") ?? 0;

                    // Traer solo el proyecto (sin Includes pesados)
                    var proyectoDb = await _context.Proyecto
                        .FirstOrDefaultAsync(p => p.Id == idProyecto);

                    if (proyectoDb == null)
                    {
                        TempData["Error"] = "No se encontró el proyecto para modificar.";
                        return RedirectToPage();
                    }

                    // Obtener datos de sesión
                    var laminasSesion = HttpContext.Session.GetObject<List<Lamina>>("Laminas") ?? new();
                    var ubicacionesSesion = HttpContext.Session.GetObject<List<UbicacionCorte>>("Ubicaciones") ?? new();

                    // Actualizar nombre
                    proyectoDb.Nombre = NombreProyecto;

                    // Eliminar láminas (cascada borra cortes y ubicaciones)
                    await _context.Database.ExecuteSqlRawAsync(
                        "DELETE FROM Lamina WHERE ProyectoId = {0};", idProyecto);

                    // Reconstruir láminas y cortes desde sesión
                    var mapaLaminas = laminasSesion.ToDictionary(
                        l => l.TempId,
                        l => new Lamina
                        {
                            ProyectoId = idProyecto,
                            Ancho = l.Ancho,
                            Alto = l.Alto,
                            colCortes = new List<Corte>()
                        }
                    );

                    var mapaCortes = new Dictionary<Guid, Corte>();

                    foreach (var ubicacion in ubicacionesSesion)
                    {
                        var corteOrig = ubicacion.CorteOriginal;
                        if (corteOrig?.Lamina == null) continue;

                        if (!mapaLaminas.TryGetValue(corteOrig.Lamina.TempId, out var laminaDb)) continue;

                        if (!mapaCortes.TryGetValue(corteOrig.TempId, out var corteDb))
                        {
                            corteDb = new Corte
                            {
                                Ancho = corteOrig.Ancho,
                                Alto = corteOrig.Alto,
                                colUbicaciones = new List<UbicacionCorte>()
                            };
                            laminaDb.colCortes.Add(corteDb);
                            mapaCortes[corteOrig.TempId] = corteDb;
                        }

                        corteDb.colUbicaciones.Add(new UbicacionCorte
                        {
                            X = ubicacion.X,
                            Y = ubicacion.Y
                        });
                    }

                    await _context.Lamina.AddRangeAsync(mapaLaminas.Values);
                    await _context.SaveChangesAsync();

                    MostrarBotonModificar = false;
                    TempData["MensajeExito"] = "La modificación se realizó exitosamente.";

                    return await OnPostSeleccionarAsync(idProyecto);
                }
                catch (ArgumentException ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostModificarAsync - ArgumentException: {ex}");
                    TempData["MensajeError"] = "Se recibió un parámetro inválido al modificar el proyecto.";
                    return RedirectToPage();
                }
                catch (InvalidOperationException ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostModificarAsync - InvalidOperationException: {ex}");
                    TempData["MensajeError"] = "Ocurrió un problema al actualizar los datos del proyecto.";
                    return RedirectToPage();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError($"OnPostModificarAsync - Excepción inesperada: {ex}");
                    TempData["MensajeError"] = "Ocurrió un error inesperado al modificar el proyecto.";
                    return RedirectToPage();

                }
            });
        }

        public void inputsHtmlFormulario()
        {
            int minimo = 5;

            AnchoLamina ??= new List<int?>();
            AltoLamina ??= new List<int?>();
            LaminasCantidad ??= new List<int?>();

            CortesAncho ??= new List<int?>();
            CortesAlto ??= new List<int?>();
            CortesCantidad ??= new List<int?>();

            while (AnchoLamina.Count < minimo) AnchoLamina.Add(null);
            while (AltoLamina.Count < minimo) AltoLamina.Add(null);
            while (LaminasCantidad.Count < minimo) LaminasCantidad.Add(null);

            while (CortesAncho.Count < minimo) CortesAncho.Add(null);
            while (CortesAlto.Count < minimo) CortesAlto.Add(null);
            while (CortesCantidad.Count < minimo) CortesCantidad.Add(null);
        }

        public  async Task<IActionResult> OnPostImportarArchivos(IFormFile archivo)
        {
            return await EjecutarOperacion(async () =>
            {
                try
                {
                    if (archivo == null || archivo.Length == 0)
                    {
                        OnGet();
                        return Page();
                    }

                    var extensionesPermitidasPdf = new[] { ".pdf" };
                    var extensionesPermitidasExcel = new[] { ".xlsx" };

                    var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();

                    bool esPdf = extensionesPermitidasPdf.Contains(extension);
                    bool esExcel = extensionesPermitidasExcel.Contains(extension);

                    if (esPdf)
                    {
                        TempData["MensajeExito"] = "Importación realizada con éxito.";
                        imortarArchivoPdf(archivo);
                    }
                    else if (esExcel)
                    {
                        TempData["MensajeExito"] = "Importación realizada con éxito.";
                        ImportarHojaExcel(archivo);
                    }

                    return RedirectToPage();
                }
                catch (ArgumentNullException ex)
                {
                    // Parámetro o archivo nulo inesperado
                    System.Diagnostics.Trace.TraceError($"OnPostImportarArchivos - ArgumentNullException: {ex}");
                    TempData["MensajeError"] = "No se recibió un archivo válido.";
                    OnGet();
                    return Page();
                }
                catch (IOException ex)
                {
                    // Errores de lectura/escritura
                    System.Diagnostics.Trace.TraceError($"OnPostImportarArchivos - IOException: {ex}");
                    TempData["MensajeError"] = "Ocurrió un error al leer el archivo.";
                    OnGet();
                    return Page();
                }
                catch (UnauthorizedAccessException ex)
                {
                    // Problemas de permisos
                    System.Diagnostics.Trace.TraceError($"OnPostImportarArchivos - UnauthorizedAccessException: {ex}");
                    TempData["MensajeError"] = "No tiene permisos para acceder al archivo.";
                    OnGet();
                    return Page();
                }
                catch (Exception ex)
                {
                    // Excepción general
                    System.Diagnostics.Trace.TraceError($"OnPostImportarArchivos - Exception inesperada: {ex}");
                    TempData["MensajeError"] = "Ocurrió un error inesperado al procesar el archivo.";
                    OnGet();
                    return Page();
                }
            });
        }
        public void imortarArchivoPdf(IFormFile archivo)
        {
            var Cantidad = new List<string>();
            var Descripcion = new List<string>();
            var Tipologia = new List<string>();
            var Medidas = new List<string>();
            var CortesAncho = new List<int?>();
            var CortesAlto = new List<int?>();

            using var ms = new MemoryStream();
            archivo.CopyTo(ms);
            ms.Position = 0;
            using var doc = PdfDocument.Open(ms);

            // patrón que admite decimales con coma en ancho/alto (pero luego ignoramos la parte decimal)
            var medidaPattern = @"\b(\d+(?:,\d+)?)\s*[xX]\s*(\d+(?:,\d+)?)\b";

            foreach (var page in doc.GetPages())
            {
                var words = page.GetWords().ToList();
                var headers = words
                    .Where(w => new[] { "Cantidad", "Descripción", "Tipología", "Medidas" }
                                .Contains(w.Text, StringComparer.OrdinalIgnoreCase))
                    .OrderBy(w => w.BoundingBox.Left)
                    .ToList();
                if (headers.Count < 4)
                    continue;

                // Ordenar headers por su Left (por si vienen desordenados)
                headers = headers.OrderBy(h => h.BoundingBox.Left).ToList();

                // Calcular límites entre columnas: entre RIGHT de header[i] y LEFT de header[i+1]
                var headerRights = headers.Select(h => h.BoundingBox.Right).ToArray();
                var headerLefts = headers.Select(h => h.BoundingBox.Left).ToArray();
                var limites = new List<double> { double.MinValue };
                for (int i = 0; i < headerRights.Length - 1; i++)
                {
                    limites.Add((headerRights[i] + headerLefts[i + 1]) / 2.0);
                }
                limites.Add(double.MaxValue);

                // Calcular posición Y del header (usamos el primer header encontrado)
                double yHeader = headers.First().BoundingBox.Bottom;

                // Agrupar palabras que están por encima del header (contenido de la tabla)
                // agrupamos por Bottom redondeado (fallback simple)
                var filas = words
                    .Where(w => w.BoundingBox.Bottom < yHeader - 1)
                    .GroupBy(w => Math.Round(w.BoundingBox.Bottom, 0))
                    .OrderByDescending(g => g.Key);

                foreach (var fila in filas)
                {
                    var rowWords = fila.ToList();
                    var textosCol = new string[4];

                    // Asignar palabras a columnas según dónde EMPIEZA la palabra (Left)
                    for (int col = 0; col < 4; col++)
                    {
                        var linea = rowWords
                            .Where(w =>
                            {
                                var left = w.BoundingBox.Left;
                                return left > limites[col] && left <= limites[col + 1];
                            })
                            .OrderBy(w => w.BoundingBox.Left)
                            .Select(w => w.Text);

                        textosCol[col] = string.Join(" ", linea).Trim();
                    }

                    // Si no detectó medida en la columna 4, buscar patrón "100x200" (ahora admite coma decimal) en toda la fila
                    if (string.IsNullOrWhiteSpace(textosCol[3]))
                    {
                        var filaTexto = string.Join(" ", rowWords.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
                        var match = Regex.Match(filaTexto, medidaPattern, RegexOptions.IgnoreCase);
                        if (match.Success)
                        {
                            textosCol[3] = match.Value.Trim();

                            // eliminar la medida encontrada del texto de Tipología si está pegada
                            if (!string.IsNullOrWhiteSpace(textosCol[2]))
                            {
                                textosCol[2] = Regex.Replace(
                                    textosCol[2],
                                    Regex.Escape(match.Value),
                                    "",
                                    RegexOptions.IgnoreCase
                                ).Trim();
                            }
                        }
                    }

                    // Si aún no hay medida, intentar extraerla de la columna 3 (Tipología)
                    if (string.IsNullOrWhiteSpace(textosCol[3]) && !string.IsNullOrWhiteSpace(textosCol[2]))
                    {
                        var posible = Regex.Match(textosCol[2], medidaPattern, RegexOptions.IgnoreCase);
                        if (posible.Success)
                        {
                            textosCol[3] = posible.Value.Trim();
                            textosCol[2] = Regex.Replace(
                                textosCol[2],
                                Regex.Escape(posible.Value),
                                "",
                                RegexOptions.IgnoreCase
                            ).Trim();
                        }
                    }

                    // Guardar resultados (asegurar que no sean nulos)
                    Cantidad.Add(textosCol[0] ?? "");
                    Descripcion.Add(textosCol[1] ?? "");
                    Tipologia.Add(textosCol[2] ?? "");
                    Medidas.Add(textosCol[3] ?? "");

                    // Parseo robusto de medidas con regex: extraer dos números alrededor de la 'x'
                    if (!string.IsNullOrWhiteSpace(textosCol[3]))
                    {
                        var m = Regex.Match(textosCol[3], @"\b(\d+(?:,\d+)?)\s*[xX]\s*(\d+(?:,\d+)?)\b", RegexOptions.IgnoreCase);
                        if (m.Success)
                        {
                            // Tomar la parte entera antes de la coma (ignorar la coma y decimales)
                            string anchoStr = m.Groups[1].Value.Split(',')[0].Trim();
                            string altoStr = m.Groups[2].Value.Split(',')[0].Trim();

                            if (int.TryParse(anchoStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ancho) &&
                                int.TryParse(altoStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int alto))
                            {
                                CortesAncho.Add(ancho);
                                CortesAlto.Add(alto);
                            }
                            else
                            {
                                CortesAncho.Add(null);
                                CortesAlto.Add(null);
                            }
                        }
                        else
                        {
                            CortesAncho.Add(null);
                            CortesAlto.Add(null);
                        }
                    }
                    else
                    {
                        CortesAncho.Add(null);
                        CortesAlto.Add(null);
                    }
                }
            }




            // Guardar en sesión (manteniendo lo anterior)
            var cantidadExistente = HttpContext.Session.GetObject<List<string>>("Form_CortesCantidad") ?? new List<string>();
            cantidadExistente.AddRange(Cantidad);
            HttpContext.Session.SetObject("Form_CortesCantidad", cantidadExistente);

            var anchoExistente = HttpContext.Session.GetObject<List<int?>>("Form_CortesAncho") ?? new List<int?>();
            anchoExistente.AddRange(CortesAncho);
            HttpContext.Session.SetObject("Form_CortesAncho", anchoExistente);

            var altoExistente = HttpContext.Session.GetObject<List<int?>>("Form_CortesAlto") ?? new List<int?>();
            altoExistente.AddRange(CortesAlto);
            HttpContext.Session.SetObject("Form_CortesAlto", altoExistente);
        }


public void ImportarHojaExcel(IFormFile archivo)
    {
        var partesFormateadas = new List<string>();
        var cortesCantidad = new List<int?>();
        var cortesAncho = new List<int?>();
        var cortesAlto = new List<int?>();

        using (var stream = new MemoryStream())
        {
            archivo.CopyTo(stream);
            stream.Position = 0;

            IWorkbook workbook;
            if (Path.GetExtension(archivo.FileName).Equals(".xls", StringComparison.OrdinalIgnoreCase))
            {
                workbook = new HSSFWorkbook(stream); // Excel 97-2003
            }
            else
            {
                workbook = new XSSFWorkbook(stream); // Excel 2007+
            }

            var hoja = workbook.GetSheetAt(0); // Primera hoja

            // Helper local para parsear celda y tomar solo la parte entera antes de coma/punto
            int? ParseIntAntesDeDecimal(ICell cell)
            {
                if (cell == null) return null;

                // Si la celda es numérica, truncamos directamente
                if (cell.CellType == CellType.Numeric)
                {
                    double v = cell.NumericCellValue;
                    return (int)Math.Truncate(v);
                }

                // Si es fórmula, revisamos el resultado en caché
                if (cell.CellType == CellType.Formula)
                {
                    var cached = cell.CachedFormulaResultType;
                    if (cached == CellType.Numeric)
                    {
                        return (int)Math.Truncate(cell.NumericCellValue);
                    }
                    if (cached == CellType.String)
                    {
                        // caerá en el procesamiento de cadena más abajo
                    }
                }

                // Tomar como texto
                string s = cell.ToString();
                if (string.IsNullOrWhiteSpace(s)) return null;
                s = s.Trim();

                // Preferimos tratar la coma como separador decimal (locale español).
                // Si hay coma, tomar lo que está antes. Si no hay coma pero hay punto, tomar lo que está antes del punto.
                string antes;
                if (s.Contains(","))
                {
                    antes = s.Split(',')[0];
                }
                else if (s.Contains("."))
                {
                    antes = s.Split('.')[0];
                }
                else
                {
                    antes = s;
                }

                // Quitar separadores de miles comunes (espacios y puntos que hayan quedado)
                antes = antes.Replace(" ", "").Replace(".", "");

                // Eliminar todo lo que no sea dígito o signo negativo
                antes = Regex.Replace(antes, @"[^\d\-]", "");

                if (string.IsNullOrWhiteSpace(antes)) return null;

                if (int.TryParse(antes, NumberStyles.Integer, CultureInfo.InvariantCulture, out int resultado))
                {
                    return resultado;
                }

                return null;
            }

            // Comienza en la fila 1 (índice 0 es cabecera)
            for (int i = 1; i <= hoja.LastRowNum; i++)
            {
                var fila = hoja.GetRow(i);
                if (fila == null) break;

                var celCant = fila.GetCell(2); // Columna C
                var celAncho = fila.GetCell(3); // Columna D
                var celAlto = fila.GetCell(4);  // Columna E

                // Si está todo vacío, salir
                if ((celCant == null || string.IsNullOrWhiteSpace(celCant.ToString())) &&
                    (celAncho == null || string.IsNullOrWhiteSpace(celAncho.ToString())) &&
                    (celAlto == null || string.IsNullOrWhiteSpace(celAlto.ToString())))
                    break;

                var cant = ParseIntAntesDeDecimal(celCant);
                var anch = ParseIntAntesDeDecimal(celAncho);
                var alt = ParseIntAntesDeDecimal(celAlto);

                if (cant.HasValue && anch.HasValue && alt.HasValue)
                {
                    partesFormateadas.Add($"{cant.Value} - {anch.Value} x {alt.Value} -");
                    cortesCantidad.Add(cant);
                    cortesAncho.Add(anch);
                    cortesAlto.Add(alt);
                }
            }
        }

        // Recuperar listas existentes de la sesión
        var cantidadExistente = HttpContext.Session.GetObject<List<int?>>("Form_CortesCantidad") ?? new List<int?>();
        var anchoExistente = HttpContext.Session.GetObject<List<int?>>("Form_CortesAncho") ?? new List<int?>();
        var altoExistente = HttpContext.Session.GetObject<List<int?>>("Form_CortesAlto") ?? new List<int?>();

        // Agregar datos nuevos
        cantidadExistente.AddRange(cortesCantidad);
        anchoExistente.AddRange(cortesAncho);
        altoExistente.AddRange(cortesAlto);

        // Guardar en sesión
        HttpContext.Session.SetObject("Form_CortesCantidad", cantidadExistente);
        HttpContext.Session.SetObject("Form_CortesAncho", anchoExistente);
        HttpContext.Session.SetObject("Form_CortesAlto", altoExistente);
    }

    private async Task<bool> VerificarConexionBDAsync()
        {
            try
            {
                return _context != null && await _context.Database.CanConnectAsync();
            }
            catch
            {
                return false;
            }
        }

    }
}