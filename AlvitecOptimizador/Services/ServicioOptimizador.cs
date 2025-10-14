
using AlvitecOptimizador.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;

namespace AlvitecOptimizador.Services
{
    public class ServicioOptimizador
    {

        public List<UbicacionCorte> OptimizarCortesEnLaminas(
      List<Lamina> laminas,
      List<Corte> cortes,
      bool permitirRotacion = true)
        {
            var resultado = new List<UbicacionCorte>();
            foreach (var lamina in laminas)
            {
                if (lamina.Alto < lamina.Ancho)
                    (lamina.Ancho, lamina.Alto) = (lamina.Alto, lamina.Ancho);
            }

            // Dar un TempId único a cada corte
            foreach (var c in cortes)
                c.TempId = Guid.NewGuid();

            // Agrupar cortes por dimensiones

            var pendientes = cortes
    .OrderByDescending(c => Math.Max(c.Ancho, c.Alto))
    .ToList();


            // Agrupar laminas por dimensiones
            var laminasAgrupadas = laminas
                .GroupBy(l => new { l.Ancho, l.Alto })
                .ToDictionary(g => g.Key, g => new Queue<Lamina>(g));

            while (pendientes.Any() && laminasAgrupadas.Any())
            {
                var simulaciones = new List<(Lamina Lamina, List<(Rectangle Rect, Corte Corte)> Placed, List<Corte> Remaining, int WasteArea, int LaminaArea)>();

                foreach (var kv in laminasAgrupadas)
                {
                    var lam = kv.Value.Peek();

                    int anchoLamina = lam.Ancho;
                    int altoLamina = lam.Alto;
                    if (altoLamina < anchoLamina) (anchoLamina, altoLamina) = (altoLamina, anchoLamina);

                    int lamArea = anchoLamina * altoLamina;
                    var freeRects = new List<Rectangle> { new Rectangle(0, 0, anchoLamina, altoLamina) };
                    var lineasV = new SortedSet<int> { 0, anchoLamina };
                    var lineasH = new SortedSet<int> { 0, altoLamina };

                    var pendientesSim = pendientes.ToList();
                    var placed = new List<(Rectangle Rect, Corte Corte)>();

                    while (pendientesSim.Any())
                    {
                        var candidato = pendientesSim
                            .SelectMany(corte =>
                                ObtenerOrientaciones(corte, permitirRotacion)
                                .SelectMany(ori => GenerarOpciones(freeRects, corte, ori)))
                            .Where(o => o.Rect.Width > 0 && o.Rect.Height > 0)
                            .Select(o => new
                            {
                                o.Corte,
                                o.FreeRect,
                                o.Rect,
                                Puntaje = CalcularPuntaje(o)
                            })
                            .OrderBy(x => x.Puntaje)
                            .FirstOrDefault();

                        if (candidato == null) break;
                        if (candidato.Rect.Right > anchoLamina || candidato.Rect.Bottom > altoLamina) break;

                        placed.Add((candidato.Rect, candidato.Corte));

                        var dividido = DividirRectangulosLibres(freeRects, candidato.Rect, lineasV, lineasH);
                        freeRects = FusionarYLimpiar(dividido);

                        var toRemove = pendientesSim.FirstOrDefault(p => p.TempId == candidato.Corte.TempId);
                        if (toRemove != null) pendientesSim.Remove(toRemove);
                    }

                    int areaColocada = placed.Sum(p => p.Rect.Width * p.Rect.Height);
                    int waste = lamArea - areaColocada;
                    simulaciones.Add((lam, placed, pendientesSim, waste, lamArea));
                }

                var fitsAll = simulaciones.Where(s => s.Remaining.Count == 0).ToList();
                var elegidoSim = fitsAll.Any()
                    ? fitsAll.OrderBy(s => s.LaminaArea).First()
                    : simulaciones
                        .OrderByDescending(s => s.Placed.Count)
                        .ThenBy(s => s.WasteArea)
                        .ThenBy(s => s.LaminaArea)
                        .First();

                if (elegidoSim.Placed.Count == 0) break;

                var keyUsado = new { elegidoSim.Lamina.Ancho, elegidoSim.Lamina.Alto };
                var laminaUsada = laminasAgrupadas[keyUsado].Dequeue();

                foreach (var up in elegidoSim.Placed)
                {
                    resultado.Add(new UbicacionCorte(
                        up.Rect.X,
                        up.Rect.Y,
                        new Corte
                        {
                            Id = up.Corte.Id,
                            TempId = up.Corte.TempId,
                            Ancho = up.Rect.Width,
                            Alto = up.Rect.Height,
                            LaminaId = laminaUsada.Id,
                            Lamina = laminaUsada
                        }));
                }

                pendientes = elegidoSim.Remaining;

                if (!laminasAgrupadas[keyUsado].Any())
                    laminasAgrupadas.Remove(keyUsado);
            }

            cortes.Clear();
            cortes.AddRange(pendientes);
            return resultado;
        }


