using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// La rasante dentro del dibujo (spec 006c): una polilínea 2D sobre el perfil (acuerdos muestreados) con datos extendidos <c>INGEMISUR_TCP</c> de tipo «RASANTE»
    /// (versión, nombre, manejador del terreno del perfil, suma de control de los vértices dibujados, marco del perfil y, por vértice, PK, cota, tipo de acuerdo,
    /// parámetro y tangente; y la rama de salida si es asimétrico), más los rótulos de los vértices (tipo «RASANTE_TXT»).
    /// </summary>
    public static class GradeService
    {
        public const string Kind = "RASANTE";
        public const string TextKind = "RASANTE_TXT";
        public const int MaxVertices = 250;
        const int Version = 1;

        static TypedValue R(double v) { return new TypedValue((int)DxfCode.ExtendedDataReal, v); }
        static TypedValue S(string v) { return new TypedValue((int)DxfCode.ExtendedDataAsciiString, v ?? ""); }
        static TypedValue I(int v) { return new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)v); }
        static double ToD(object o, double def) { try { return o is double ? (double)o : Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { return def; } }

        /// <summary>Dibuja la rasante sobre el perfil y devuelve el identificador de la polilínea.</summary>
        /// <exception cref="InvalidOperationException">Más de <see cref="MaxVertices"/> vértices (límite de los datos extendidos).</exception>
        public static ObjectId Draw(Transaction tr, Database db, GradeLine line, ProfileDrawer.ProfileData prof, string layer, bool labels)
        {
            if (line.Vertices.Count > MaxVertices)
                throw new InvalidOperationException("La rasante tiene " + line.Vertices.Count + " vértices; el máximo que se guarda en el dibujo es " + MaxVertices + ".");
            CadUtil.EnsureRegApp(tr, db);
            string lay = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(layer) ? "PERLONG-RASANTE" : layer);
            CadUtil.EnsureLayer(tr, db, lay, 1);
            var f = prof.Frame;
            List<double> pks, zs;
            GradeQuery.Sample(line, Math.Max(1, prof.TextHeight), out pks, out zs);
            var pts = new List<Point2d>(); var xs = new List<double>(); var ys = new List<double>();
            for (int i = 0; i < pks.Count; i++)
            {
                double x, y; f.ToDrawing(pks[i], zs[i], out x, out y);
                pts.Add(new Point2d(x, y)); xs.Add(x); ys.Add(y);
            }
            var ms = CadUtil.ModelSpace(tr, db);
            var pl = CadUtil.AddPolyline(tr, ms, lay, pts);
            var xd = new List<TypedValue> { I(Version), S(line.Name), S(prof.TerrainId.IsNull ? "" : prof.TerrainId.Handle.ToString()),
                S(GradeChecksum.Compute(xs, ys)), R(f.OriginX), R(f.OriginY), R(f.Datum), R(f.Exaggeration), R(f.Pk0), I(line.Vertices.Count) };
            foreach (var v in line.Vertices)
            {
                xd.Add(R(v.Pk)); xd.Add(R(v.Elevation));
                xd.Add(I((int)v.Curve + (v.HasExit ? 4 : 0)));
                xd.Add(R(v.Parameter)); xd.Add(R(v.Tangent));
                if (v.HasExit) { xd.Add(R(v.ExitParameter)); xd.Add(R(v.ExitTangent)); }
            }
            CadUtil.SetXData(pl, Kind, xd.ToArray());
            if (labels) DrawLabels(tr, db, ms, line, prof, lay, pl.Handle.ToString());
            return pl.ObjectId;
        }

        static void DrawLabels(Transaction tr, Database db, BlockTableRecord ms, GradeLine line, ProfileDrawer.ProfileData prof, string layer, string owner)
        {
            var style = CadUtil.EnsureTextStyle(tr, db, prof.TextStyle);
            double h = prof.TextHeight;
            foreach (var v in line.Vertices)
            {
                double x, y; prof.Frame.ToDrawing(v.Pk, v.Elevation, out x, out y);
                string s = "PK " + GeomUtil.FormatPk(v.Pk) + "  Z " + CadUtil.F(v.Elevation, 3);
                if (v.Curve != GradeCurve.None && v.Parameter != 0)
                    s += (v.Curve == GradeCurve.Circular ? "  R " : "  Kv ") + CadUtil.F(v.Parameter, 0) + "  T " + CadUtil.F(v.Tangent, 2);
                var t = CadUtil.AddText(tr, db, ms, layer, style, s, new Point3d(x + 0.3 * h, y + 1.2 * h, 0), h * 0.8, Math.PI / 2);
                CadUtil.SetXData(t, TextKind, S(owner));
            }
        }

        /// <summary>True si la entidad es la polilínea de una rasante de IM-Terra.</summary>
        public static bool IsGrade(Transaction tr, ObjectId id)
        {
            if (id.IsNull) return false;
            var o = tr.GetObject(id, OpenMode.ForRead);
            return o is Polyline && CadUtil.XKind(o) == Kind;
        }

        /// <summary>Reconstruye la rasante y el marco del perfil de una polilínea de rasante. Si la polilínea se ha deformado respecto de sus datos se avisa
        /// en <paramref name="warning"/> («Inconsistencia entre los vértices») y se usan igualmente los datos guardados.</summary>
        /// <exception cref="InvalidOperationException">La entidad no es una rasante de IM-Terra.</exception>
        public static GradeLine Load(Transaction tr, ObjectId id, out ProfileFrame frame, out string warning)
        {
            warning = null; frame = null;
            var o = tr.GetObject(id, OpenMode.ForRead);
            var pl = o as Polyline;
            var x = pl != null && CadUtil.XKind(o) == Kind ? CadUtil.GetXData(o) : null;
            if (x == null || x.Length < 12) throw new InvalidOperationException("La entidad no es una rasante de IM-Terra.");
            frame = new ProfileFrame { OriginX = ToD(x[6].Value, 0), OriginY = ToD(x[7].Value, 0), Datum = ToD(x[8].Value, 0), Exaggeration = ToD(x[9].Value, 1), Pk0 = ToD(x[10].Value, 0) };
            var g = new GradeLine { Name = x[3].Value as string ?? "" };
            int n = Convert.ToInt32(x[11].Value), p = 12;
            for (int i = 0; i < n; i++)
            {
                if (p + 4 >= x.Length) throw new InvalidOperationException("Los datos de la rasante están incompletos.");
                var v = new GradeVertex(ToD(x[p].Value, 0), ToD(x[p + 1].Value, 0));
                int k = Convert.ToInt32(x[p + 2].Value);
                v.Curve = (GradeCurve)(k & 3); v.HasExit = (k & 4) != 0;
                v.Parameter = ToD(x[p + 3].Value, 0); v.Tangent = ToD(x[p + 4].Value, 0);
                p += 5;
                if (v.HasExit) { v.ExitParameter = ToD(x[p].Value, 0); v.ExitTangent = ToD(x[p + 1].Value, 0); p += 2; }
                v.Sag = GradeCurves.SagFromTangent(v.Tangent, v.Parameter);
                g.Vertices.Add(v);
            }
            var xs = new List<double>(); var ys = new List<double>();
            for (int i = 0; i < pl.NumberOfVertices; i++) { var q = pl.GetPoint2dAt(i); xs.Add(q.X); ys.Add(q.Y); }
            if ((x[5].Value as string) != GradeChecksum.Compute(xs, ys))
                warning = "Inconsistencia entre los vértices: la polilínea de la rasante se ha modificado respecto de sus datos. Se usan los datos guardados (vuelva a dibujarla para recuperar la coincidencia).";
            return g;
        }

        /// <summary>Borra la polilínea de la rasante y sus rótulos.</summary>
        public static void Erase(Transaction tr, Database db, ObjectId id)
        {
            var o = tr.GetObject(id, OpenMode.ForWrite);
            string h = o.Handle.ToString();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var texts = new List<ObjectId>();
            foreach (ObjectId e in ms)
            {
                var t = tr.GetObject(e, OpenMode.ForRead) as DBText;
                if (t == null || CadUtil.XKind(t) != TextKind) continue;
                var xd = CadUtil.GetXData(t);
                if (xd != null && xd.Length > 2 && (xd[2].Value as string) == h) texts.Add(e);
            }
            foreach (var t in texts) tr.GetObject(t, OpenMode.ForWrite).Erase();
            o.Erase();
        }

        /// <summary>Datos del perfil al que pertenece una rasante: el del terreno guardado por su manejador o, si ya no existe, uno reconstruido con el marco de la rasante.</summary>
        public static ProfileDrawer.ProfileData ProfileOf(Transaction tr, Database db, ObjectId gradeId, ProfileFrame frame)
        {
            var x = CadUtil.GetXData(tr.GetObject(gradeId, OpenMode.ForRead));
            string hs = x != null && x.Length > 4 ? x[4].Value as string : null;
            long h;
            ObjectId tid;
            if (!string.IsNullOrEmpty(hs) && long.TryParse(hs, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out h)
                && db.TryGetObjectId(new Handle(h), out tid) && !tid.IsErased)
            {
                var d = ProfileDrawer.ReadProfile(tr, tid);
                if (d != null) return d;
            }
            return new ProfileDrawer.ProfileData { Frame = frame, TextHeight = 2.5, TextStyle = "" };
        }

        /// <summary>Rasantes ya dibujadas sobre el terreno de un perfil.</summary>
        public static List<ObjectId> FindFor(Transaction tr, Database db, ObjectId terrainId)
        {
            var res = new List<ObjectId>();
            string hs = terrainId.Handle.ToString();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            foreach (ObjectId e in ms)
            {
                var o = tr.GetObject(e, OpenMode.ForRead);
                if (!(o is Polyline) || CadUtil.XKind(o) != Kind) continue;
                var x = CadUtil.GetXData(o);
                if (x != null && x.Length > 4 && (x[4].Value as string) == hs) res.Add(e);
            }
            return res;
        }

        /// <summary>Puntos del terreno del perfil (Dist = distancia al origen del perfil, Z = cota) de su primera polilínea.</summary>
        public static List<ProfilePoint> TerrainPoints(Transaction tr, ProfileDrawer.ProfileData prof)
        {
            var list = new List<ProfilePoint>();
            var pl = tr.GetObject(prof.TerrainId, OpenMode.ForRead) as Polyline;
            if (pl == null) return list;
            for (int i = 0; i < pl.NumberOfVertices; i++)
            {
                var q = pl.GetPoint2dAt(i);
                list.Add(new ProfilePoint { Dist = q.X - prof.Frame.OriginX, Z = prof.Frame.Datum + (q.Y - prof.Frame.OriginY) / prof.Frame.Exaggeration });
            }
            return list;
        }

        /// <summary>Terreno del perfil como función PK → cota (NaN fuera del tramo con cota), con la primera polilínea de terreno.</summary>
        public static Func<double, double> GroundOf(Transaction tr, ProfileDrawer.ProfileData prof)
        {
            var pl = tr.GetObject(prof.TerrainId, OpenMode.ForRead) as Polyline;
            if (pl == null) return null;
            var list = new List<ProfilePoint>();
            for (int i = 0; i < pl.NumberOfVertices; i++)
            {
                var q = pl.GetPoint2dAt(i);
                list.Add(new ProfilePoint { Dist = q.X - prof.Frame.OriginX, Z = prof.Frame.Datum + (q.Y - prof.Frame.OriginY) / prof.Frame.Exaggeration });
            }
            double pk0 = prof.Frame.Pk0;
            return pk => Alignment.ZAt(list, pk - pk0);
        }

        /// <summary>Añade a la guitarra del perfil las filas COTA RASANTE, COTA ROJA (si hay terreno) y PENDIENTE (%) en los vértices y puntos de tangencia.</summary>
        public static void AddGuitar(Transaction tr, Database db, GradeLine line, ProfileDrawer.ProfileData prof, GuitarDefinition def = null)
        {
            var ground = GroundOf(tr, prof);
            if (def != null)
            {
                // Guitarra definida (spec 035): las filas que dependen de la rasante, en el orden de la guitarra, bajo las que ya tiene el perfil
                var data = GuitarGrade.FromGrade(line, ground, prof.Frame.Pk0);
                var warn = new List<string>();
                foreach (var e in GuitarGrade.GradeElements(def))
                {
                    var cells = GuitarRows.Compute(e, data, warn);
                    if (cells.Count == 0) continue;
                    ProfileDrawer.AddGuitarRow(tr, db, prof, e.Title, cells.Select(c => prof.Frame.Pk0 + (c.IsSpan ? (c.D + c.D2) / 2 : c.D)).ToList(), cells.Select(c => c.Text).ToList());
                }
                foreach (string w in warn.Distinct()) CadUtil.Msg("Guitarra: " + w);
                return;
            }
            var rows = GradeReport.Rows(line, true, true, 0, ground);
            var pks = rows.Select(r => r.Pk).ToList();
            ProfileDrawer.AddGuitarRow(tr, db, prof, "COTA RASANTE", pks, rows.Select(r => CadUtil.F(r.Elevation, 2)).ToList());
            if (rows.Any(r => !double.IsNaN(r.Red)))
                ProfileDrawer.AddGuitarRow(tr, db, prof, "COTA ROJA", pks, rows.Select(r => double.IsNaN(r.Red) ? "" : (r.Red > 0 ? "+" : "") + CadUtil.F(r.Red, 2)).ToList());
            // pendiente (%) a mitad de cada tramo entre los puntos listados
            var mid = new List<double>(); var txt = new List<string>();
            for (int i = 0; i + 1 < rows.Count; i++)
            {
                if (rows[i + 1].Pk - rows[i].Pk < 1e-6) continue;
                double pm = (rows[i].Pk + rows[i + 1].Pk) / 2;
                mid.Add(pm); txt.Add(CadUtil.F(GradeQuery.SlopeAt(line, pm) * 100, 2) + " %");
            }
            ProfileDrawer.AddGuitarRow(tr, db, prof, "PENDIENTE", mid, txt);
        }
    }
}
