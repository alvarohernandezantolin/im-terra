using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Tipo de diagrama: la curva por tramos («Lineal» de el programa de referencia) o los bloques rectangulares («Acumulado»).</summary>
    public enum MassDiagram { Curve, Blocks }

    /// <summary>Opciones del dibujo del diagrama de masas (spec 044, RF-8): las del cuadro «Dibujar» de el programa de referencia [APP §60].</summary>
    public sealed class MassDrawOptions
    {
        public MassDiagram Type = MassDiagram.Curve;
        /// <summary>Intervalo de P.K. y de volumen de las marcas (m y m³).</summary>
        public double HInterval = 20, VInterval = 500;
        /// <summary>Escalas horizontal y vertical (1000 = una unidad de dibujo por metro o por m³; no observado con otro valor: se aplica 1000 ÷ escala).</summary>
        public double HScale = 1000, VScale = 1000;
        /// <summary>«Separadores»: líneas horizontales en cada marca de volumen y verticales en cada marca de P.K.</summary>
        public bool HSeparators = true, VSeparators = false;
        public double TextHeight = 10;
        /// <summary>Intervalo de P.K. de los ejes (por defecto el del <c>.DMS</c>).</summary>
        public double PkStart, PkEnd;
        /// <summary>Origen del diagrama.</summary>
        public double OriginX, OriginY;
        /// <summary>Tras mover tierras: dibuja cada bloque con lo que le queda (y quita los agotados) en lugar de su volumen entero (<b>no observado</b> en el programa de referencia).</summary>
        public bool UseRemaining;
    }

    /// <summary>
    /// Dibujo del diagrama de masas como <see cref="DrawPlan"/> (spec 044, RF-3 y RF-8) con las capas, colores y textos que escribe el programa de referencia [APP §60]:
    /// curva por tramos (dos polilíneas cerradas), bloques (rectángulo y texto <c>D1-1174 m3</c>), ejes <c>VOLUMEN-DMASAS</c> y marcas <c>TDMASAS</c>.
    /// Las polilíneas se dibujan <b>una vez</b> (el programa de referencia las duplica).
    /// </summary>
    public static class MassDraw
    {
        public const string LayerCut = "DMASAS_DES", LayerFill = "DMASAS_TER", LayerEarth = "DMASAS_TIERRA", LayerTransit = "DMASAS_TRANSITO", LayerRock = "DMASAS_ROCA",
            LayerAxes = "VOLUMEN-DMASAS", LayerMarks = "TDMASAS";

        /// <summary>Capas que crea el programa de referencia con su color (rojo, azul, amarillo, magenta, marrón, verde y blanco).</summary>
        public static readonly KeyValuePair<string, int>[] Layers =
        {
            new KeyValuePair<string, int>(LayerCut, 1), new KeyValuePair<string, int>(LayerFill, 5), new KeyValuePair<string, int>(LayerEarth, 2),
            new KeyValuePair<string, int>(LayerTransit, 6), new KeyValuePair<string, int>(LayerRock, 34), new KeyValuePair<string, int>(LayerAxes, 3), new KeyValuePair<string, int>(LayerMarks, 7)
        };

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// Plan del diagrama. <paramref name="curves"/> hace falta para el tipo <see cref="MassDiagram.Curve"/> y <paramref name="blocks"/> para <see cref="MassDiagram.Blocks"/>.
        /// Las primitivas de cada bloque (rectángulo y texto) llevan su número (1, 2…) en <see cref="DrawPrim.ProfileNumber"/> para vincularlas con el bloque.
        /// </summary>
        public static DrawPlan Build(MassCurves curves, IList<MassBlock> blocks, MassDrawOptions o)
        {
            var plan = new DrawPlan();
            double h = o.TextHeight, fx = 1000.0 / o.HScale, fy = 1000.0 / o.VScale;
            Func<double, double> X = x => o.OriginX + x * fx;
            Func<double, double> Y = y => o.OriginY + y * fy;
            Func<double, double, XYZ> P = (x, y) => new XYZ(X(x), Y(y), 0);

            double vmax = 0, vmin = 0;       // extremos del eje de volumen
            double levelMax = 0, levelMin = 0;
            if (o.Type == MassDiagram.Curve)
            {
                if (curves == null) throw new ArgumentNullException("curves");
                plan.Add(DrawPrim.Polyline(LayerCut, curves.Cut.Select(v => P(v[0], v[1])), true, 1));
                plan.Add(DrawPrim.Polyline(LayerFill, curves.Fill.Select(v => P(v[0], v[1])), true, 1));
                vmax = curves.MaxCut; vmin = curves.MinFill;
                levelMax = vmax; levelMin = vmin;
            }
            else
            {
                if (blocks == null) throw new ArgumentNullException("blocks");
                for (int i = 0; i < blocks.Count; i++)
                {
                    var b = blocks[i];
                    double vol = o.UseRemaining ? b.Remaining : b.Volume;
                    if (o.UseRemaining && vol <= 1e-9) continue;
                    double height = b.Width <= 0 ? 0 : (b.IsCut ? vol : -vol) / b.Width;
                    string layer = b.IsCut ? LayerCut : LayerFill;
                    var rect = DrawPrim.Polyline(layer, new[] { P(b.PkStart, 0), P(b.PkEnd, 0), P(b.PkEnd, height), P(b.PkStart, height) }, true);
                    rect.ProfileNumber = i + 1;
                    plan.Add(rect);
                    // texto centrado y apoyado en el borde libre: sobre el desmonte, y bajo el terraplén a dos alturas de texto
                    double ty = Y(height) + (b.IsCut ? 0 : -2 * h);
                    var t = DrawPrim.TextAt(layer, b.LabelOf(vol), new XYZ(X(b.Center), ty, 0), new XYZ(X(b.Center), ty, 0), h, 0, 1, 1, "Standard", 7);
                    t.ProfileNumber = i + 1;
                    plan.Add(t);
                    vmax = Math.Max(vmax, height); vmin = Math.Min(vmin, height);
                }
                // los límites del eje de volúmenes son el mayor alto de bloque, con simetría
                double ext = Math.Max(vmax, -vmin);
                vmax = ext; vmin = -ext;
                levelMax = vmax; levelMin = vmin;
            }

            double x0 = o.PkStart, x1 = o.PkEnd;
            // ejes de volumen (VOLUMEN-DMASAS, verde pero con color 1 explícito como en el programa de referencia)
            plan.Add(DrawPrim.Line(LayerAxes, P(x1, vmax), P(x1, vmin), 1));
            plan.Add(DrawPrim.Line(LayerAxes, P(x0, vmax), P(x0, vmin), 1));
            plan.Add(DrawPrim.Line(LayerAxes, P(x0, 0), P(x1, 0), 1));

            // marcas de P.K.: de 20 en 20 (tras el origen) con un trazo de ±h/5 y el número a h/2, girado 90°
            double tick = h / 5;
            if (o.HInterval > 1e-9)
            {
                for (int k = (int)Math.Floor(x0 / o.HInterval + 1e-9) + 1; k * o.HInterval <= x1 + 1e-9; k++)
                {
                    double x = k * o.HInterval;
                    if (x <= x0 + 1e-9) continue;
                    plan.Add(DrawPrim.Line(LayerMarks, P(x, tick / fy), P(x, -tick / fy)));
                    if (o.VSeparators) plan.Add(DrawPrim.Line(LayerMarks, P(x, vmax), P(x, vmin), 8));
                    var t = DrawPrim.TextAt(LayerMarks, x.ToString("0.0", Inv), new XYZ(X(x), o.OriginY + h / 3, 0), new XYZ(X(x), o.OriginY + h / 3, 0), h / 2, Math.PI / 2, 0, 0, "Standard", 3);
                    plan.Add(t);
                }
            }

            // marcas de volumen: múltiplos del intervalo desde trunc(mín/I)·I hasta ceil(máx/I)·I (la regla de el programa de referencia, que no llega al mínimo si pasa de un intervalo)
            if (o.VInterval > 1e-9)
            {
                double top = levelMax > 1e-9 ? Math.Ceiling(levelMax / o.VInterval - 1e-9) * o.VInterval : 0;
                double bottom = levelMin < -1e-9 ? Math.Truncate(levelMin / o.VInterval) * o.VInterval : 0;
                for (double lv = bottom; lv <= top + 1e-9; lv += o.VInterval)
                {
                    double level = Math.Round(lv / o.VInterval) * o.VInterval;
                    if (o.HSeparators || Math.Abs(level) < 1e-9) plan.Add(DrawPrim.Line(LayerMarks, P(x0, level), P(x1, level), 7));
                    plan.Add(DrawPrim.Line(LayerMarks, new XYZ(X(x0) - tick, Y(level), 0), new XYZ(X(x0) + tick, Y(level), 0), 7));
                    if (o.Type == MassDiagram.Curve)
                        plan.Add(DrawPrim.TextAt(LayerMarks, level.ToString("0.###", Inv), new XYZ(X(x0) - h / 2, Y(level), 0), new XYZ(X(x0) - h / 2, Y(level), 0), h, 0, 2, 2, "Standard"));
                }
            }

            // rótulos de los ejes
            plan.Add(DrawPrim.TextAt(LayerMarks, "PK", new XYZ(X(x1) + 2 * h, o.OriginY, 0), new XYZ(X(x1) + 2 * h, o.OriginY, 0), 2 * h, 0, 0, 0, "Standard", 7));
            plan.Add(DrawPrim.TextAt(LayerMarks, "Volumen", new XYZ(X(x0) - 5 * h, o.OriginY, 0), new XYZ(X(x0) - 5 * h, o.OriginY, 0), 2 * h, Math.PI / 2, 0, 0, "Standard", 7));
            return plan;
        }
    }
}
