using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.SegmentCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Segmento de vial propio (spec 032a): definir un <c>.ITSEG</c> que agrupa por referencia los ficheros de un vial, informe por PK y verificación.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Segment</c>); aquí se piden los datos y se escribe o muestra el resultado.
    /// Los comandos no modifican el dibujo.
    /// </summary>
    public class SegmentCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static SegmentSettings Cfg { get { return AppSettings.Current.Segmentos; } }

        static string RequireFile(string path, string what)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el " + what + ".");
            return path.Trim();
        }

        /// <summary>Lee un .ITSEG y devuelve su segmento y su carpeta.</summary>
        internal static RoadSegment LoadSegment(string file, out string folder)
        {
            file = Path.GetFullPath(RequireFile(file, "fichero .ITSEG"));
            if (!File.Exists(file)) throw new FileNotFoundException("No existe el segmento: " + file, file);
            folder = Path.GetDirectoryName(file);
            var seg = SegmentText.Read(file);
            if (string.IsNullOrWhiteSpace(seg.Name)) seg.Name = Path.GetFileNameWithoutExtension(file);
            return seg;
        }

        static string Describe(RoadSegment seg)
        {
            var sb = new StringBuilder();
            foreach (var c in seg.Components)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(c.Kind.ToString().ToLowerInvariant());
                if (c.PkEnd > c.PkStart) sb.Append(" ").Append(F(c.PkStart)).Append("-").Append(F(c.PkEnd));
            }
            return sb.ToString();
        }

        static string IssuesText(IList<SegmentIssue> issues, int max = 12)
        {
            if (issues.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var i in issues.Take(max)) sb.Append("\n  · ").Append(i);
            if (issues.Count > max) sb.Append("\n  · … y ").Append(issues.Count - max).Append(" más");
            return sb.ToString();
        }

        static string StateText(SegmentState s)
        {
            return s == SegmentState.NoGenerado ? "No generado (hay errores)" : s == SegmentState.GeneradoConAvisos ? "Generado con avisos" : "Generado sin errores";
        }

        // ------------------------------------------------------------------ Definir

        /// <summary>Crea el .ITSEG (spec 032a, RF-1 a RF-3, RF-11) y devuelve el mensaje de resultado.</summary>
        internal static string RunDefine(SegmentDefineOptions o)
        {
            string file = Path.GetFullPath(RequireFile(o.SegmentFile, "fichero .ITSEG de salida"));
            if (!string.Equals(Path.GetExtension(file), ".itseg", StringComparison.OrdinalIgnoreCase)) file += ".ITSEG";
            if (File.Exists(file) && !o.Overwrite) throw new IOException("El segmento ya existe y no se ha pedido sobrescribirlo: " + file);
            string folder = Path.GetDirectoryName(file);
            string name = Path.GetFileNameWithoutExtension(file);
            Directory.CreateDirectory(folder);

            var files = new Dictionary<SegmentComponentKind, string>();
            if (o.Automatic)
            {
                var auto = SegmentAuto.Build(folder, name);
                foreach (var c in auto.Components) files[c.Kind] = SegmentFiles.FullPath(folder, c);
            }
            Action<SegmentComponentKind, string> set = (k, p) => { if (!string.IsNullOrWhiteSpace(p)) files[k] = p.Trim(); };
            set(SegmentComponentKind.Eje, o.AxisFile); set(SegmentComponentKind.Longitudinal, o.ProfileFile); set(SegmentComponentKind.Transversales, o.CrossFile);
            set(SegmentComponentKind.Rasante, o.GradeFile); set(SegmentComponentKind.Peraltes, o.PeralFile); set(SegmentComponentKind.Sobreanchos, o.WideningFile);
            set(SegmentComponentKind.Seccion, o.SectionFile);

            var seg = SegmentFiles.FromFiles(name, folder, files);
            string why;
            if (!seg.IsValid(out why)) throw new InvalidOperationException(why + " Indique el fichero o use Automático con ficheros que se llamen «" + name + "».");
            SegmentText.Write(file, seg);
            var issues = new List<SegmentIssue>();
            var state = SegmentVerify.Check(seg, folder, issues);
            return "Segmento «" + name + "» guardado en " + file + ": " + Describe(seg) + ".\nEstado: " + StateText(state) + "." + IssuesText(issues);
        }

        [CommandMethod("ITCP", "ITSEGDEFINIR", CommandFlags.Modal)]
        public void DefineCmd()
        {
            try
            {
                var o = Cfg.Define;
                if (!OptionsForm.Edit("Definir segmento", ref o, "Reúne el eje, la longitudinal, las transversales, la rasante, los peraltes, los sobreanchos y la sección tipo de un vial en un fichero .ITSEG de IM-Terra (con rutas relativas, para poder moverlo). No lee ni escribe el .SEG de el programa de referencia.")) return;
                Cfg.Define = o;
                CadUtil.Msg(RunDefine(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Informe

        /// <summary>Genera el informe del segmento; si hay fichero de salida lo escribe. Devuelve el mensaje y deja la tabla en <paramref name="table"/>.</summary>
        internal static string RunReport(SegmentReportCadOptions o, out ListingTable table)
        {
            string folder;
            var seg = LoadSegment(o.SegmentFile, out folder);
            var eje = seg.Find(SegmentComponentKind.Eje);
            if (eje == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            double p1 = o.PkEnd > 0 ? o.PkEnd : eje.PkEnd;
            table = SegmentReport.Build(seg, folder, new SegmentReportOptions { PkStart = o.PkStart, PkEnd = p1, Interval = o.Interval, Singular = o.Singular });
            string saved = "";
            if (!string.IsNullOrWhiteSpace(o.OutputFile))
            {
                string path = o.OutputFile.Trim();
                if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) ListingCsv.Write(path, table, FieldSeparator.PuntoYComa, false, true);
                else ListingText.Write(path, table, false);
                saved = " Escrito en " + path + ".";
            }
            return "Informe del segmento «" + seg.Name + "»: " + table.Rows.Count + " filas entre PK " + F(o.PkStart) + " y " + F(p1) + "." + saved;
        }

        [CommandMethod("ITCP", "ITSEGINFORME", CommandFlags.Modal)]
        public void ReportCmd()
        {
            try
            {
                var o = Cfg.Report;
                if (!OptionsForm.Edit("Informe del segmento", ref o, "Posición, azimut, radio, cota y pendiente de la rasante, peralte y sobreancho de cada PK de un rango: por intervalo y/o en los puntos singulares.")) return;
                Cfg.Report = o;
                ListingTable table;
                string msg = RunReport(o, out table);
                var lines = ListingText.Render(table, false).Replace("\r\n", "\n").Split('\n');
                CadUtil.Msg(msg + "\n" + string.Join("\n", lines.Take(14)) + (lines.Length > 14 ? "\n… (use un fichero de salida para ver todo el informe)" : ""));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Verificar

        /// <summary>Verifica el segmento y devuelve el estado y el texto de resultado.</summary>
        internal static string RunVerify(SegmentVerifyCadOptions o, out SegmentState state)
        {
            string folder;
            var seg = LoadSegment(o.SegmentFile, out folder);
            var issues = new List<SegmentIssue>();
            state = SegmentVerify.Check(seg, folder, issues);
            return "Segmento «" + seg.Name + "»: " + StateText(state) + " (" + issues.Count(i => i.IsError) + " errores, " + issues.Count(i => !i.IsError) + " avisos)." + IssuesText(issues);
        }

        [CommandMethod("ITCP", "ITSEGVERIFICAR", CommandFlags.Modal)]
        public void VerifyCmd()
        {
            try
            {
                var o = Cfg.Verify;
                if (!OptionsForm.Edit("Verificar segmento", ref o, "Comprueba que los componentes del segmento existen, se leen y no son más nuevos que el segmento, y que cubren el eje.")) return;
                Cfg.Verify = o;
                SegmentState st;
                CadUtil.Msg(RunVerify(o, out st));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Extraer

        /// <summary>Extrae el tramo y escribe el .ITSEG nuevo y sus componentes (spec 032a, RF-6, D-3).</summary>
        internal static string RunExtract(SegmentExtractCadOptions o)
        {
            string folder;
            var seg = LoadSegment(o.SegmentFile, out folder);
            string outFolder = string.IsNullOrWhiteSpace(o.OutputFolder) ? folder : Path.GetFullPath(o.OutputFolder.Trim());
            var res = SegmentExtract.Extract(seg, folder, o.PkStart, o.PkEnd, outFolder, (o.NewName ?? "").Trim());
            var issues = new List<SegmentIssue>();
            var state = SegmentVerify.Check(res, outFolder, issues);
            return "Tramo PK " + F(o.PkStart) + " a " + F(o.PkEnd) + " extraído en " + Path.Combine(outFolder, res.Name + ".ITSEG") + ": " + Describe(res) + ".\nEstado: " + StateText(state) + "." + IssuesText(issues);
        }

        [CommandMethod("ITCP", "ITSEGEXTRAER", CommandFlags.Modal)]
        public void ExtractCmd()
        {
            try
            {
                var o = Cfg.Extract;
                if (!OptionsForm.Edit("Extraer tramo de un segmento", ref o, "Recorta el eje, la longitudinal, las transversales, la rasante, los peraltes y los sobreanchos entre dos PK y los guarda como un segmento nuevo con rutas relativas. Conserva el PK original; si el límite cae dentro de un acuerdo vertical se recalcula con la cota exacta.")) return;
                Cfg.Extract = o;
                CadUtil.Msg(RunExtract(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Segmento → polilínea 3D

        /// <summary>Dibuja una polilínea 3D con los vértices dados en una sola transacción (un solo deshacer); devuelve su identificador.</summary>
        internal static Autodesk.AutoCAD.DatabaseServices.ObjectId DrawPolyline(Autodesk.AutoCAD.DatabaseServices.Database db, IList<double[]> v, string layer)
        {
            using (CadUtil.Doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, layer, 4);
                var pts = new Autodesk.AutoCAD.Geometry.Point3dCollection(v.Select(p => new Autodesk.AutoCAD.Geometry.Point3d(p[0], p[1], p[2])).ToArray());
                var pl = new Autodesk.AutoCAD.DatabaseServices.Polyline3d(Autodesk.AutoCAD.DatabaseServices.Poly3dType.SimplePoly, pts, false) { Layer = layer };
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db), pl);
                tr.Commit();
                return id;
            }
        }

        [CommandMethod("ITCP", "ITSEGAPOLILINEA", CommandFlags.Modal)]
        public void ToPolylineCmd()
        {
            try
            {
                var o = Cfg.ToPolyline;
                if (!OptionsForm.Edit("Segmento a polilínea 3D", ref o, "Dibuja el eje del segmento como una polilínea 3D con la cota de la rasante: vértices en los extremos de cada elemento, en la rasante y cada intervalo dentro de curvas y acuerdos.")) return;
                Cfg.ToPolyline = o;
                string folder;
                var seg = LoadSegment(o.SegmentFile, out folder);
                var v = SegmentPolyline.ToVertices(seg, folder, o.Interval);
                var db = CadUtil.Doc.Database;
                string layer = string.IsNullOrWhiteSpace(o.Layer) ? "ITSEG-POLI3D" : o.Layer.Trim();
                DrawPolyline(db, v, layer);
                CadUtil.Msg("Polilínea 3D del segmento «" + seg.Name + "»: " + v.Count + " vértices, de la cota " + F(v[0][2]) + " a " + F(v[v.Count - 1][2]) + ".");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Polilínea 3D → segmento

        /// <summary>Escribe el segmento (.ITSEG) de unos componentes ya escritos junto a él; devuelve el mensaje.</summary>
        static string SaveSegment(string file, bool overwrite, Func<string, string, RoadSegment> build)
        {
            file = Path.GetFullPath(RequireFile(file, "fichero .ITSEG de salida"));
            if (!string.Equals(Path.GetExtension(file), ".itseg", StringComparison.OrdinalIgnoreCase)) file += ".ITSEG";
            if (File.Exists(file) && !overwrite) throw new IOException("El segmento ya existe y no se ha pedido sobrescribirlo: " + file);
            string folder = Path.GetDirectoryName(file), name = Path.GetFileNameWithoutExtension(file);
            var seg = build(name, folder);
            SegmentText.Write(file, seg);
            var issues = new List<SegmentIssue>();
            var state = SegmentVerify.Check(seg, folder, issues);
            return "Segmento «" + name + "» guardado en " + file + ": " + Describe(seg) + ".\nEstado: " + StateText(state) + "." + IssuesText(issues);
        }

        [CommandMethod("ITCP", "ITSEGDEPOLILINEA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void FromPolylineCmd()
        {
            try
            {
                var o = Cfg.FromPolyline;
                if (!OptionsForm.Edit("Polilínea 3D a segmento", ref o, "Crea un segmento con el eje de una polilínea 3D (tramos rectos) y una longitudinal con la cota Z de cada vértice.")) return;
                Cfg.FromPolyline = o;
                var ids = Prompts.Select("Seleccione la polilínea 3D: ", "POLYLINE,LWPOLYLINE");
                if (ids == null || ids.Length == 0) return;
                List<XYZ> pts;
                var db = CadUtil.Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var c = tr.GetObject(ids[0], Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) as Autodesk.AutoCAD.DatabaseServices.Curve;
                    if (c == null) throw new InvalidOperationException("Seleccione una polilínea.");
                    pts = CadUtil.CurveVertices(c, o.ArcStep);
                    tr.Commit();
                }
                var verts = pts.Select(p => new[] { p.X, p.Y, p.Z }).ToList();
                CadUtil.Msg(SaveSegment(o.SegmentFile, o.Overwrite, (name, folder) => SegmentPolyline.FromVertices(verts, name, folder, o.StartPk)));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Perfiles y revisión

        [CommandMethod("ITCP", "ITSEGPERFILES", CommandFlags.Modal)]
        public void ProfilesCmd()
        {
            try
            {
                var o = Cfg.Profiles;
                if (!OptionsForm.Edit("Perfiles del segmento", ref o, "Dibuja la longitudinal del segmento (terreno y rasante) y sus perfiles transversales con el dibujante de los comandos de perfiles. Los datos vienen de los ficheros del segmento; no hace falta superficie.")) return;
                Cfg.Profiles = o;
                if (!o.Longitudinal && !o.Sections) { CadUtil.Msg("Marque al menos un perfil."); return; }
                LoadSegment(o.SegmentFile, out _);
                if (!Prompts.Point("Punto de inserción (esquina superior izquierda del cuadro de perfiles): ", out var org)) return;
                CadUtil.Msg(RunProfiles(CadUtil.Doc, o, org));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Dibuja la longitudinal (con el vínculo del perfil de la 064b y la ruta del segmento, spec 064d D-24) y los transversales del segmento
        /// en <paramref name="org"/>. Devuelve el mensaje.</summary>
        internal static string RunProfiles(Autodesk.AutoCAD.ApplicationServices.Document doc, SegmentProfilesOptions o, Autodesk.AutoCAD.Geometry.Point3d org)
        {
            {
                string folder;
                var seg = LoadSegment(o.SegmentFile, out folder);
                var d = SegmentFiles.Load(seg, folder);
                if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
                double p0 = Math.Max(o.PkStart, d.Axis.StartPk), p1 = o.PkEnd > 0 ? Math.Min(o.PkEnd, d.Axis.EndPk) : d.Axis.EndPk;
                if (!(p1 > p0)) throw new ArgumentException("El rango de PK no es válido.");
                var db = doc.Database;
                string msg = "";
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    if (o.Longitudinal)
                    {
                        if (d.Lon == null) throw new InvalidOperationException("El segmento no tiene longitudinal.");
                        // Solo el rango pedido: se recorta el eje a [p0, p1]
                        var trimmed = AxisEdit.Trim(d.Axis, p0, p1);
                        var verts = new List<XYZ>();
                        for (double pk = p0; pk < p1; pk += 1) { var pt = AxisQuery.PointAt(trimmed, pk); verts.Add(new XYZ(pt.X, pt.Y, 0)); }
                        var pe = AxisQuery.PointAt(trimmed, p1); verts.Add(new XYZ(pe.X, pe.Y, 0));
                        var al = new Alignment(verts);
                        var ter = SegmentExtract.CutLon(d.Lon.Points, p0, p1).Select(p => new ProfilePoint { Dist = p.Pk - p0, Z = p.Elevation }).ToList();
                        var profs = new List<List<ProfilePoint>> { ter };
                        var names = new List<string> { "Terreno" };
                        if (d.Grade != null)
                        {
                            var gr = new List<ProfilePoint>();
                            for (double pk = p0; pk < p1; pk += 1) gr.Add(new ProfilePoint { Dist = pk - p0, Z = GradeQuery.ElevationAt(d.Grade, pk) });
                            gr.Add(new ProfilePoint { Dist = p1 - p0, Z = GradeQuery.ElevationAt(d.Grade, p1) });
                            profs.Add(gr.Where(p => !double.IsNaN(p.Z)).ToList()); names.Add("Rasante");
                        }
                        var lo = new LongProfileOptions { StartPk = p0 };
                        var lay = ProfileDrawer.ComputeLayout(profs, lo);
                        if (lay.Valid)
                        {
                            ProfileLink link;
                            string key = LonDrawnCommands.DrawLinked(tr, db, seg.Name, al, names, profs, lo, org, lay, null, "", "", "", out link);
                            link.SegmentPath = Path.GetFullPath(o.SegmentFile);
                            ProfileLinkService.Update(tr, db, key, link);
                            msg += "Longitudinal dibujada (PK " + F(p0) + " a " + F(p1) + "). ";
                        }
                        else msg += "La longitudinal no tiene cotas válidas. ";
                    }
                    if (o.Sections)
                    {
                        if (d.Tra == null) throw new InvalidOperationException("El segmento no tiene transversales.");
                        var secs = new List<CrossSection>(); var snames = new List<string>();
                        double maxOff = 1;
                        int k = 0;
                        foreach (var p in d.Tra.Profiles)
                        {
                            if (p.Pk < p0 - 1e-6 || p.Pk > p1 + 1e-6 || (k++ % o.Every) != 0) continue;
                            var a = AxisQuery.PointAt(d.Axis, p.Pk);
                            double az = a.Azimuth * Math.PI / 200;
                            double dx = Math.Sin(az), dy = Math.Cos(az);
                            var cs = new CrossSection { Station = p.Pk - p0, X = a.X, Y = a.Y, DirX = dx, DirY = dy };
                            var pts = new List<ProfilePoint>();
                            foreach (var tp in p.Points) { pts.Add(new ProfilePoint { Dist = tp.Offset, X = a.X - dy * tp.Offset, Y = a.Y + dx * tp.Offset, Z = tp.Elevation }); maxOff = Math.Max(maxOff, Math.Abs(tp.Offset)); }
                            pts.Sort((u, v) => u.Dist.CompareTo(v.Dist));
                            cs.Terrains.Add(pts);
                            secs.Add(cs); snames.Add("Terreno");
                        }
                        foreach (var cs in secs)
                        {
                            cs.LeftX = cs.X + cs.DirY * maxOff; cs.LeftY = cs.Y - cs.DirX * maxOff;
                            cs.RightX = cs.X - cs.DirY * maxOff; cs.RightY = cs.Y + cs.DirX * maxOff;
                        }
                        if (secs.Count == 0) msg += "No hay transversales en ese rango. ";
                        else
                        {
                            var co = new CrossOptions { StartPk = p0, Left = Math.Ceiling(maxOff), Right = Math.Ceiling(maxOff) };
                            ProfileDrawer.DrawSections(tr, db, secs, new List<string> { "Terreno" }, co, new Autodesk.AutoCAD.Geometry.Point3d(org.X, org.Y - 120, org.Z), p0);
                            msg += secs.Count + " transversales dibujados.";
                        }
                    }
                    tr.Commit();
                }
                return msg.Trim();
            }
        }

        /// <summary>Resumen de un PK del segmento: eje, rasante, peralte, sobreancho y transversal más próximo.</summary>
        internal static string RunReview(SegmentReviewOptions o)
        {
            string folder;
            var seg = LoadSegment(o.SegmentFile, out folder);
            var eje = seg.Find(SegmentComponentKind.Eje);
            if (eje == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            if (o.Pk < eje.PkStart - 1e-6 || o.Pk > eje.PkEnd + 1e-6) throw new ArgumentException("El PK " + F(o.Pk) + " está fuera del eje (" + F(eje.PkStart) + " a " + F(eje.PkEnd) + ").");
            var t = SegmentReport.Build(seg, folder, new SegmentReportOptions { PkStart = o.Pk, PkEnd = o.Pk + 0.001, Interval = 1000000, Singular = false });
            var r = t.Rows[0];
            Func<int, string> c = i => ListingTable.Cell(r[i], 3, false);
            var sb = new StringBuilder();
            sb.Append("PK ").Append(F(o.Pk)).Append(" del segmento «").Append(seg.Name).Append("»:\n  Eje: X ").Append(c(1)).Append(", Y ").Append(c(2)).Append(", azimut ").Append(c(3)).Append(" gon, radio ").Append(c(4));
            sb.Append("\n  Rasante: cota ").Append(c(5)).Append(", pendiente ").Append(c(6)).Append(" %");
            sb.Append("\n  Peralte: izquierdo ").Append(c(7)).Append(" %, derecho ").Append(c(8)).Append(" %; sobreancho: izquierdo ").Append(c(9)).Append(" m, derecho ").Append(c(10)).Append(" m");
            var tra = SegmentFiles.Load(seg, folder).Tra;
            if (tra != null && tra.Profiles.Count > 0)
            {
                var best = tra.Profiles.OrderBy(p => Math.Abs(p.Pk - o.Pk)).First();
                double lo = best.Points.Count > 0 ? best.Points.Min(p => p.Offset) : 0, hi = best.Points.Count > 0 ? best.Points.Max(p => p.Offset) : 0;
                sb.Append("\n  Transversal más próximo: PK ").Append(F(best.Pk)).Append(", ").Append(best.Points.Count).Append(" puntos de ").Append(F(lo)).Append(" a ").Append(F(hi)).Append(" m");
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITSEGREVISAR", CommandFlags.Modal)]
        public void ReviewCmd()
        {
            try
            {
                var o = Cfg.Review;
                if (!OptionsForm.Edit("Revisar segmento en un PK", ref o, "Muestra, para un PK, la posición del eje, la cota y la pendiente de la rasante, el peralte, el sobreancho y el transversal más próximo.")) return;
                Cfg.Review = o;
                CadUtil.Msg(RunReview(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Eje y puntos → segmento

        [CommandMethod("ITCP", "ITSEGDEPUNTOS", CommandFlags.Modal)]
        public void FromPointsCmd()
        {
            try
            {
                var o = Cfg.FromPoints;
                if (!OptionsForm.Edit("Segmento desde eje y puntos", ref o, "Crea un segmento con un eje y una rasante: cada vértice de la rasante es la proyección sobre el eje de un punto de la franja, con la cota del punto.")) return;
                Cfg.FromPoints = o;
                var ax = Prompts.Select("Designe el eje: ", "LWPOLYLINE,POLYLINE");
                if (ax == null || ax.Length == 0) return;
                var pids = Prompts.Select("Seleccione los puntos (entidades POINT): ", "POINT");
                if (pids == null || pids.Length == 0) return;
                var db = CadUtil.Doc.Database;
                PlanAxis axis; var pts = new List<double[]>();
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    string w;
                    axis = AxisService.Load(tr, ax[0], out w);
                    foreach (var id in pids)
                    {
                        var p = tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) as Autodesk.AutoCAD.DatabaseServices.DBPoint;
                        if (p != null) pts.Add(new[] { p.Position.X, p.Position.Y, p.Position.Z });
                    }
                    tr.Commit();
                }
                int used = 0;
                var grade = SegmentFromPoints.Grade(axis, pts, o.HalfWidth, o.MinSpacing, out used);
                string msg = SaveSegment(o.SegmentFile, o.Overwrite, (name, folder) => SegmentFromPoints.Write(axis, grade, name, folder));
                CadUtil.Msg(used + " de " + pts.Count + " puntos dentro de la franja; " + grade.Vertices.Count + " vértices de rasante.\n" + msg);
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
