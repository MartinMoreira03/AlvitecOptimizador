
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
       bool permitirRotacion = true,
       int toleranciaAlineacion = 0)
        {
            var resultado = new List<UbicacionCorte>();

            // Agrupa cortes idénticos para acelerar y mejorar continuidad
            var pendientes = cortes
                .GroupBy(c => new { c.Ancho, c.Alto })
                .SelectMany(g => g.OrderByDescending(c => c.Ancho * c.Alto))
                .ToList();

            // Ordenar láminas de mayor a menor para mejor aprovechamiento
            laminas = laminas.OrderByDescending(l => l.Ancho * l.Alto).ToList();

            foreach (var lamina in laminas)
            {
                if (lamina.Alto < lamina.Ancho)
                    (lamina.Ancho, lamina.Alto) = (lamina.Alto, lamina.Ancho);

                var lineasV = new SortedSet<int> { 0, lamina.Ancho };
                var lineasH = new SortedSet<int> { 0, lamina.Alto };
                var freeRects = new List<Rectangle>
      {
          new Rectangle(0, 0, lamina.Ancho, lamina.Alto)
      };

                while (pendientes.Any())
                {
                    var candidato = pendientes
                        .SelectMany(corte =>
                            ObtenerOrientaciones(corte, permitirRotacion)
                            .SelectMany(ori => GenerarOpciones(fr: freeRects, corte, ori, toleranciaAlineacion)))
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
                    if (candidato.Rect.Right > lamina.Ancho || candidato.Rect.Bottom > lamina.Alto)
                        break;

                    resultado.Add(new UbicacionCorte(
                        candidato.Rect.X,
                        candidato.Rect.Y,
                        new Corte
                        {
                            Id = candidato.Corte.Id,
                            Ancho = candidato.Rect.Width,
                            Alto = candidato.Rect.Height,
                            LaminaId = lamina.Id,
                            Lamina = lamina
                        }));

                    var dividido = DividirRectangulosLibres(
                        freeRects,
                        candidato.Rect,
                        lineasV,
                        lineasH,
                        toleranciaAlineacion);
                    freeRects = FusionarYLimpiar(dividido);

                    pendientes.Remove(candidato.Corte);
                }

                if (!pendientes.Any()) break;
            }

            MostrarDesperdicioTotal(laminas, resultado);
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
            (int Width, int Height) ori,
            int tol)
        {
            foreach (var freeRect in fr)
            {
                if (ori.Width > freeRect.Width || ori.Height > freeRect.Height)
                    continue;

                // Coloca siempre en esquina superior-izquierda, sin desplazamientos
                var rect = new Rectangle(freeRect.Left, freeRect.Top, ori.Width, ori.Height);
                yield return new { Corte = corte, FreeRect = freeRect, Rect = rect };
            }
        }

        private List<Rectangle> DividirRectangulosLibres(
            List<Rectangle> freeRects,
            Rectangle colocado,
            SortedSet<int> lineasVerticales,
            SortedSet<int> lineasHorizontales,
            int tol)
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
                    // Izquierda
                    if (colocado.Left > fr.Left)
                        nuevos.Add(new Rectangle(
                            fr.Left, fr.Top,
                            colocado.Left - fr.Left,
                            fr.Height));

                    // Derecha
                    if (fr.Right > colocado.Right)
                        nuevos.Add(new Rectangle(
                            colocado.Right, fr.Top,
                            fr.Right - colocado.Right,
                            fr.Height));

                    // Arriba
                    if (colocado.Top > fr.Top)
                    {
                        int x1 = Math.Max(fr.Left, colocado.Left);
                        int x2 = Math.Min(fr.Right, colocado.Right);
                        nuevos.Add(new Rectangle(
                            x1, fr.Top,
                            x2 - x1,
                            colocado.Top - fr.Top));
                    }

                    // Abajo
                    if (fr.Bottom > colocado.Bottom)
                    {
                        int x1 = Math.Max(fr.Left, colocado.Left);
                        int x2 = Math.Min(fr.Right, colocado.Right);
                        nuevos.Add(new Rectangle(
                            x1, colocado.Bottom,
                            x2 - x1,
                            fr.Bottom - colocado.Bottom));
                    }
                }
            }

            return nuevos
                .Select(r => AjustarRectanguloALineasFlexible(r, lineasVerticales, lineasHorizontales, tol))
                .Where(r => r.Width > 0 && r.Height > 0)
                .ToList();
        }

        private Rectangle AjustarRectanguloALineasFlexible(
            Rectangle rect,
            SortedSet<int> lineasV,
            SortedSet<int> lineasH,
            int tol)
        {
            // Con tol=0, sólo “snap” si coincide exactamente, sino deja original
            int left = lineasV.Contains(rect.Left) ? rect.Left : rect.Left;
            int right = lineasV.Contains(rect.Right) ? rect.Right : rect.Right;
            int top = lineasH.Contains(rect.Top) ? rect.Top : rect.Top;
            int bottom = lineasH.Contains(rect.Bottom) ? rect.Bottom : rect.Bottom;

            return new Rectangle(left, top,
                Math.Max(0, right - left),
                Math.Max(0, bottom - top));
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

        private double MostrarDesperdicioTotal(List<Lamina> laminas, List<UbicacionCorte> ubicaciones)
        {
            var usadas = laminas
                .Where(l => ubicaciones.Any(u => u.CorteOriginal.Lamina != null && u.CorteOriginal.Lamina.TempId == l.TempId))
                .ToList();

            double totalL = usadas.Sum(l => (double)l.Ancho * l.Alto);
            double totalC = ubicaciones.Sum(u => (double)u.CorteOriginal.Ancho * u.CorteOriginal.Alto);

            double despT = totalL > 0 ? 100.0 * (totalL - totalC) / totalL : 0;
            despT = Math.Round(despT, 2); // redondea a 2 decimales

            Console.WriteLine();
            Console.WriteLine("Resumen general:");
            Console.WriteLine($"Láminas usadas: {usadas.Count} de {laminas.Count}");
            Console.WriteLine($"Desperdicio TOTAL (solo láminas usadas): {despT}%");

            return despT;
        }

    }


}
