using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Primitivas de la matriz de perfiles de un <c>.TRA</c> (spec 034b, RF-2 a RF-5). Las constantes de posición salen de los volcados de el programa de referencia
    /// (<c>Funciones_probadas.md</c> §44) con altura de texto 1,5, celda de 70 y escalas 1:1000; los desplazamientos que dependen de la altura de texto se
    /// expresan en múltiplos de ella.
    /// </summary>
    public static class CrossDrawer
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Distancia del eje (cota del eje) al borde superior de la celda [APP §44.1].</summary>
        public const double AxisBelowTop = 30.5;
        /// <summary>Semialtura de la línea de eje [APP §44.1].</summary>
        public const double AxisHalf = 8.75;
        /// <summary>Del borde superior de la celda a la primera fila de la guitarra [APP §44.1].</summary>
        public const double GuitarTop = 43.819;
        /// <summary>Disposición del dibujo de perfiles esviados (.TRE), observada en el programa de referencia (§48.2): la guitarra empieza 0,818 más abajo, «Zt=» va en otro sitio y el rótulo «Esv=» queda 3 por debajo de él.</summary>
        public const double GuitarTopSkew = 44.637, ZtSkewDx = -8.4627, ZtSkewBelowTop = 28.363, EsvSkewBelowTop = 31.363, PkTextSkewBelowTop = 26.863;
        /// <summary>Del borde superior al texto «P.K.= … - Perfil nº …» [APP §44.1].</summary>
        public const double PkTextBelowTop = 27.681;
        /// <summary>Del borde superior al «plano de comparación» al que llegan las líneas de referencia [APP §44.2, d02b].</summary>
        public const double RefPlaneBelowTop = 31.069;

        /// <summary>
        /// Formato de el programa de referencia [APP §44.1, §44.2]: como «%.nf» de C (los empates exactos van al par: 1234.125 → «1234.12»), sin signo si un valor negativo
        /// redondea a cero («0.00»), pero con él si es el cero negativo del fichero («-0.000»).
        /// </summary>
        public static string F(double v, int d)
        {
            string s = ExactFixed(Math.Abs(v), d);
            bool nonZero = s.Any(ch => ch >= '1' && ch <= '9');
            bool neg = (v < 0 && nonZero) || (v == 0 && double.IsNegativeInfinity(1.0 / v));
            return neg ? "-" + s : s;
        }

        /// <summary>«%.nf» exacto de C para un valor no negativo: se redondea el valor binario exacto y los empates van al par.</summary>
        static string ExactFixed(double a, int d)
        {
            if (double.IsNaN(a) || double.IsInfinity(a)) return a.ToString(Inv);
            long bits = BitConverter.DoubleToInt64Bits(a);
            int exp = (int)((bits >> 52) & 0x7FF);
            long frac = bits & 0xFFFFFFFFFFFFFL;
            System.Numerics.BigInteger m = exp == 0 ? frac : frac | (1L << 52);
            int e = (exp == 0 ? 1 : exp) - 1075;
            var scaled = m * System.Numerics.BigInteger.Pow(10, d);
            System.Numerics.BigInteger q;
            if (e >= 0) q = scaled << e;
            else
            {
                var den = System.Numerics.BigInteger.One << (-e);
                System.Numerics.BigInteger rem;
                q = System.Numerics.BigInteger.DivRem(scaled, den, out rem);
                var twice = rem * 2;
                int cmp = twice.CompareTo(den);
                if (cmp > 0 || (cmp == 0 && !q.IsEven)) q += 1;
            }
            string digits = q.ToString(Inv);
            if (d == 0) return digits;
            if (digits.Length <= d) digits = new string('0', d - digits.Length + 1) + digits;
            return digits.Substring(0, digits.Length - d) + "." + digits.Substring(digits.Length - d);
        }

        /// <summary>Capa con prefijo: <c>PERTRAN-TERRENO</c>.</summary>
        public static string Layer(CrossDrawOptions o, string suffix)
        {
            return (string.IsNullOrWhiteSpace(o.LayerPrefix) ? "PERTRAN" : o.LayerPrefix.Trim()) + "-" + suffix;
        }

        /// <summary>Cota del perfil en la distancia 0 (interpolada; la del extremo más cercano si no la cruza).</summary>
        public static double AxisElevation(TraProfile p)
        {
            var pts = p.Points.OrderBy(t => t.Offset).ToList();
            if (pts.Count == 0) return 0;
            return ElevationAt(pts, 0);
        }

        /// <summary>Cota en una distancia por interpolación lineal (la del extremo más cercano fuera del perfil).</summary>
        public static double ElevationAt(List<TraPoint> pts, double offset)
        {
            if (pts.Count == 0) return 0;
            for (int i = 0; i < pts.Count; i++) if (Math.Abs(pts[i].Offset - offset) < 1e-9) return pts[i].Elevation;
            if (offset <= pts[0].Offset) return pts[0].Elevation;
            if (offset >= pts[pts.Count - 1].Offset) return pts[pts.Count - 1].Elevation;
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pts[i].Offset <= offset && pts[i + 1].Offset >= offset)
                {
                    double dx = pts[i + 1].Offset - pts[i].Offset;
                    return dx < 1e-12 ? pts[i].Elevation : pts[i].Elevation + (pts[i + 1].Elevation - pts[i].Elevation) * (offset - pts[i].Offset) / dx;
                }
            return pts[0].Elevation;
        }

        /// <summary>Plan de primitivas de toda la matriz. <paramref name="title"/> vacío: el de las opciones o «Perfiles».</summary>
        public static DrawPlan Build(TraDocument doc, CrossDrawOptions o, XYZ origin, string title)
        {
            var L = CrossLayout.Build(doc, o, origin);
            var plan = new DrawPlan();
            double h = o.TextHeight;
            string lTxt = Layer(o, "TEXTO"), lTer = Layer(o, "TERRENO"), lEje = Layer(o, "EJE"), lGui = Layer(o, "GUITARRA"), lGuiN = Layer(o, "GUITARRA_N");
            string style = string.IsNullOrWhiteSpace(o.TextStyle) ? "Standard" : o.TextStyle;
            double k = o.VScale > 0 ? o.HScale / o.VScale : 1;

            // Título general y escala, arriba a la izquierda [APP §44.1]
            plan.Add(DrawPrim.TextAt(lTxt, "ESCALA 1:" + o.HScale.ToString("0.##", Inv), new XYZ(origin.X, origin.Y, 0), new XYZ(origin.X, origin.Y, 0), h, 0, 2, 0, style, 7));
            plan.Add(DrawPrim.TextAt(lTxt, !string.IsNullOrWhiteSpace(title) ? title : (string.IsNullOrWhiteSpace(o.Title) ? "Perfiles" : o.Title),
                new XYZ(origin.X, origin.Y + 3 * h, 0), new XYZ(origin.X, origin.Y + 3 * h, 0), 2 * h, 0, 2, 0, style, 7));
            plan.Add(DrawPrim.PointAt(lTxt, new XYZ(origin.X, origin.Y, 0)));
            plan.Add(DrawPrim.PointAt(lTxt, new XYZ(origin.X, origin.Y + 3 * h, 0)));
            if (o.Guitar)
                plan.Add(DrawPrim.TextAt(lGui, "", new XYZ(origin.X + 0.55, origin.Y + 9 * h, 0), new XYZ(0, 0, 0), h, 0, 0, 0, style, 7));

            foreach (var c in L.Cells)
            {
                int startIdx = plan.Items.Count;
                var p = c.Profile;
                var pts = p.Points.OrderBy(t => t.Offset).ToList();
                if (pts.Count == 0) continue;
                double zE = ElevationAt(pts, 0);
                double yE = c.Top - AxisBelowTop;
                Func<double, double> Y = z => yE + (z - zE) * k;

                // Terreno y eje
                plan.Add(DrawPrim.Polyline(lTer, pts.Select(t => new XYZ(c.AxisX + t.Offset, Y(t.Elevation), 0))));
                double ah = o.Grid != DrawGrid.None ? 2 * AxisHalf : AxisHalf;   // con rejilla la línea de eje mide 35 en lugar de 17,5 [APP §44.3]
                plan.Add(DrawPrim.Line(lEje, new XYZ(c.AxisX, yE - ah, 0), new XYZ(c.AxisX, yE + ah, 0)));

                // Líneas de las capas de firme del segmento (spec 032b2, RF-6): misma transformación que el perfil
                if (o.LayerLines != null)
                    foreach (var seg in o.LayerLines(p.Pk))
                        plan.Add(DrawPrim.Line(CrossDrawOptions.LayerLinesLayerName, new XYZ(c.AxisX + seg.X0, Y(seg.Z0), 0), new XYZ(c.AxisX + seg.X1, Y(seg.Z1), 0)));

                // Texto del perfil: P.K. y número
                string head = "";
                if (o.ShowPk) head = o.PkPrefix + "  " + F(p.Pk, o.TextDecimals);
                if (o.ShowProfileNumber) head = head.Length > 0 ? head + " - " + o.ProfileNumberPrefix + c.Number : o.ProfileNumberPrefix + c.Number;
                if (head.Length > 0)
                    plan.Add(DrawPrim.TextAt(lTxt, head, new XYZ(c.AxisX, c.Top - (o.SkewLayout ? PkTextSkewBelowTop : PkTextBelowTop), 0), new XYZ(c.AxisX, c.Top - (o.SkewLayout ? PkTextSkewBelowTop : PkTextBelowTop), 0), 2 * h, 0, 1, 0, style, 7));

                if (o.ShowPartialDistance)
                {
                    double prev = c.Number > 1 ? L.Cells[c.Number - 2].Profile.Pk : p.Pk;
                    plan.Add(DrawPrim.TextAt(lTxt, o.PartialPrefix + F(p.Pk - prev, o.TextDecimals), new XYZ(c.AxisX, c.Top - (o.SkewLayout ? PkTextSkewBelowTop : PkTextBelowTop) - 3 * h, 0), new XYZ(c.AxisX, c.Top - (o.SkewLayout ? PkTextSkewBelowTop : PkTextBelowTop) - 3 * h, 0), h, 0, 1, 0, style, 7));
                }
                // Cota del eje («Zt=»), como elemento de la guitarra [APP §44.7]
                if (o.ShowTerrainElevation)
                {
                    int zd = o.TerrainDecimals >= 0 ? o.TerrainDecimals : o.TextDecimals;
                    string zt = o.TerrainPrefix + F(zE, zd);
                    if (o.TextPlacement == TextMode.Grouped) plan.Add(DrawPrim.TextAt(lTxt, zt, new XYZ(c.AxisX - 7.9166, yE + 2.0, 0), new XYZ(0, 0, 0), h, 0, 0, 0, style, 7));
                    else if (o.SkewLayout) plan.Add(DrawPrim.TextAt(lGuiN, zt, new XYZ(c.AxisX + ZtSkewDx, c.Top - ZtSkewBelowTop, 0), new XYZ(c.AxisX + ZtSkewDx, c.Top - ZtSkewBelowTop, 0), h, 0, 2, 1, style, 7));
                    else plan.Add(DrawPrim.TextAt(lGuiN, zt, new XYZ(c.AxisX - 7.3036, c.Top - 29.181, 0), new XYZ(c.AxisX - 7.3036, c.Top - 29.181, 0), h, 0, 2, 1, style, 7));
                }
                // Esviaje del corte («Esv=20.0» con un decimal), 3 por debajo de «Zt=», con los mismos decimales [APP §48.2]
                if (o.ShowSkew)
                    plan.Add(DrawPrim.TextAt(lTxt, o.SkewPrefix + F(p.Skew, o.TerrainDecimals >= 0 ? o.TerrainDecimals : o.TextDecimals), new XYZ(c.AxisX + ZtSkewDx, c.Top - EsvSkewBelowTop, 0), new XYZ(c.AxisX + ZtSkewDx, c.Top - EsvSkewBelowTop, 0), h, 0, 2, 1, style, 7));
                if (o.Grid != DrawGrid.None) AddGrid(plan, o, L, c, pts, zE, yE, k, style, h);

                // Marcas de los vértices
                var marks = MarkOffsets(pts, o);
                foreach (double m in marks)
                {
                    double yz = Y(ElevationAt(pts, m));
                    plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX + m, yz + h / 2, 0), new XYZ(c.AxisX + m, o.GuitarReferenceLines ? c.Top - RefPlaneBelowTop : yz - h / 2, 0)));
                }
                // Tres marcas más: eje, último y primero (llevan la cota Zt); no se prolongan con las líneas de referencia [APP §44.7]
                double yAx = Y(zE);
                plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX, yAx + h / 2, 0), new XYZ(c.AxisX, yAx - h / 2, 0)));
                var last = pts[pts.Count - 1]; var first = pts[0];
                plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX + last.Offset, Y(last.Elevation) - h / 2, 0), new XYZ(c.AxisX + last.Offset, Y(last.Elevation) + h / 2, 0)));
                plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX + first.Offset, Y(first.Elevation) - h / 2, 0), new XYZ(c.AxisX + first.Offset, Y(first.Elevation) + h / 2, 0)));

                if (o.ElevationsOnProfile || o.DistancesOnProfile || o.SlopesOnProfile || o.CircleMarks) AddOnProfile(plan, o, c, pts, Y, lTxt, Layer(o, "TEXTO_L"), style, h);
                if (o.Guitar) AddGuitar(plan, o, c, pts, marks, lGui, style, h, o.SkewLayout ? GuitarTopSkew : GuitarTop);
                for (int q = startIdx; q < plan.Items.Count; q++) plan.Items[q].ProfileNumber = c.Number;
            }
            return plan;
        }

        /// <summary>Nombres de los bloques de rejilla y regla.</summary>
        public const string GridBlock = "ITCP_REJILLA", RulerBlock = "ITCP_REGLA";

        /// <summary>
        /// Rejilla o regla vertical (RF-5) [APP §44.3]: una inserción del bloque por perfil en la cota entera inferior (Zt redondeada hacia abajo), con la capa
        /// <c>CAJETIN</c>, y dos textos <c>CAJETIN_TEXTO</c> con las cotas enteras de los extremos; el bloque se define una vez en el plan. Geometría propia
        /// (el programa de referencia no la expone en el volcado): marco de la longitud de la celda y de <c>DivisionsV</c> unidades de alto, con rayas horizontales cada unidad de
        /// cota (<c>CAJETIN_ORDENADAS</c>) y verticales en <c>DivisionsH</c> partes (<c>CAJETIN_ABSCISAS</c>).
        /// </summary>
        static void AddGrid(DrawPlan plan, CrossDrawOptions o, CrossLayoutInfo L, CrossCell c, List<TraPoint> pts, double zE, double yE, double k, string style, double h)
        {
            string name = o.Grid == DrawGrid.Grid ? GridBlock : RulerBlock;
            int divV = Math.Max(1, o.GridDivisionsV), divH = Math.Max(1, o.GridDivisionsH);
            double zLo = Math.Floor(zE), zHi = zLo + divV;
            double half = L.CellLength / 2;
            if (!plan.Blocks.ContainsKey(name))
            {
                var def = new List<DrawPrim>();
                string lAbs = "CAJETIN_ABSCISAS", lOrd = "CAJETIN_ORDENADAS";
                if (o.Grid == DrawGrid.Grid)
                {
                    def.Add(DrawPrim.Polyline(lOrd, new[] { new XYZ(-half, 0, 0), new XYZ(half, 0, 0), new XYZ(half, divV * k, 0), new XYZ(-half, divV * k, 0) }, true));
                    for (int i = 1; i < divV; i++) def.Add(DrawPrim.Line(lOrd, new XYZ(-half, i * k, 0), new XYZ(half, i * k, 0)));
                    for (int j = 1; j < divH; j++) def.Add(DrawPrim.Line(lAbs, new XYZ(-half + j * L.CellLength / divH, 0, 0), new XYZ(-half + j * L.CellLength / divH, divV * k, 0)));
                }
                else
                {
                    def.Add(DrawPrim.Line(lOrd, new XYZ(-half, 0, 0), new XYZ(-half, divV * k, 0)));
                    for (int i = 0; i <= divV; i++) def.Add(DrawPrim.Line(lOrd, new XYZ(-half, i * k, 0), new XYZ(-half + 1, i * k, 0)));
                }
                plan.Blocks[name] = def;
            }
            double y0 = yE + (zLo - zE) * k, y1 = yE + (zHi - zE) * k;
            plan.Add(DrawPrim.InsertAt("CAJETIN", name, new XYZ(c.AxisX, y0, 0)));
            plan.Add(DrawPrim.TextAt("CAJETIN_TEXTO", F(zHi, 0), new XYZ(c.AxisX + half + 2, y1, 0), new XYZ(c.AxisX + half + 2, y1, 0), h, 0, 0, 2, style, 7));
            plan.Add(DrawPrim.TextAt("CAJETIN_TEXTO", F(zLo, 0), new XYZ(c.AxisX + half + 2, y0, 0), new XYZ(c.AxisX + half + 2, y0, 0), h, 0, 0, 2, style, 7));
        }

        /// <summary>
        /// Elementos sobre el perfil (RF-4) [APP §44.2]: por vértice una marca (círculo de radio h/18,75 con una línea hasta h/2 por encima del terreno, o solo la línea),
        /// la cota (izquierda) y la distancia (derecha) verticales, y por tramo la pendiente en el punto medio, girada con el tramo; textos de altura h/4.
        /// </summary>
        static void AddOnProfile(DrawPlan plan, CrossDrawOptions o, CrossCell c, List<TraPoint> pts, Func<double, double> Y, string lTxt, string lTxtL, string style, double h)
        {
            double he = h / 4, up = h / 2, side = he / 4, r = 0.08 * h;
            bool vert = o.VerticalProfileTexts;
            for (int i = 0; i < pts.Count; i++)
            {
                double x = c.AxisX + pts[i].Offset, yz = Y(pts[i].Elevation);
                if (o.CircleMarks)
                {
                    plan.Add(DrawPrim.CircleAt(lTxt, new XYZ(x, yz, 0), r, 7));
                    plan.Add(DrawPrim.Line(lTxtL, new XYZ(x, yz + r, 0), new XYZ(x, yz + up, 0), 7));
                }
                else if (o.ElevationsOnProfile || o.DistancesOnProfile)
                    plan.Add(DrawPrim.Line(lTxtL, new XYZ(x, yz, 0), new XYZ(x, yz + up, 0), 7));
                if (o.ElevationsOnProfile)
                {
                    if (vert) plan.Add(DrawPrim.TextAt(lTxt, F(pts[i].Elevation, o.ProfileDecimals), new XYZ(x - side, yz + up, 0), new XYZ(0, 0, 0), he, Math.PI / 2, 0, 0, style, 7));
                    else plan.Add(DrawPrim.TextAt(lTxt, F(pts[i].Elevation, o.ProfileDecimals), new XYZ(x, yz + up + he, 0), new XYZ(0, 0, 0), he, 0, 0, 0, style, 7));
                }
                if (o.DistancesOnProfile)
                {
                    if (vert) plan.Add(DrawPrim.TextAt(lTxt, F(Math.Abs(pts[i].Offset), o.ProfileDecimals), new XYZ(x - side, yz + up, 0), new XYZ(x + side, yz + up, 0), he, Math.PI / 2, 0, 3, style, 7));
                    else plan.Add(DrawPrim.TextAt(lTxt, F(Math.Abs(pts[i].Offset), o.ProfileDecimals), new XYZ(x, yz + up, 0), new XYZ(x, yz + up, 0), he, 0, 1, 3, style, 7));
                }
            }
            if (!o.SlopesOnProfile) return;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double dx = pts[i + 1].Offset - pts[i].Offset, dz = pts[i + 1].Elevation - pts[i].Elevation;
                double x0 = c.AxisX + pts[i].Offset, y0 = Y(pts[i].Elevation), x1 = c.AxisX + pts[i + 1].Offset, y1 = Y(pts[i + 1].Elevation);
                double mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
                double ang = Math.Atan2(y1 - y0, x1 - x0); if (ang < 0) ang += 2 * Math.PI;
                // Pendiente hacia fuera del eje (a la izquierda se invierte); con un desnivel dibujado de 1 mm o menos, «0%» sin justificar [APP §44.2]
                if (Math.Abs(y1 - y0) < 0.0015 && Math.Abs(dx) >= 1e-9)
                {
                    plan.Add(DrawPrim.TextAt(lTxt, "0%", new XYZ(mx, my, 0), new XYZ(0, 0, 0), he, ang, 0, 0, style, 7));
                    continue;
                }
                double outward = (pts[i].Offset + pts[i + 1].Offset) / 2 < 0 ? -1 : 1;
                string s = Math.Abs(dx) < 1e-9 ? "V." : F(outward * dz / dx * 100, 2) + "%";
                plan.Add(DrawPrim.TextAt(lTxt, s, new XYZ(mx, my, 0), new XYZ(mx, my, 0), he, ang, 1, 0, style, 7));
            }
        }

        /// <summary>Distancias de las marcas: una por vértice o, a intervalo, extremos, eje y múltiplos del intervalo [APP §44.1, §44.7].</summary>
        public static List<double> MarkOffsets(List<TraPoint> pts, CrossDrawOptions o)
        {
            if (o.Marks == GuitarMarks.PerVertex || o.MarkInterval <= 0) return pts.Select(t => t.Offset).ToList();
            double lo = pts[0].Offset, hi = pts[pts.Count - 1].Offset;
            // El eje se marca en el vértice más cercano a 0 si está a menos de 1,5 mm (puede ser «-0.000»)
            double axis = pts.OrderBy(t => Math.Abs(t.Offset)).First().Offset;
            var set = new List<double> { lo, Math.Abs(axis) < 0.0015 ? axis : 0, hi };
            for (double d = o.MarkInterval; d < hi; d += o.MarkInterval) set.Add(d);
            for (double d = -o.MarkInterval; d > lo; d -= o.MarkInterval) set.Add(d);
            return set.Where(x => x >= lo - 1e-9 && x <= hi + 1e-9).Distinct().OrderBy(x => x).ToList();
        }

        /// <summary>Fila de la guitarra: título y texto en cada distancia.</summary>
        sealed class GuitarRowSpec { public string Title; public Func<double, string> TextAt; }

        /// <summary>Filas de la guitarra: las fijas de siempre o, con una guitarra definida (spec 035), las de sus elementos que valen para transversales.</summary>
        static List<GuitarRowSpec> GuitarRowsFor(CrossDrawOptions o, CrossCell c, List<TraPoint> pts, List<double> marks)
        {
            var rows = new List<GuitarRowSpec>();
            if (o.GuitarDef == null)
            {
                if (o.GuitarDistances) rows.Add(new GuitarRowSpec { Title = "Distancias", TextAt = m => F(m, o.TextDecimals) });
                if (o.GuitarElevations) rows.Add(new GuitarRowSpec { Title = "Cota Terreno", TextAt = m => F(ElevationAt(pts, m), o.TextDecimals) });
                if (o.GuitarCodes) rows.Add(new GuitarRowSpec { Title = "Códigos", TextAt = m => CodeAt(pts, m) });
                return rows;
            }
            var line = new GuitarLine();
            foreach (var t in pts) line.Add(t.Offset, t.Elevation);
            var data = new GuitarData { Marks = marks, Terrain = line, CodeAt = m => CodeAt(pts, m), ProfileNumber = "Perfil nº " + c.Number, StartPk = c.Profile.Pk };
            foreach (var e in o.GuitarDef.Active)
            {
                var entry = GuitarDefinition.Entry(e.Type);
                if (entry == null || !entry.Cross) continue;   // elementos de longitudinal (pendientes, rojas, rasante…): no valen en un corte
                var cells = GuitarRows.Compute(e, data, null);
                if (cells.Count == 0) continue;               // sin datos (segundo terreno, rasante…): no se dibuja la fila
                string title = string.IsNullOrEmpty(e.Title) ? entry.Name : e.Title;
                rows.Add(new GuitarRowSpec { Title = title, TextAt = m => { var cell = cells.FirstOrDefault(q => Math.Abs(q.D - m) < 1e-9); return cell == null ? null : cell.Text; } });
            }
            return rows;
        }

        static void AddGuitar(DrawPlan plan, CrossDrawOptions o, CrossCell c, List<TraPoint> pts, List<double> marks, string lGui, string style, double h, double guitarTop)
        {
            var rows = GuitarRowsFor(o, c, pts, marks);
            double pitch = o.ElementInterval + 4;
            double tick = 0.08 * h, textUp = 0.16 * h;
            for (int r = 0; r < rows.Count; r++)
            {
                double y = c.Top - guitarTop - r * pitch;
                double x0 = c.AxisX + pts[0].Offset, x1 = c.AxisX + pts[pts.Count - 1].Offset;
                plan.Add(DrawPrim.Line(lGui, new XYZ(x0, y, 0), new XYZ(x1, y, 0)));
                double lastX = double.NegativeInfinity;
                foreach (double m in marks)
                {
                    double x = c.AxisX + m;
                    if (o.OverlapControl > 0 && x - lastX < o.OverlapControl) continue;
                    lastX = x;
                    plan.Add(DrawPrim.Line(lGui, new XYZ(x, y - tick, 0), new XYZ(x, y + tick, 0)));
                    string s = rows[r].TextAt(m);
                    if (s == null) continue;
                    if (o.GuitarVertical) plan.Add(DrawPrim.TextAt(lGui, s, new XYZ(x + h / 2, y + textUp, 0), new XYZ(x, y + textUp, 0), h, Math.PI / 2, 0, 2, style, 7));
                    else plan.Add(DrawPrim.TextAt(lGui, s, new XYZ(x, y + textUp, 0), new XYZ(x, y + textUp, 0), h, 0, 1, 0, style, 7));
                }
                plan.Add(DrawPrim.TextAt(lGui, rows[r].Title, new XYZ(x0 - 15 - 7, y + 2 * h, 0), new XYZ(x0 - 15, y + 2 * h, 0), h, 0, 2, 2, style, 7));
            }
        }

        static string CodeAt(List<TraPoint> pts, double offset)
        {
            var t = pts.FirstOrDefault(q => Math.Abs(q.Offset - offset) < 1e-9);
            if (t == null) t = pts.OrderBy(q => Math.Abs(q.Offset - offset)).First();
            return t.Layer ?? "";
        }
    }
}
