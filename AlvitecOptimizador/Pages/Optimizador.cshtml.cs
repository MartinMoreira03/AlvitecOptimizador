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
                .Include(p => p.colLaminas)             
                .AsSplitQuery()
                .ToList();
            }
            catch
            {
                Proyectos = new List<Proyecto>();
            }

            inputsHtmlFormulario();
        }

        public IActionResult OnPostOptimizar()
        {
            // Inicializar inputs si vienen null
            inputsHtmlFormulario();

            var listaCortes = Enumerable.Range(0, CortesAncho?.Count ?? 0)
                .Where(i => CortesAncho[i].GetValueOrDefault() > 0
                         && CortesAlto[i].GetValueOrDefault() > 0
                         && CortesCantidad[i].GetValueOrDefault() > 0)
                .SelectMany(i => Enumerable.Range(0, CortesCantidad[i].Value)
                    .Select(_ => new Corte(CortesAncho[i].Value, CortesAlto[i].Value)))
                .ToList();

            var listaLaminas = Enumerable.Range(0, AnchoLamina?.Count ?? 0)
                .Where(i => AnchoLamina[i].GetValueOrDefault() > 0
                         && AltoLamina[i].GetValueOrDefault() > 0
                         && LaminasCantidad[i].GetValueOrDefault() > 0)
                .SelectMany(i => Enumerable.Range(0, LaminasCantidad[i].Value)
                    .Select(_ => new Lamina(AnchoLamina[i].Value, AltoLamina[i].Value)))
                .ToList();

            if (!listaCortes.Any() || !listaLaminas.Any())
            {
                ModelState.AddModelError("", "Debe ingresar al menos una lámina y un corte antes de optimizar.");
                return Page();
            }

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

            ModelState.Clear();
            inputsHtmlFormulario();

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostAgregarProyecto()
        {
            if (!await VerificarConexionBDAsync())
                return RedirectToPage();

            var laminasSesion = HttpContext.Session.GetObject<List<Lamina>>("Laminas") ?? new();
            var ubicacionesSesion = HttpContext.Session.GetObject<List<UbicacionCorte>>("Ubicaciones") ?? new();

            if (laminasSesion.Count == 0 || ubicacionesSesion.Count == 0)
            {
                inputsHtmlFormulario();
                return Page();
            }

            // Crear proyecto con láminas vacías
            var proyectoDb = new Proyecto
            {
                Nombre = string.IsNullOrWhiteSpace(Proyecto?.Nombre) ? "Proyecto sin nombre" : Proyecto.Nombre,
                Fecha = Proyecto?.Fecha ?? DateTime.Now,
                colLaminas = new()
            };

            // Mapear TempId → Lamina del nuevo proyecto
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

            // Evitar duplicar cortes por TempId
            var mapaCortes = new Dictionary<Guid, Corte>();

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

                corteDb.colUbicaciones.Add(new UbicacionCorte
                {
                    X = ubicacion.X,
                    Y = ubicacion.Y,
                    CorteOriginal = corteDb
                });
            }

            _context.Proyecto.Add(proyectoDb);
            await _context.SaveChangesAsync();

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostAgregarProyecto()
        {
            if (!await VerificarConexionBDAsync())
                return RedirectToPage();

            var laminasSesion = HttpContext.Session.GetObject<List<Lamina>>("Laminas") ?? new();
            var ubicacionesSesion = HttpContext.Session.GetObject<List<UbicacionCorte>>("Ubicaciones") ?? new();

            if (laminasSesion.Count == 0 || ubicacionesSesion.Count == 0)
            {
                inputsHtmlFormulario();
                return Page();
            }

            // Crear proyecto con láminas vacías
            var proyectoDb = new Proyecto
            {
                Nombre = string.IsNullOrWhiteSpace(Proyecto?.Nombre) ? "Proyecto sin nombre" : Proyecto.Nombre,
                Fecha = Proyecto?.Fecha ?? DateTime.Now,
                colLaminas = new()
            };

            // Mapear TempId → Lamina del nuevo proyecto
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

            // Evitar duplicar cortes por TempId
            var mapaCortes = new Dictionary<Guid, Corte>();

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

                corteDb.colUbicaciones.Add(new UbicacionCorte
                {
                    X = ubicacion.X,
                    Y = ubicacion.Y,
                    CorteOriginal = corteDb
                });
            }

            _context.Proyecto.Add(proyectoDb);
            await _context.SaveChangesAsync();

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSeleccionarAsync(int id)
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
                return NotFound();

            IdProyecto = proyectoData.Id;
            NombreProyecto = proyectoData.Nombre;

            var laminasLista = new List<Lamina>();
            var ubicacionesLista = new List<UbicacionCorte>();
            var cortesNoUbicados = new List<Corte>();

            var laminasAgrupadas = new Dictionary<(int Ancho, int Alto), int>();
            var cortesAgrupados = new Dictionary<(int Ancho, int Alto), int>();

            foreach (var laminaDto in proyectoData.Laminas)
            {
                var lamina = new Lamina
                {
                    Ancho = laminaDto.Ancho,
                    Alto = laminaDto.Alto,
                    TempId = Guid.NewGuid()
                };
                laminasLista.Add(lamina);


                var keyLamina = (lamina.Ancho, lamina.Alto);
                laminasAgrupadas[keyLamina] = laminasAgrupadas.TryGetValue(keyLamina, out var countL)
                    ? countL + 1
                    : 1;

                foreach (var corteDto in laminaDto.Cortes)
                {
                    var corte = new Corte
                    {
                        Ancho = corteDto.Ancho,
                        Alto = corteDto.Alto,
                        Lamina = lamina
                    };


                    var keyCorte = (corte.Ancho, corte.Alto);
                    cortesAgrupados[keyCorte] = cortesAgrupados.TryGetValue(keyCorte, out var countC)
                        ? countC + 1
                        : 1;

                    if (corteDto.Ubicaciones.Any())
                    {
                        foreach (var u in corteDto.Ubicaciones)
                        {
                            var ubicacion = new UbicacionCorte(u.X, u.Y, corte);
                            ubicacionesLista.Add(ubicacion);
                        }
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
            if (!await VerificarConexionBDAsync())
            {

                return RedirectToPage();
            }
            var proyecto = _context.Proyecto.Find(id);
            if (proyecto != null)
            {
                _context.Proyecto.Remove(proyecto);
                _context.SaveChanges();
            }

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostModificarAsync()
        {
            var idProyecto = HttpContext.Session.GetInt32("IdProyecto") ?? 0;

            // Obtener proyecto con relaciones
            var proyectoDb = await _context.Proyecto
                .Include(p => p.colLaminas)
                    .ThenInclude(l => l.colCortes)
                        .ThenInclude(c => c.colUbicaciones)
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

            // Limpiar y reconstruir láminas y cortes
            proyectoDb.colLaminas.Clear();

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
                    Y = ubicacion.Y,
                    CorteOriginal = corteDb
                });
            }

            // Actualizar base de datos
            _context.Proyecto.Update(proyectoDb);
            await _context.SaveChangesAsync();

            MostrarBotonModificar = false;
            TempData["MensajeExito"] = "La modificación se realizó exitosamente.";

            return await OnPostSeleccionarAsync(idProyecto);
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

        public IActionResult OnPostImportarArchivos(IFormFile archivo)
        {
            if (archivo == null || archivo.Length == 0)
            {   OnGet();
                return Page();
            }
            var extensionesPermitidasPdf = new[] { ".pdf" };
            var extensionesPermitidasExcel = new[] { ".xlsx" };

            var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();

            bool esPdf = extensionesPermitidasPdf.Contains(extension);
            bool esExcel = extensionesPermitidasExcel.Contains(extension);
            if (esPdf)
            {
                TempData["MensajeExito"] = "Importacion Realizada con exito.";
                imortarArchivoPdf(archivo);
            }
            else if (esExcel)
            {
                TempData["MensajeExito"] = "Importacion Realizada con exito.";
                ImportarHojaExcel(archivo);
            }
            return RedirectToPage();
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


                    var xs = headers.Select(h => h.BoundingBox.Left).ToArray();
                    var limites = new List<double> { double.MinValue };
                    for (int i = 1; i < xs.Length; i++)
                        limites.Add((xs[i - 1] + xs[i]) / 2);
                    limites.Add(double.MaxValue);


                    double yHeader = headers.First().BoundingBox.Bottom;


                    var filas = words
                        .Where(w => w.BoundingBox.Bottom < yHeader - 1)
                        .GroupBy(w => Math.Round(w.BoundingBox.Bottom, 0))
                        .OrderByDescending(g => g.Key);

                    // Fusionar por fila y columna
                    foreach (var fila in filas)
                    {
                        var rowWords = fila.ToList();
                        var textosCol = new string[4];

                        for (int col = 0; col < 4; col++)
                        {
                            var linea = rowWords
                                .Where(w =>
                                {
                                    var centroX = (w.BoundingBox.Left + w.BoundingBox.Right) / 2;
                                    return centroX > limites[col] && centroX <= limites[col + 1];
                                })
                                .OrderBy(w => w.BoundingBox.Left)
                                .Select(w => w.Text);

                            textosCol[col] = string.Join(" ", linea);
                        }

                        Cantidad.Add(textosCol[0]);
                        Descripcion.Add(textosCol[1]);
                        Tipologia.Add(textosCol[2]);
                        Medidas.Add(textosCol[3]);
                        if (!string.IsNullOrWhiteSpace(textosCol[3]) && textosCol[3].Contains("x"))
                        {
                            var partes = textosCol[3].ToLower().Split('x'); // Soporta "100X200" o "100x200"
                            if (partes.Length == 2 &&
                                int.TryParse(partes[0].Trim(), out int ancho) &&
                                int.TryParse(partes[1].Trim(), out int alto))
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
                }


            var cantidadExistente = HttpContext.Session.GetObject<List<string>>("Form_CortesCantidad") ?? new List<string>();
            cantidadExistente.AddRange(Cantidad); // Agregas los datos nuevos
            HttpContext.Session.SetObject("Form_CortesCantidad", cantidadExistente);

            // Lo mismo para CortesAncho y CortesAlto:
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

                // Comienza en la fila 1 (índice 0 es cabecera)
                for (int i = 1; i <= hoja.LastRowNum; i++)
                {
                    var fila = hoja.GetRow(i);
                    if (fila == null) break;

                    string txtCant = fila.GetCell(2)?.ToString(); // Columna C
                    string txtAncho = fila.GetCell(3)?.ToString(); // Columna D
                    string txtAlto = fila.GetCell(4)?.ToString();  // Columna E

                    // Si está todo vacío, salir
                    if (string.IsNullOrWhiteSpace(txtCant) &&
                        string.IsNullOrWhiteSpace(txtAncho) &&
                        string.IsNullOrWhiteSpace(txtAlto))
                        break;

                    int? ParseRedondeado(string s)
                    {
                        if (string.IsNullOrWhiteSpace(s)) return null;

                        var limpio = s
                            .Replace(" ", "")
                            .Replace(".", "")
                            .Replace(",", ".")
                            .Trim();

                        if (double.TryParse(limpio, System.Globalization.NumberStyles.Any,
                                            System.Globalization.CultureInfo.InvariantCulture,
                                            out var d))
                        {
                            return (int)Math.Round(d, MidpointRounding.AwayFromZero);
                        }
                        return null;
                    }

                    var cant = ParseRedondeado(txtCant);
                    var anch = ParseRedondeado(txtAncho);
                    var alt = ParseRedondeado(txtAlto);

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