        private int CalcularPuntaje(dynamic o)
        {
            int dw = o.FreeRect.Width - o.Rect.Width;
            int dh = o.FreeRect.Height - o.Rect.Height;

            // Penaliza huecos grandes (más diferencia)
            int ajuste = dw * dh;

            // Favorece alineaciones a los bordes superiores e izquierdos
            int bordeBonus = (o.Rect.Left == o.FreeRect.Left ? -20 : 0)
                           + (o.Rect.Top == o.FreeRect.Top ? -20 : 0);

            // Puntaje combinado: menor es mejor
            return ajuste + (dw + dh) * 2 + bordeBonus;
        }


        private IEnumerable<dynamic> GenerarOpciones(
            List<Rectangle> fr,
            Corte corte,
            (int Width, int Height) ori)
        {
            foreach (var freeRect in fr)
            {
                if (ori.Width > freeRect.Width || ori.Height > freeRect.Height)
                    continue;

                var rect = new Rectangle(freeRect.Left, freeRect.Top, ori.Width, ori.Height);
                yield return new { Corte = corte, FreeRect = freeRect, Rect = rect };
            }
        }

        private List<Rectangle> DividirRectangulosLibres(
    List<Rectangle> freeRects,
    Rectangle colocado,
    SortedSet<int> lineasVerticales,
    SortedSet<int> lineasHorizontales)
        {
            var nuevos = new List<Rectangle>();

            foreach (var fr in freeRects)
            {
                if (!fr.IntersectsWith(colocado))
                {
                    nuevos.Add(fr);
                    continue;
                }

                // Intersección entre el rect libre y el colocado (área ocupada)
                var inter = Rectangle.Intersect(fr, colocado);
                if (inter.IsEmpty)
                {
                    nuevos.Add(fr);
                    continue;
                }

                // Cortes verticales: fr.Left | inter.Left | inter.Right | fr.Right
                int[] xs = new int[] { fr.Left, inter.Left, inter.Right, fr.Right };
                // Cortes horizontales: fr.Top | inter.Top | inter.Bottom | fr.Bottom
                int[] ys = new int[] { fr.Top, inter.Top, inter.Bottom, fr.Bottom };

                // Recorremos la malla 3x3 y añadimos todas las celdas excepto la central (i==1 && j==1)
                for (int ix = 0; ix < 3; ix++)
                {
                    for (int iy = 0; iy < 3; iy++)
                    {
                        if (ix == 1 && iy == 1) // ésta es la intersección (ocupada)
                            continue;

                        int x = xs[ix];
                        int y = ys[iy];
                        int w = xs[ix + 1] - xs[ix];
                        int h = ys[iy + 1] - ys[iy];

                        if (w > 0 && h > 0)
                            nuevos.Add(new Rectangle(x, y, w, h));
                    }
                }
            }

            // Registrar líneas generadas por el colocado
            lineasVerticales.Add(colocado.Left);
            lineasVerticales.Add(colocado.Right);
            lineasHorizontales.Add(colocado.Top);
            lineasHorizontales.Add(colocado.Bottom);

            // Usas tu función existente para fusionar y limpiar
            return FusionarYLimpiar(nuevos);
        }





        private List<Rectangle> FusionarYLimpiar(List<Rectangle> rects)
        {
            // 1. Filtrar inválidos y normalizar
            rects = rects
                .Where(r => r.Width > 0 && r.Height > 0)
                .Distinct()
                .ToList();

            // 2. Eliminar rectángulos contenidos dentro de otros
            for (int i = 0; i < rects.Count; i++)
            {
                for (int j = rects.Count - 1; j > i; j--)
                {
                    if (rects[i].Contains(rects[j]))
                        rects.RemoveAt(j);
                    else if (rects[j].Contains(rects[i]))
                    {
                        rects.RemoveAt(i);
                        i--;
                        break;
                    }
                }
            }

            // 3. Fusionar mientras sea posible
            bool fusion;
            do
            {
                fusion = false;
                for (int i = 0; i < rects.Count && !fusion; i++)
                {
                    for (int j = i + 1; j < rects.Count; j++)
                    {
                        var a = rects[i];
                        var b = rects[j];

                        // Fusión horizontal
                        if (a.Top == b.Top && a.Height == b.Height)
                        {
                            if (a.Right == b.Left || b.Right == a.Left)
                            {
                                rects[i] = Rectangle.Union(a, b);
                                rects.RemoveAt(j);
                                fusion = true;
                                break;
                            }
                        }

                        // Fusión vertical
                        if (a.Left == b.Left && a.Width == b.Width)
                        {
                            if (a.Bottom == b.Top || b.Bottom == a.Top)
                            {
                                rects[i] = Rectangle.Union(a, b);
                                rects.RemoveAt(j);
                                fusion = true;
                                break;
                            }
                        }
                    }
                }
            } while (fusion);

            return rects;
        }



        private IEnumerable<(int Ancho, int Alto)> ObtenerOrientaciones(Corte corte, bool permitirRotacion)
        {
            // Siempre probar la orientación original
            yield return (corte.Ancho, corte.Alto);

            // Si se permite, también probar rotación (incluso en cuadrados)
            if (permitirRotacion)
                yield return (corte.Alto, corte.Ancho);
        }

    }


}
