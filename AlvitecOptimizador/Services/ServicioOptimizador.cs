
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

            // Agrupar cortes idénticos
            var ordenados = cortes.OrderByDescending(c => c.Ancho * c.Alto).ToList();

            var pendientes = new List<Corte>();
            while (ordenados.Any())
            {
                var principal = ordenados[0];
                pendientes.Add(principal);
                ordenados.RemoveAt(0);

                // Agrupar cortes semejantes
                var semejantes = ordenados
                    .Where(c =>
                        Math.Abs(c.Ancho - principal.Ancho) <= principal.Ancho * 0.15 &&
                        Math.Abs(c.Alto - principal.Alto) <= principal.Alto * 0.15
                    )
                    .OrderByDescending(c => c.Ancho * c.Alto)
                    .ToList();

                foreach (var s in semejantes)
                {
                    pendientes.Add(s);
                    ordenados.Remove(s);
                }
            }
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
                                ObtenerOrientaciones(corte, permitirRotacion )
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

        ////private int CalcularPuntaje(dynamic o)
        ////{
        ////    int dw = o.FreeRect.Width - o.Rect.Width;
        ////    int dh = o.FreeRect.Height - o.Rect.Height;
        ////    return Math.Min(dw, dh);
        ////}
        private int CalcularPuntaje(dynamic o)
        {
            int dw = o.FreeRect.Width - o.Rect.Width;
            int dh = o.FreeRect.Height - o.Rect.Height;

            // Huecos: mientras más chicos mejor
            int espacio = dw + dh;

            // Premiar alineación con los bordes del rectángulo libre
            int alineacion = 0;
            if (o.Rect.Left == o.FreeRect.Left || o.Rect.Right == o.FreeRect.Right)
                alineacion -= 2; // mejor alineado en horizontal
            if (o.Rect.Top == o.FreeRect.Top || o.Rect.Bottom == o.FreeRect.Bottom)
                alineacion -= 2; // mejor alineado en vertical

            // Combinar: espacio desperdiciado + bonificación por alineación
            return espacio + alineacion;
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


        // private List<Rectangle> DividirRectangulosLibres(
        //List<Rectangle> freeRects,
        //Rectangle colocado,
        //SortedSet<int> lineasV,
        //SortedSet<int> lineasH)
        // {
        //     var nuevos = new List<Rectangle>();

        //     foreach (var fr in freeRects)
        //     {
        //         if (!fr.IntersectsWith(colocado))
        //         {
        //             nuevos.Add(fr);
        //             continue;
        //         }

        //         // División en los 4 lados
        //         if (colocado.Left > fr.Left)
        //             nuevos.Add(new Rectangle(fr.Left, fr.Top, colocado.Left - fr.Left, fr.Height));

        //         if (fr.Right > colocado.Right)
        //             nuevos.Add(new Rectangle(colocado.Right, fr.Top, fr.Right - colocado.Right, fr.Height));

        //         if (colocado.Top > fr.Top)
        //         {
        //             int x1 = Math.Max(fr.Left, colocado.Left);
        //             int x2 = Math.Min(fr.Right, colocado.Right);
        //             nuevos.Add(new Rectangle(x1, fr.Top, x2 - x1, colocado.Top - fr.Top));
        //         }

        //         if (fr.Bottom > colocado.Bottom)
        //         {
        //             int x1 = Math.Max(fr.Left, colocado.Left);
        //             int x2 = Math.Min(fr.Right, colocado.Right);
        //             nuevos.Add(new Rectangle(x1, colocado.Bottom, x2 - x1, fr.Bottom - colocado.Bottom));
        //         }

        //         // Corte guillotina (opcional: solo derecha/abajo pegados al corte)
        //         if (colocado.Right < fr.Right)
        //             nuevos.Add(new Rectangle(colocado.Right, fr.Top, fr.Right - colocado.Right, colocado.Height));

        //         if (colocado.Bottom < fr.Bottom)
        //             nuevos.Add(new Rectangle(fr.Left, colocado.Bottom, fr.Width, fr.Bottom - colocado.Bottom));
        //     }

        //     // Actualizar líneas de referencia
        //     lineasV.Add(colocado.Left);
        //     lineasV.Add(colocado.Right);
        //     lineasH.Add(colocado.Top);
        //     lineasH.Add(colocado.Bottom);

        //     return FusionarYLimpiar(nuevos);
        // }

        //private List<Rectangle> DividirRectangulosLibres(
        //List<Rectangle> freeRects,
        //Rectangle colocado,
        //SortedSet<int> lineasV,
        //SortedSet<int> lineasH)
        //{
        //    var nuevos = new List<Rectangle>();

        //    foreach (var fr in freeRects)
        //    {
        //        if (!fr.IntersectsWith(colocado))
        //        {
        //            nuevos.Add(fr);
        //            continue;
        //        }

        //        Solo derecha y abajo, pegado al corte
        //        if (colocado.Right < fr.Right)
        //            nuevos.Add(new Rectangle(colocado.Right, fr.Top, fr.Right - colocado.Right, colocado.Height));

        //        if (colocado.Bottom < fr.Bottom)
        //            nuevos.Add(new Rectangle(fr.Left, colocado.Bottom, fr.Width, fr.Bottom - colocado.Bottom));
        //    }

        //    Actualizar líneas
        //    lineasV.Add(colocado.Left);
        //    lineasV.Add(colocado.Right);
        //    lineasH.Add(colocado.Top);
        //    lineasH.Add(colocado.Bottom);

        //    return FusionarYLimpiar(nuevos);
        //}
        //private List<Rectangle> DividirRectangulosLibres(
        //List<Rectangle> freeRects,
        //Rectangle colocado,
        //SortedSet<int> lineasVerticales,
        //SortedSet<int> lineasHorizontales)
        //{
        //    var nuevos = new List<Rectangle>();

        //    foreach (var fr in freeRects)
        //    {
        //        // si no intersecta, lo conservamos
        //        if (!fr.IntersectsWith(colocado))
        //        {
        //            nuevos.Add(fr);
        //            continue;
        //        }

        //        // izquierda (llena la altura del freeRect)
        //        if (colocado.Left > fr.Left)
        //        {
        //            var left = new Rectangle(fr.Left, fr.Top, colocado.Left - fr.Left, fr.Height);
        //            left = Rectangle.Intersect(left, fr);
        //            if (left.Width > 0 && left.Height > 0) nuevos.Add(left);
        //        }

        //        // derecha (llena la altura del freeRect)
        //        if (fr.Right > colocado.Right)
        //        {
        //            var right = new Rectangle(colocado.Right, fr.Top, fr.Right - colocado.Right, fr.Height);
        //            right = Rectangle.Intersect(right, fr);
        //            if (right.Width > 0 && right.Height > 0) nuevos.Add(right);
        //        }

        //        // franja superior dentro de la proyección horizontal del colocado
        //        if (colocado.Top > fr.Top)
        //        {
        //            int x1 = Math.Max(fr.Left, colocado.Left);
        //            int x2 = Math.Min(fr.Right, colocado.Right);
        //            int w = x2 - x1;
        //            int h = colocado.Top - fr.Top;
        //            if (w > 0 && h > 0)
        //            {
        //                var top = new Rectangle(x1, fr.Top, w, h);
        //                top = Rectangle.Intersect(top, fr);
        //                if (top.Width > 0 && top.Height > 0) nuevos.Add(top);
        //            }
        //        }

        //        // franja inferior dentro de la proyección horizontal del colocado
        //        if (fr.Bottom > colocado.Bottom)
        //        {
        //            int x1 = Math.Max(fr.Left, colocado.Left);
        //            int x2 = Math.Min(fr.Right, colocado.Right);
        //            int w = x2 - x1;
        //            int h = fr.Bottom - colocado.Bottom;
        //            if (w > 0 && h > 0)
        //            {
        //                var bottom = new Rectangle(x1, colocado.Bottom, w, h);
        //                bottom = Rectangle.Intersect(bottom, fr);
        //                if (bottom.Width > 0 && bottom.Height > 0) nuevos.Add(bottom);
        //            }
        //        }
        //    }

        //    // actualizar líneas guía
        //    lineasVerticales.Add(colocado.Left);
        //    lineasVerticales.Add(colocado.Right);
        //    lineasHorizontales.Add(colocado.Top);
        //    lineasHorizontales.Add(colocado.Bottom);

        //    // limpiar/fusionar y devolver (elimina duplicados, contenidos e "islas" pequeñas)
        //    return FusionarYLimpiar(nuevos.Where(r => r.Width > 0 && r.Height > 0).ToList());
        //}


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

        //private IEnumerable<(int Width, int Height)> ObtenerOrientaciones(
        //    Corte corte,
        //    bool permitirRotacion,
        //    IEnumerable<Rectangle> freeRects = null)
        //{
        //    var baseList = new List<(int W, int H)>();
        //    baseList.Add((corte.Ancho, corte.Alto));

        //    if (permitirRotacion && corte.Ancho != corte.Alto)
        //        baseList.Add((corte.Alto, corte.Ancho));

        //    // Quitar duplicados (por si Ancho==Alto u otro caso)
        //    var distinct = baseList
        //        .Distinct()
        //        // Orden: intentar primero orientaciones con mayor lado mayor (mejor ajuste)
        //        .OrderByDescending(x => Math.Max(x.W, x.H))
        //        .ThenByDescending(x => x.W * x.H)
        //        .ToList();

        //    // Si nos pasaron freeRects, filtrar orientaciones que no caben en ninguno
        //    if (freeRects != null)
        //    {
        //        var frs = freeRects.ToList();
        //        distinct = distinct
        //            .Where(o => frs.Any(fr => o.W <= fr.Width && o.H <= fr.Height))
        //            .ToList();
        //    }

        //    foreach (var d in distinct)
        //        yield return (d.W, d.H);
        //}


        //private IEnumerable<(int Width, int Height)> ObtenerOrientaciones(Corte corte, bool permitirRotacion)
        //{
        //    yield return (corte.Ancho, corte.Alto);
        //    if (permitirRotacion && corte.Ancho != corte.Alto)
        //        yield return (corte.Alto, corte.Ancho);
        //}
        //private IEnumerable<(int Width, int Height)> ObtenerOrientaciones(Corte corte, bool permitirRotacion)
        //{
        //    if (corte == null) throw new ArgumentNullException(nameof(corte));
        //    if (corte.Ancho <= 0 || corte.Alto <= 0)
        //        throw new ArgumentException("Ancho y Alto del corte deben ser mayores que 0.", nameof(corte));

        //    // Primera: orientación original (siempre)
        //    yield return (corte.Ancho, corte.Alto);

        //    // Segunda: orientación rotada (solo si se permite y no es cuadrado)
        //    if (permitirRotacion && corte.Ancho != corte.Alto)
        //        yield return (corte.Alto, corte.Ancho);
        //}



        //private IEnumerable<(int Width, int Height)> ObtenerOrientaciones(Corte corte, bool permitirRotacion)
        //{
        //    yield return (corte.Ancho, corte.Alto);
        //    if (permitirRotacion && corte.Ancho != corte.Alto)
        //        yield return (corte.Alto, corte.Ancho);
        //}

        //private IEnumerable<(int Ancho, int Alto)> ObtenerOrientaciones(Corte corte, bool permitirRotacion)
        //{ yield return (corte.Ancho, corte.Alto); if (permitirRotacion && corte.Ancho != corte.Alto) { if (corte.Alto > corte.Ancho) yield return (corte.Alto, corte.Ancho); } }

        //private IEnumerable<(int Width, int Height)> ObtenerOrientaciones(Corte corte, bool permitirRotacion)
        //{
        //    if (corte == null)
        //        throw new ArgumentNullException(nameof(corte));
        //    if (corte.Ancho <= 0 || corte.Alto <= 0)
        //        throw new ArgumentException("Ancho y Alto del corte deben ser mayores que 0.", nameof(corte));

        //    // Siempre la orientación original primero
        //    yield return (corte.Ancho, corte.Alto);

        //    // Solo devolver la rotada si está permitida, no es cuadrado,
        //    // y el alto es mayor al ancho (ej: corte "parado").
        //    if (permitirRotacion && corte.Ancho != corte.Alto && corte.Alto > corte.Ancho)
        //        yield return (corte.Alto, corte.Ancho);
        //}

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
