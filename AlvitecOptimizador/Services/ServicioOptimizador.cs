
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
            return Math.Min(dw, dh);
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
                }
                else
                {
                    if (colocado.Left > fr.Left)
                        nuevos.Add(new Rectangle(fr.Left, fr.Top, colocado.Left - fr.Left, fr.Height));

                    if (fr.Right > colocado.Right)
                        nuevos.Add(new Rectangle(colocado.Right, fr.Top, fr.Right - colocado.Right, fr.Height));

                    if (colocado.Top > fr.Top)
                    {
                        int x1 = Math.Max(fr.Left, colocado.Left);
                        int x2 = Math.Min(fr.Right, colocado.Right);
                        nuevos.Add(new Rectangle(x1, fr.Top, x2 - x1, colocado.Top - fr.Top));
                    }

                    if (fr.Bottom > colocado.Bottom)
                    {
                        int x1 = Math.Max(fr.Left, colocado.Left);
                        int x2 = Math.Min(fr.Right, colocado.Right);
                        nuevos.Add(new Rectangle(x1, colocado.Bottom, x2 - x1, fr.Bottom - colocado.Bottom));
                    }
                }
            }

            return nuevos
                .Where(r => r.Width > 0 && r.Height > 0)
                .ToList();
        }



        private List<Rectangle> FusionarYLimpiar(List<Rectangle> rects)
        {
            bool fusion;
            do
            {
                fusion = false;
                for (int i = 0; i < rects.Count; i++)
                {
                    for (int j = i + 1; j < rects.Count; j++)
                    {
                        var a = rects[i];
                        var b = rects[j];
                        if (a.Top == b.Top && a.Height == b.Height && (a.Right == b.Left || b.Right == a.Left))
                        {
                            rects[i] = Rectangle.Union(a, b);
                            rects.RemoveAt(j);
                            fusion = true;
                            break;
                        }
                        if (a.Left == b.Left && a.Width == b.Width && (a.Bottom == b.Top || b.Bottom == a.Top))
                        {
                            rects[i] = Rectangle.Union(a, b);
                            rects.RemoveAt(j);
                            fusion = true;
                            break;
                        }
                    }
                    if (fusion) break;
                }
            } while (fusion);

            for (int i = 0; i < rects.Count; i++)
                for (int j = rects.Count - 1; j > i; j--)
                    if (rects[i].Contains(rects[j]) || rects[j].Contains(rects[i]))
                        rects.RemoveAt(j);

            return rects.Where(r => r.Width > 0 && r.Height > 0).ToList();
        }

        private IEnumerable<(int Width, int Height)> ObtenerOrientaciones(Corte corte, bool permitirRotacion)
        {
            yield return (corte.Ancho, corte.Alto);
            if (permitirRotacion && corte.Ancho != corte.Alto)
                yield return (corte.Alto, corte.Ancho);
        }

       

    }


}
