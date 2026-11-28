using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Dibujo de perfiles longitudinales y transversales con guitarra.</summary>
    public static class ProfileDrawer
    {
        // ------------------------------------------------------------------ Longitudinal

        public sealed class LongLayout
        {
            public double Datum, Top, Above, Below;
            public bool Valid;
        }

        public static LongLayout ComputeLayout(IList<List<ProfilePoint>> profs, LongProfileOptions o)
        {
            var zs = profs.SelectMany(p => p).Where(p => !double.IsNaN(p.Z)).Select(p => p.Z).ToList();
            var l = new LongLayout();
            if (zs.Count == 0) return l;
            double tick = o.ZTick > 0 ? o.ZTick : 5;
            double zmin = zs.Min(), zmax = zs.Max();
            l.Datum = o.AutoDatum ? Math.Floor(zmin / tick) * tick - tick : o.Datum;
            l.Top = Math.Ceiling(zmax / tick) * tick;
            if (l.Top <= l.Datum) l.Top = l.Datum + tick;
            double h = o.TextHeight;
            l.Above = (l.Top - l.Datum) * o.Exaggeration + 6 * h;
            var gd = GuitarFile.Resolve(o.GuitarSpec);
            l.Below = gd != null ? GuitarGrade.ForProfile(gd).Active.Sum(e => e.RowHeight) : RowCount(profs.Count, o) * RowHeight(o);
            l.Valid = true;
            return l;
        }

        static int RowCount(int surfaces, LongProfileOptions o) => surfaces + 1 + (o.PartialDistances ? 1 : 0);
        static double RowHeight(LongProfileOptions o) => o.TextHeight * 7;

        public static void DrawLongitudinal(Transaction tr, Database db, string name, Alignment al,
            IList<string> names, IList<List<ProfilePoint>> profs, LongProfileOptions o, Point3d origin, LongLayout lay,
            IList<ProfileMark> marks = null, IList<string> surfaceLayers = null, IList<int> surfaceColors = null)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            string P = string.IsNullOrWhiteSpace(o.LayerPrefix) ? "PERLONG" : o.LayerPrefix.Trim();
            string lTer = CadUtil.CleanSymbolName(P + "-TERRENO"), lTer2 = CadUtil.CleanSymbolName(P + "-TERRENO2"),
                   lOrd = CadUtil.CleanSymbolName(P + "-ORDENADAS"), lGui = CadUtil.CleanSymbolName(P + "-GUITARRA"),
                   lTxt = CadUtil.CleanSymbolName(P + "-TEXTOS"), lGrid = CadUtil.CleanSymbolName(P + "-REJILLA");
            CadUtil.EnsureLayer(tr, db, lTer, 3);
            CadUtil.EnsureLayer(tr, db, lTer2, 1);
            CadUtil.EnsureLayer(tr, db, lOrd, 8);
            CadUtil.EnsureLayer(tr, db, lGui, 7);
            CadUtil.EnsureLayer(tr, db, lTxt, 7);
            if (o.DrawGrid) CadUtil.EnsureLayer(tr, db, lGrid, 9);
            var style = CadUtil.EnsureTextStyle(tr, db, o.TextStyle);

            double h = o.TextHeight, k = o.Exaggeration, L = al.Length, pk0 = o.StartPk;
            double rowH = RowHeight(o), titleW = 18 * h;
            int nRows = RowCount(profs.Count, o);
            double ox = origin.X, oy = origin.Y;
            double X(double d) => ox + d;
            double Y(double z) => oy + (z - lay.Datum) * k;

            // Terrenos
            Polyline firstTerrain = null;
            for (int i = 0; i < profs.Count; i++)
            {
                string lSurf = surfaceLayers != null && i < surfaceLayers.Count ? CadUtil.CleanSymbolName(surfaceLayers[i]) : (i == 0 ? lTer : lTer2);
                if (surfaceLayers != null && i < surfaceLayers.Count) CadUtil.EnsureLayer(tr, db, lSurf, surfaceColors != null && i < surfaceColors.Count ? (short)surfaceColors[i] : (short)7);
                var pl = DrawProfileLine(tr, ms, lSurf, profs[i], p => X(p.Dist), p => Y(p.Z));
                if (i == 0) firstTerrain = pl;
            }

            if (marks != null && marks.Count > 0)
                DrawMarks(tr, db, ms, CadUtil.CleanSymbolName(P + "-INTERSECCIONES"), style, marks, profs, oy, X, Y, h,
                    m => o.MarkDetails ? "  PK " + GeomUtil.FormatPk(pk0 + m.Dist) : "", o.MarkDetails);

            var gd = GuitarFile.Resolve(o.GuitarSpec);
            // Estaciones a rotular
            var st = new List<double> { 0, L };
            if (o.LabelInterval > 0)
            {
                double first = Math.Ceiling(pk0 / o.LabelInterval) * o.LabelInterval - pk0;
                for (double d = first; d < L; d += o.LabelInterval) st.Add(d);
            }
            if (o.LabelVertices) st.AddRange(al.InteriorVertexStations());
            GeomUtil.SortUnique(st, 1e-6);
            // Evitar textos solapados (se conservan los extremos)
            var lab = new List<double>();
            foreach (double d in st)
            {
                if (lab.Count > 0 && d - lab[lab.Count - 1] < 1.3 * h && d < L - 1e-9) continue;
                if (d >= L - 1e-9 && lab.Count > 0 && L - lab[lab.Count - 1] < 1.3 * h) lab.RemoveAt(lab.Count - 1);
                lab.Add(d);
            }


            // La línea interior (y la escala de cotas) se separa del PK 0 para que los textos verticales no la toquen.
            double xi = ox - 1.2 * h, x0 = xi - titleW, x1 = ox + L + 1.2 * h;
            if (gd != null) DrawDefinedGuitar(tr, db, gd, profs, lab, o, P, h, ox, oy, L, pk0, firstTerrain, lay, origin, X, Y, lOrd);
            else
            {
                // Guitarra: líneas horizontales y verticales
                // Datos del perfil para la rasante (006c): marco, guitarra y capas, en el XDATA del terreno
                if (firstTerrain != null)
                {
                    CadUtil.EnsureRegApp(tr, db);
                    TagProfile(firstTerrain, lay, o, origin, L, nRows, rowH, x0, xi, x1, P);
                }
                for (int r = 0; r <= nRows; r++) CadUtil.AddLine(tr, ms, lGui, new Point3d(x0, oy - r * rowH, 0), new Point3d(x1, oy - r * rowH, 0));
                foreach (double x in new[] { x0, xi, x1 }) CadUtil.AddLine(tr, ms, lGui, new Point3d(x, oy, 0), new Point3d(x, oy - nRows * rowH, 0));

                // Títulos de filas
                var titles = new List<string>();
                for (int i = 0; i < profs.Count; i++) titles.Add(profs.Count > 1 ? "COTA " + names[i].ToUpperInvariant() : "COTA TERRENO");
                titles.Add("DISTANCIA AL ORIGEN");
                if (o.PartialDistances) titles.Add("DISTANCIAS PARCIALES");
                for (int r = 0; r < titles.Count; r++)
                    CadUtil.AddText(tr, db, ms, lTxt, style, titles[r], new Point3d(x0 + h, oy - (r + 0.5) * rowH, 0), h, 0,
                        TextHorizontalMode.TextLeft, TextVerticalMode.TextVerticalMid);

                CadUtil.AddText(tr, db, ms, lTxt, style, "PC = " + CadUtil.F(lay.Datum, 2), new Point3d(x0, oy + 0.6 * h, 0), h, 0);

                double prev = double.NaN;
                foreach (double d in lab)
                {
                    double x = X(d);
                    double zTop = double.NaN;
                    for (int i = 0; i < profs.Count; i++)
                    {
                        double z = Alignment.ZAt(profs[i], d);
                        if (!double.IsNaN(z)) zTop = double.IsNaN(zTop) ? z : Math.Max(zTop, z);
                        string tz = double.IsNaN(z) ? "" : CadUtil.F(z, 2);
                        if (tz.Length > 0) VText(tr, db, ms, lTxt, style, tz, x, oy - (i + 0.5) * rowH, h);
                    }
                    string tpk = o.PkFormat ? GeomUtil.FormatPk(pk0 + d) : CadUtil.F(pk0 + d, 2);
                    VText(tr, db, ms, lTxt, style, tpk, x, oy - (profs.Count + 0.5) * rowH, h);
                    if (o.PartialDistances && !double.IsNaN(prev))
                        VText(tr, db, ms, lTxt, style, CadUtil.F(d - prev, 2), (x + X(prev)) / 2, oy - (profs.Count + 1.5) * rowH, h * 0.8);
                    prev = d;
                    if (o.DrawOrdinates && !double.IsNaN(zTop) && d > 1e-9 && d < L - 1e-9)
                        CadUtil.AddLine(tr, ms, lOrd, new Point3d(x, oy, 0), new Point3d(x, Y(zTop), 0));
                }
                // Ordenadas en los extremos y bordes
                foreach (double d in new[] { 0.0, L })
                {
                    double zt = profs.Select(p => Alignment.ZAt(p, d)).Where(z => !double.IsNaN(z)).DefaultIfEmpty(double.NaN).Max();
                    if (!double.IsNaN(zt)) CadUtil.AddLine(tr, ms, lOrd, new Point3d(X(d), oy, 0), new Point3d(X(d), Y(zt), 0));
                }

            }

            // Escala de cotas
            double tick = o.ZTick > 0 ? o.ZTick : 5;
            CadUtil.AddLine(tr, ms, lGui, new Point3d(xi, oy, 0), new Point3d(xi, Y(lay.Top), 0));
            for (double z = lay.Datum; z <= lay.Top + 1e-9; z += tick)
            {
                double y = Y(z);
                CadUtil.AddLine(tr, ms, lGui, new Point3d(xi - h, y, 0), new Point3d(xi, y, 0));
                if (z > lay.Datum + 1e-9) // la cota del plano de comparación ya se rotula como "PC ="
                    CadUtil.AddText(tr, db, ms, lTxt, style, CadUtil.F(z, tick < 1 ? 2 : 0), new Point3d(xi - 1.5 * h, y, 0), h * 0.8, 0,
                        TextHorizontalMode.TextRight, TextVerticalMode.TextVerticalMid);
                if (o.DrawGrid && z > lay.Datum + 1e-9) CadUtil.AddLine(tr, ms, lGrid, new Point3d(ox, y, 0), new Point3d(x1, y, 0));
            }

            // Título
            double ty = Y(lay.Top) + 3 * h;
            CadUtil.AddText(tr, db, ms, lTxt, style, "PERFIL LONGITUDINAL " + name, new Point3d(ox + L / 2, ty + 1.8 * h, 0), h * 1.6, 0,
                TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);
            string sub = "Longitud " + CadUtil.F(L, 2) + " m   -   Exageración vertical x" + CadUtil.F(k, k % 1 == 0 ? 0 : 2);
            if (profs.Count > 1) sub += "   -   " + string.Join(" / ", names);
            CadUtil.AddText(tr, db, ms, lTxt, style, sub, new Point3d(ox + L / 2, ty, 0), h * 0.9, 0,
                TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);
        }

        /// <summary>
        /// Guitarra definida (spec 035): filas calculadas por el núcleo (<see cref="GuitarLayout"/>) y escritas con el mismo servicio que el dibujo de transversales.
        /// Los datos del perfil (006c) guardan el alto de la guitarra en filas del alto estándar, de modo que las filas que añada la rasante van debajo.
        /// </summary>
        static void DrawDefinedGuitar(Transaction tr, Database db, GuitarDefinition gd, IList<List<ProfilePoint>> profs, List<double> lab, LongProfileOptions o, string prefix,
            double h, double ox, double oy, double L, double pk0, Polyline firstTerrain, LongLayout lay, Point3d origin, Func<double, double> X, Func<double, double> Y, string lOrd)
        {
            Func<List<ProfilePoint>, GuitarLine> lineOf = pr =>
            {
                var gl = new GuitarLine();
                foreach (var q in pr) if (!double.IsNaN(q.Z)) gl.Add(q.Dist, q.Z);
                return gl;
            };
            var data = new GuitarData { Marks = lab.ToList(), StartPk = pk0, Terrain = lineOf(profs[0]), Terrain2 = profs.Count > 1 ? lineOf(profs[1]) : null };
            var lo = new GuitarLayoutOptions { LayerPrefix = CadUtil.CleanSymbolName(prefix), TextStyle = o.TextStyle ?? "Standard", TextHeight = h, TitleHeight = 1.5 * h };
            var res = GuitarLayout.Build(GuitarGrade.ForProfile(gd), data, ox, oy, lo);
            var skipped = GuitarGrade.GradeElements(gd).Concat(gd.Active.Where(e => { var c = GuitarDefinition.Entry(e.Type); return c != null && c.NeedsAxis; })).Select(e => e.Title).ToList();
            if (skipped != null && skipped.Count > 0) CadUtil.Msg("Guitarra: «" + string.Join("», «", skipped) + "» no se dibujan con el perfil: las de rasante las añade el comando de la rasante y las de eje aún no se dibujan.");
            List<string> w;
            CrossDrawService.Write(tr, db, res.Plan, "", new Dictionary<int, double>(), out w, o.TextStyle ?? "Standard");
            if (firstTerrain != null)
            {
                double stdRow = RowHeight(o);
                int rows = (int)Math.Ceiling(res.Height / stdRow - 1e-9);
                double xl = ox - 1;
                CadUtil.EnsureRegApp(tr, db);
                TagProfile(firstTerrain, lay, o, origin, L, rows, stdRow, xl - lo.TitleOffset, xl, xl + L, prefix);
            }
            var ms = CadUtil.ModelSpace(tr, db);
            if (o.DrawOrdinates)
            {
                foreach (double d in lab)
                {
                    double zTop = profs.Select(p => Alignment.ZAt(p, d)).Where(z => !double.IsNaN(z)).DefaultIfEmpty(double.NaN).Max();
                    if (!double.IsNaN(zTop)) CadUtil.AddLine(tr, ms, lOrd, new Point3d(X(d), oy, 0), new Point3d(X(d), Y(zTop), 0));
                }
            }
            foreach (string m in res.Warnings.Distinct()) CadUtil.Msg("Guitarra: " + m);
        }

        /// <summary>
        /// Cruces con otras líneas: una línea vertical desde el plano de comparación hasta algo por encima del terreno,
        /// con el rótulo en vertical pegado a ella (por debajo del terreno, donde no estorba al resto del perfil).
        /// </summary>
        static void DrawMarks(Transaction tr, Database db, BlockTableRecord ms, string layer, ObjectId style, IList<ProfileMark> marks,
            IList<List<ProfilePoint>> terrains, double baseY, Func<double, double> X, Func<double, double> Y, double h,
            Func<ProfileMark, string> extra, bool withZ)
        {
            CadUtil.EnsureLayer(tr, db, layer, 6);
            foreach (var m in marks)
            {
                double x = X(m.Dist);
                double z = terrains.Select(t => Alignment.ZAt(t, m.Dist)).Where(v => !double.IsNaN(v)).DefaultIfEmpty(double.NaN).Max();
                double top = double.IsNaN(z) ? baseY + 10 * h : Y(z) + 2 * h;
                // Mismo color que la línea cortada (camino asfaltado, límite de cantera...)
                var color = m.Rgb >= 0 ? Autodesk.AutoCAD.Colors.Color.FromRgb((byte)(m.Rgb >> 16), (byte)(m.Rgb >> 8), (byte)m.Rgb)
                          : m.Aci > 0 && m.Aci < 256 ? Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, m.Aci) : null;
                var ln = CadUtil.AddLine(tr, ms, layer, new Point3d(x, baseY, 0), new Point3d(x, top, 0));
                if (color != null) ln.Color = color;
                string s = (m.Label ?? "") + extra(m) + (withZ && !double.IsNaN(z) ? "  Z " + CadUtil.F(z, 2) : "");
                if (s.Trim().Length == 0) continue;
                var tx = CadUtil.AddText(tr, db, ms, layer, style, s.Trim(), new Point3d(x - 0.3 * h, baseY + 0.8 * h, 0), h * 0.8, Math.PI / 2,
                    TextHorizontalMode.TextLeft, TextVerticalMode.TextBottom);
                if (color != null) tx.Color = color;
            }
        }

        static void VText(Transaction tr, Database db, BlockTableRecord ms, string layer, ObjectId style, string s, double x, double y, double h)
            => CadUtil.AddText(tr, db, ms, layer, style, s, new Point3d(x, y, 0), h, Math.PI / 2, TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);

        /// <summary>Dibuja el perfil como polilíneas (una por tramo con cota) y devuelve la primera (null si no hay ninguna).</summary>
        static Polyline DrawProfileLine(Transaction tr, BlockTableRecord ms, string layer, List<ProfilePoint> prof,
                                    Func<ProfilePoint, double> fx, Func<ProfilePoint, double> fy)
        {
            var run = new List<Point2d>();
            Polyline first = null;
            void Flush()
            {
                if (run.Count >= 2) { var pl = CadUtil.AddPolyline(tr, ms, layer, run); if (first == null) first = pl; }
                run.Clear();
            }
            foreach (var p in prof)
            {
                if (double.IsNaN(p.Z)) { Flush(); continue; }
                run.Add(new Point2d(fx(p), fy(p)));
            }
            Flush();
            return first;
        }

        // ------------------------------------------------------------------ Datos del perfil (spec 006c)

        /// <summary>Tipo de datos extendidos con que se marca la primera polilínea del terreno de un perfil longitudinal.</summary>
        public const string ProfileKind = "PERFIL";

        /// <summary>Marco y guitarra de un perfil longitudinal dibujado, leídos de los datos extendidos de su terreno.</summary>
        public sealed class ProfileData
        {
            public ProfileFrame Frame = new ProfileFrame();
            public double Length, TextHeight, RowHeight, X0, Xi, X1;
            public int Rows;
            public string LayerPrefix = "PERLONG", TextStyle = "";
            public ObjectId TerrainId;
        }

        static void TagProfile(Polyline terrain, LongLayout lay, LongProfileOptions o, Point3d origin, double length, int rows, double rowH, double x0, double xi, double x1, string prefix)
        {
            CadUtil.SetXData(terrain, ProfileKind,
                new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)1),
                new TypedValue((int)DxfCode.ExtendedDataReal, origin.X), new TypedValue((int)DxfCode.ExtendedDataReal, origin.Y),
                new TypedValue((int)DxfCode.ExtendedDataReal, lay.Datum), new TypedValue((int)DxfCode.ExtendedDataReal, o.Exaggeration),
                new TypedValue((int)DxfCode.ExtendedDataReal, o.StartPk), new TypedValue((int)DxfCode.ExtendedDataReal, length),
                new TypedValue((int)DxfCode.ExtendedDataReal, o.TextHeight), new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)rows),
                new TypedValue((int)DxfCode.ExtendedDataReal, rowH), new TypedValue((int)DxfCode.ExtendedDataReal, x0),
                new TypedValue((int)DxfCode.ExtendedDataReal, xi), new TypedValue((int)DxfCode.ExtendedDataReal, x1),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, prefix), new TypedValue((int)DxfCode.ExtendedDataAsciiString, o.TextStyle ?? ""));
        }

        static double Real(TypedValue v) => v.Value is double d ? d : Convert.ToDouble(v.Value, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Lee los datos de un perfil (null si la entidad no es el terreno de un perfil de IM-Terra con datos de la 006c).</summary>
        /// <summary>
        /// Rellena de desmonte y de terraplén cada perfil de <paramref name="profs"/> frente al de referencia (spec 042): sombreado sólido con la misma escala que
        /// <see cref="DrawLongitudinal"/> (mismo origen y mismo plano de comparación).
        /// </summary>
        public static int DrawLongitudinalFill(Transaction tr, Database db, IList<List<ProfilePoint>> profs, int refIdx, ISet<int> only, LongProfileOptions o, Point3d origin, LongLayout lay, int cutColor, int fillColor, string layerPrefix = "PERTRAN")
        {
            var ms = CadUtil.ModelSpace(tr, db);
            string lCut = CadUtil.CleanSymbolName(layerPrefix + "-DESMONTE"), lFill = CadUtil.CleanSymbolName(layerPrefix + "-TERRAPLEN");
            CadUtil.EnsureLayer(tr, db, lCut, (short)cutColor);
            CadUtil.EnsureLayer(tr, db, lFill, (short)fillColor);
            int n = 0;
            for (int i = 0; i < profs.Count; i++)
            {
                if (i == refIdx || (only != null && !only.Contains(i))) continue;
                foreach (var reg in CompareLong.Regions(profs[refIdx], profs[i], 0.01))
                {
                    var pts = reg.Polygon.Select(q => new XYZ(origin.X + q[0], origin.Y + (q[1] - lay.Datum) * o.Exaggeration, 0)).ToList();
                    CrossDrawService.AddHatch(tr, ms, reg.Fill ? lFill : lCut, reg.Fill ? fillColor : cutColor, pts);
                    n++;
                }
            }
            return n;
        }

        public static ProfileData ReadProfile(Transaction tr, ObjectId id)
        {
            if (id.IsNull) return null;
            var o = tr.GetObject(id, OpenMode.ForRead);
            if (CadUtil.XKind(o) != ProfileKind) return null;
            var x = CadUtil.GetXData(o);
            if (x == null || x.Length < 17) return null;
            var d = new ProfileData { TerrainId = id };
            d.Frame.OriginX = Real(x[3]); d.Frame.OriginY = Real(x[4]); d.Frame.Datum = Real(x[5]);
            d.Frame.Exaggeration = Real(x[6]); d.Frame.Pk0 = Real(x[7]);
            d.Length = Real(x[8]); d.TextHeight = Real(x[9]); d.Rows = Convert.ToInt32(x[10].Value);
            d.RowHeight = Real(x[11]); d.X0 = Real(x[12]); d.Xi = Real(x[13]); d.X1 = Real(x[14]);
            d.LayerPrefix = x[15].Value as string ?? "PERLONG"; d.TextStyle = x[16].Value as string ?? "";
            return d.Frame.IsValid ? d : null;
        }

        /// <summary>
        /// Añade una fila a la guitarra de un perfil (bajo las que ya tiene): su línea, su título y un texto vertical en cada PK dado.
        /// Actualiza el número de filas en los datos del perfil. Devuelve el índice (0…) de la fila nueva.
        /// </summary>
        public static int AddGuitarRow(Transaction tr, Database db, ProfileData d, string title, IList<double> pks, IList<string> texts)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            string lGui = CadUtil.CleanSymbolName(d.LayerPrefix + "-GUITARRA"), lTxt = CadUtil.CleanSymbolName(d.LayerPrefix + "-TEXTOS");
            CadUtil.EnsureLayer(tr, db, lGui, 7);
            CadUtil.EnsureLayer(tr, db, lTxt, 7);
            var style = CadUtil.EnsureTextStyle(tr, db, d.TextStyle);
            double oy = d.Frame.OriginY, h = d.TextHeight, rowH = d.RowHeight;
            int r = d.Rows;
            double yTop = oy - r * rowH, yBot = oy - (r + 1) * rowH;
            CadUtil.AddLine(tr, ms, lGui, new Point3d(d.X0, yBot, 0), new Point3d(d.X1, yBot, 0));
            foreach (double x in new[] { d.X0, d.Xi, d.X1 }) CadUtil.AddLine(tr, ms, lGui, new Point3d(x, yTop, 0), new Point3d(x, yBot, 0));
            CadUtil.AddText(tr, db, ms, lTxt, style, title, new Point3d(d.X0 + h, yTop - 0.5 * rowH, 0), h, 0,
                TextHorizontalMode.TextLeft, TextVerticalMode.TextVerticalMid);
            for (int i = 0; i < pks.Count; i++)
            {
                if (string.IsNullOrEmpty(texts[i])) continue;
                double x = d.Frame.OriginX + (pks[i] - d.Frame.Pk0);
                VText(tr, db, ms, lTxt, style, texts[i], x, yTop - 0.5 * rowH, h);
            }
            var o = tr.GetObject(d.TerrainId, OpenMode.ForWrite);
            var xd = CadUtil.GetXData(o);
            xd[10] = new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(r + 1));
            var rb = new ResultBuffer(xd);
            o.XData = rb;
            d.Rows = r + 1;
            return r;
        }

        // ------------------------------------------------------------------ Transversales

        public static void DrawSections(Transaction tr, Database db, IList<CrossSection> secs, IList<string> names,
                                        CrossOptions o, Point3d origin, double startPk)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            string P = string.IsNullOrWhiteSpace(o.LayerPrefix) ? "PERTRANS" : o.LayerPrefix.Trim();
            string lTer = CadUtil.CleanSymbolName(P + "-TERRENO"), lTer2 = CadUtil.CleanSymbolName(P + "-TERRENO2"),
                   lEje = CadUtil.CleanSymbolName(P + "-EJE"), lGui = CadUtil.CleanSymbolName(P + "-GUITARRA"),
                   lTxt = CadUtil.CleanSymbolName(P + "-TEXTOS"), lPlan = CadUtil.CleanSymbolName(P + "-PLANTA");
            CadUtil.EnsureLayer(tr, db, lTer, 3);
            CadUtil.EnsureLayer(tr, db, lTer2, 1);
            CadUtil.EnsureLayer(tr, db, lEje, 1);
            CadUtil.EnsureLayer(tr, db, lGui, 7);
            CadUtil.EnsureLayer(tr, db, lTxt, 7);
            if (o.DrawPlan) CadUtil.EnsureLayer(tr, db, lPlan, 6);
            var style = CadUtil.EnsureTextStyle(tr, db, o.TextStyle);

            double h = o.TextHeight, k = o.Exaggeration, W = o.Left + o.Right;
            int nSurf = secs.Count > 0 ? secs[0].Terrains.Count : 1;
            int nRows = nSurf + 1;
            double rowH = 6 * h, titleW = 16 * h;

            // Rango de cada sección y altura máxima
            var datums = new double[secs.Count];
            double maxTop = 0;
            for (int i = 0; i < secs.Count; i++)
            {
                var zs = secs[i].Terrains.SelectMany(t => t).Where(p => !double.IsNaN(p.Z)).Select(p => p.Z).ToList();
                if (zs.Count == 0) { datums[i] = double.NaN; continue; }
                datums[i] = Math.Floor(zs.Min()) - 1;
                maxTop = Math.Max(maxTop, (zs.Max() - datums[i]) * k);
            }
            double cellW = titleW + W + 4 * h;
            double cellH = 4 * h + maxTop + 2 * h + nRows * rowH + 4 * h;
            int cols = Math.Max(1, o.Columns);

            for (int i = 0; i < secs.Count; i++)
            {
                var cs = secs[i];
                string pkText = GeomUtil.FormatPk(startPk + cs.Station);

                if (o.DrawPlan)
                {
                    CadUtil.AddLine(tr, ms, lPlan, new Point3d(cs.LeftX, cs.LeftY, 0), new Point3d(cs.RightX, cs.RightY, 0));
                    double ang = Math.Atan2(cs.RightY - cs.LeftY, cs.RightX - cs.LeftX);
                    if (ang > Math.PI / 2 || ang <= -Math.PI / 2) ang += Math.PI;
                    CadUtil.AddText(tr, db, ms, lPlan, style, pkText, new Point3d(cs.LeftX, cs.LeftY, 0), h, ang,
                        TextHorizontalMode.TextCenter, TextVerticalMode.TextBottom);
                }

                if (double.IsNaN(datums[i])) continue;
                int col = i % cols, row = i / cols;
                double top = origin.Y - row * cellH;
                double datumY = top - 4 * h - maxTop - 2 * h;
                double ox = origin.X + col * cellW + titleW; // x del borde izquierdo
                double datum = datums[i];
                double X(double off) => ox + off + o.Left;
                double Y(double z) => datumY + (z - datum) * k;

                for (int s = 0; s < cs.Terrains.Count; s++)
                    DrawProfileLine(tr, ms, s == 0 ? lTer : lTer2, cs.Terrains[s], p => X(p.Dist), p => Y(p.Z));

                if (cs.Marks.Count > 0)
                    DrawMarks(tr, db, ms, CadUtil.CleanSymbolName(P + "-INTERSECCIONES"), style, cs.Marks, cs.Terrains, datumY, X, Y, h,
                        m => o.MarkDetails ? "  " + CadUtil.F(m.Dist, 2) + " m" : "", o.MarkDetails);

                double zAxis = Alignment.ZAt(cs.Terrains[0], 0);
                double yAxisTop = double.IsNaN(zAxis) ? datumY + maxTop : Y(zAxis) + 2 * h;
                CadUtil.AddLine(tr, ms, lEje, new Point3d(X(0), datumY, 0), new Point3d(X(0), yAxisTop, 0));

                // Guitarra (bordes separados de los textos extremos)
                double gxi = ox - 1.2 * h, gx0 = gxi - titleW + 1.2 * h, gx1 = X(o.Right) + 1.2 * h;
                for (int r = 0; r <= nRows; r++) CadUtil.AddLine(tr, ms, lGui, new Point3d(gx0, datumY - r * rowH, 0), new Point3d(gx1, datumY - r * rowH, 0));
                foreach (double x in new[] { gx0, gxi, gx1 }) CadUtil.AddLine(tr, ms, lGui, new Point3d(x, datumY, 0), new Point3d(x, datumY - nRows * rowH, 0));
                for (int s = 0; s < nSurf; s++)
                    CadUtil.AddText(tr, db, ms, lTxt, style, nSurf > 1 ? "COTA " + names[s].ToUpperInvariant() : "COTA TERRENO",
                        new Point3d(gx0 + h, datumY - (s + 0.5) * rowH, 0), h * 0.9, 0, TextHorizontalMode.TextLeft, TextVerticalMode.TextVerticalMid);
                CadUtil.AddText(tr, db, ms, lTxt, style, "DISTANCIA AL EJE", new Point3d(gx0 + h, datumY - (nSurf + 0.5) * rowH, 0), h * 0.9, 0,
                    TextHorizontalMode.TextLeft, TextVerticalMode.TextVerticalMid);

                var offs = new List<double> { -o.Left, 0, o.Right };
                if (o.GuitarInterval > 0)
                {
                    for (double d = o.GuitarInterval; d < o.Left - 1e-9; d += o.GuitarInterval) offs.Add(-d);
                    for (double d = o.GuitarInterval; d < o.Right - 1e-9; d += o.GuitarInterval) offs.Add(d);
                }
                GeomUtil.SortUnique(offs, 1e-6);
                foreach (double off in offs)
                {
                    double x = X(off);
                    for (int s = 0; s < nSurf; s++)
                    {
                        double z = Alignment.ZAt(cs.Terrains[s], off);
                        if (!double.IsNaN(z)) VText(tr, db, ms, lTxt, style, CadUtil.F(z, 2), x, datumY - (s + 0.5) * rowH, h);
                    }
                    VText(tr, db, ms, lTxt, style, CadUtil.F(off, 2), x, datumY - (nSurf + 0.5) * rowH, h);
                }

                CadUtil.AddText(tr, db, ms, lTxt, style, "PC = " + CadUtil.F(datum, 2), new Point3d(gx0, datumY + 0.6 * h, 0), h * 0.9, 0);
                CadUtil.AddText(tr, db, ms, lTxt, style, "PK " + pkText, new Point3d(X(0), top - 1.5 * h, 0), h * 1.4, 0,
                    TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);
            }
        }
    }
}
