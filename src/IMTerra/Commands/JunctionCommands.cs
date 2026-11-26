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

[assembly: CommandClass(typeof(IMTerra.Commands.JunctionCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Intersecciones de viales en bocina (spec 032d): crear el eje de la bocina entre un vial principal y uno secundario y su rasante. Cada abanico es un segmento propio
    /// (<c>&lt;principal&gt;-&lt;secundario&gt;-Final-&lt;lado&gt;</c>) que los pasos siguientes van completando. El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Junction</c>).
    /// </summary>
    public class JunctionCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static JunctionSettings Cfg { get { return AppSettings.Current.Enlaces; } }

        /// <summary>Vial (eje y rasante) de un segmento .ITSEG; el eje es obligatorio y la rasante se exige solo cuando <paramref name="needGrade"/>.</summary>
        internal static JunctionRoad LoadRoad(string segmentFile, string what, bool needGrade, out string fullPath)
        {
            string folder;
            var seg = SegmentCommands.LoadSegment(segmentFile, out folder);
            fullPath = Path.GetFullPath(segmentFile.Trim());
            var d = SegmentFiles.Load(seg, folder);
            if (d.Axis == null) throw new InvalidOperationException("El vial " + what + " «" + seg.Name + "» no tiene eje.");
            if (needGrade && d.Grade == null) throw new InvalidOperationException("El vial " + what + " «" + seg.Name + "» no tiene rasante.");
            return new JunctionRoad { Name = seg.Name, Axis = d.Axis, Grade = d.Grade };
        }

        // ------------------------------------------------------------------ Crear enlace

        /// <summary>Calcula el eje de la bocina, crea su segmento y guarda los datos de la intersección; devuelve el resumen.</summary>
        internal static string RunCreate(JunctionCreateOptions o, out JunctionGeometry geo, out string segmentPath)
        {
            string mainPath, secPath;
            var main = LoadRoad(o.MainSegment, "principal", false, out mainPath);
            var sec = LoadRoad(o.SecondarySegment, "secundario", false, out secPath);
            var jo = new JunctionOptions { Radius = o.Radius, A1 = o.A1, A2 = o.A2 };
            if (o.Type == TipoEnlace.ClotoideCurvaClotoide) jo.Type = JunctionType.ClothoidCurveClothoid;
            else if (o.Type == TipoEnlace.Designar)
            {
                if (string.IsNullOrWhiteSpace(o.DesignatedAxis)) throw new FormatException("Indique el eje (.EJE) que se designa como bocina.");
                jo.Type = JunctionType.Designated;
                jo.Designated = AxisEje.Read(Path.GetFullPath(o.DesignatedAxis.Trim()));
            }
            else jo.Type = JunctionType.LineCurveLine;
            var hm = new JunctionHook(o.MainPk, o.MainOffset); var hs = new JunctionHook(o.SecondaryPk, o.SecondaryOffset);
            geo = JunctionAxis.Build(main, hm, sec, hs, jo);
            bool left = o.Side == LadoEnlace.Izquierda;
            string name = JunctionSegment.SegmentName(main.Name, sec.Name, left);
            string baseFolder = string.IsNullOrWhiteSpace(o.OutputFolder) ? Path.GetDirectoryName(mainPath) : Path.GetFullPath(o.OutputFolder.Trim());
            segmentPath = JunctionSegment.Create(baseFolder, name, geo.Axis, o.Overwrite);
            string folder = Path.GetDirectoryName(segmentPath);
            new JunctionFile
            {
                MainSegment = SegmentFiles.Relative(folder, mainPath), SecondarySegment = SegmentFiles.Relative(folder, secPath),
                MainPk = o.MainPk, MainOffset = o.MainOffset, SecondaryPk = o.SecondaryPk, SecondaryOffset = o.SecondaryOffset, LeftSide = left,
                Type = jo.Type, Radius = o.Radius, A1 = o.A1, A2 = o.A2
            }.Write(segmentPath);
            return "Vial de la intersección creado: " + name + " (" + segmentPath + ").\n  Eje: " + geo.Axis.Elements.Count + " elementos, " + F(geo.Axis.Length) + " m; giro " + F(Math.Abs(geo.DeltaGon)) + " gon a " + (geo.DeltaGon >= 0 ? "derechas" : "izquierdas") + "; PI en (" + F(geo.Xi) + "; " + F(geo.Yi) + ").";
        }

        [CommandMethod("ITCP", "ITENLACECREAR", CommandFlags.Modal)]
        public void CreateCmd()
        {
            try
            {
                var o = Cfg.Create;
                if (!OptionsForm.Edit("Crear enlace de una intersección", ref o, "Crea el eje de la bocina entre un vial principal y uno secundario: empieza tangente al principal en el P.K. de tangencia (con su enganche) y acaba tangente al secundario. Recta–Curva–Recta o Clotoide–Curva–Clotoide (o un eje ya definido); el segmento se llama <principal>-<secundario>-Final-<lado> y los pasos siguientes (rasante, transversales, sección) lo van completando. Se ejecuta una vez por cada abanico.")) return;
                Cfg.Create = o;
                JunctionGeometry geo; string seg;
                string msg = RunCreate(o, out geo, out seg);
                if (o.DrawAlignment)
                {
                    var verts = new List<double[]>();
                    for (double s = geo.Axis.StartPk; s < geo.Axis.EndPk + 1e-9; s += 1.0) { var p = AxisQuery.PointAt(geo.Axis, Math.Min(s, geo.Axis.EndPk)); verts.Add(new[] { p.X, p.Y, 0.0 }); }
                    var e = AxisQuery.PointAt(geo.Axis, geo.Axis.EndPk);
                    if (Math.Abs(verts[verts.Count - 1][0] - e.X) > 1e-6 || Math.Abs(verts[verts.Count - 1][1] - e.Y) > 1e-6) verts.Add(new[] { e.X, e.Y, 0.0 });
                    SegmentCommands.DrawPolyline(CadUtil.Doc.Database, verts, "ITENLACE-EJE");
                    msg += "\n  Alineación dibujada en la capa ITENLACE-EJE.";
                }
                CadUtil.Msg(msg);
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Rasante del enlace

        /// <summary>Crea la rasante por defecto de la bocina y la incorpora al segmento; devuelve el resumen.</summary>
        internal static string RunGrade(JunctionGradeOptions o, out GradeLine grade)
        {
            if (string.IsNullOrWhiteSpace(o.SegmentFile)) throw new FormatException("Indique el segmento de la bocina.");
            string segPath = Path.GetFullPath(o.SegmentFile.Trim());
            string folder;
            var seg = SegmentCommands.LoadSegment(segPath, out folder);
            var data = SegmentFiles.Load(seg, folder);
            if (data.Axis == null) throw new InvalidOperationException("El segmento de la bocina no tiene eje (créelo con ITENLACECREAR).");
            var jf = JunctionFile.Read(segPath);
            string mp, sp;
            var main = LoadRoad(Path.Combine(folder, jf.MainSegment.Replace('/', Path.DirectorySeparatorChar)), "principal", true, out mp);
            var sec = LoadRoad(Path.Combine(folder, jf.SecondarySegment.Replace('/', Path.DirectorySeparatorChar)), "secundario", true, out sp);
            var geo = new JunctionGeometry { Axis = data.Axis };
            grade = JunctionGrade.Build(geo, main, new JunctionHook(jf.MainPk, jf.MainOffset), sec, new JunctionHook(jf.SecondaryPk, jf.SecondaryOffset));
            JunctionGrade.Save(grade, segPath, true);
            return "Rasante " + seg.Name + " incorporada al segmento: " + grade.Vertices.Count + " vértices de la cota " + F(grade.Vertices[0].Elevation) + " a la " + F(grade.Vertices[grade.Vertices.Count - 1].Elevation) + " (edite los vértices y el acuerdo vertical con los comandos de rasantes).";
        }

        // ------------------------------------------------------------------ Transversales del enlace (032d2)

        /// <summary>Datos de un segmento de bocina ya creado: ruta completa, segmento y componentes cargados.</summary>
        static SegmentData LoadBocina(string segmentFile, out string fullPath, out RoadSegment seg)
        {
            if (string.IsNullOrWhiteSpace(segmentFile)) throw new FormatException("Indique el segmento de la bocina.");
            fullPath = Path.GetFullPath(segmentFile.Trim());
            string folder;
            seg = SegmentCommands.LoadSegment(fullPath, out folder);
            var d = SegmentFiles.Load(seg, folder);
            if (d.Axis == null) throw new InvalidOperationException("El segmento de la bocina no tiene eje (créelo con ITENLACECREAR).");
            return d;
        }

        /// <summary>Vértices (x, y, z) de una curva del dibujo.</summary>
        static List<double[]> VerticesOf(Autodesk.AutoCAD.DatabaseServices.ObjectId id)
        {
            using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                var c = tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) as Autodesk.AutoCAD.DatabaseServices.Curve;
                if (c == null) throw new InvalidOperationException("Designe polilíneas o líneas.");
                var v = CadUtil.CurveVertices(c, 0.5).Select(p => new[] { p.X, p.Y, p.Z }).ToList();
                tr.Commit();
                return v;
            }
        }

        /// <summary>Transversales del enlace de una bocina sobre una superficie, recortados por las fronteras; los incorpora al segmento y devuelve el resumen.</summary>
        internal static string RunTrans(JunctionTransCadOptions o, IList<IList<double[]>> boundaries, out TraDocument doc)
        {
            string path; RoadSegment seg;
            var d = LoadBocina(o.SegmentFile, out path, out seg);
            var surface = CrossCommands.LoadSurfaceOrCurrent(o.SurfaceFile);
            var to = new JunctionTransOptions { Left = o.Left, Right = o.Right, Interval = o.Interval, CurveInterval = o.Interval, Ends = (CrossEnds)(int)o.Ends };
            doc = JunctionTransversals.Generate(d.Axis, surface, to, o.UseBoundaries ? boundaries : null);
            string eje = Path.ChangeExtension(path, ".EJE");
            JunctionTransversals.Save(doc, path, eje, string.IsNullOrWhiteSpace(o.SurfaceFile) ? null : Path.GetFullPath(o.SurfaceFile.Trim()));
            int vertices = doc.Profiles.Sum(p => p.Points.Count);
            return "Transversales de la bocina «" + seg.Name + "»: " + doc.Profiles.Count + " perfiles (" + vertices + " vértices) incorporados al segmento" + (o.UseBoundaries && boundaries != null && boundaries.Count > 0 ? ", recortados por " + boundaries.Count + " líneas de frontera" : "") + ".";
        }

        [CommandMethod("ITCP", "ITENLACETRANS", CommandFlags.Modal)]
        public void TransCmd()
        {
            try
            {
                var o = Cfg.Trans;
                if (!OptionsForm.Edit("Transversales del enlace", ref o, "Corta la superficie con perfiles normales al eje de la bocina, de la longitud dada a cada lado y recortados por las líneas de frontera que se designen (delimitan la zona de actuación), y los incorpora al segmento. Use un intervalo pequeño para la máxima resolución.")) return;
                Cfg.Trans = o;
                IList<IList<double[]>> boundaries = null;
                if (o.UseBoundaries)
                {
                    var ids = Prompts.Select("Designe las líneas de frontera para los transversales: ", "LWPOLYLINE,POLYLINE,LINE", true);
                    if (ids != null && ids.Length > 0) boundaries = ids.Select(i => (IList<double[]>)VerticesOf(i)).ToList();
                }
                TraDocument doc;
                CadUtil.Msg(RunTrans(o, boundaries, out doc));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Sección y peralte del enlace

        /// <summary>Define la sección de la bocina y, con una polilínea 3D de referencia, su peralte; los incorpora al segmento y devuelve el resumen.</summary>
        internal static string RunSection(JunctionSectionCadOptions o, IList<double[]> reference)
        {
            string path; RoadSegment seg;
            var d = LoadBocina(o.SegmentFile, out path, out seg);
            if (d.Grade == null) throw new InvalidOperationException(JunctionSection.NoGrade + " (use ITENLACERASANTE).");
            var jf = JunctionFile.Read(path);
            var sec = JunctionSection.Default(jf.LeftSide, o.LaneWidth, o.ShoulderWidth);
            PerDocument per = null;
            if (o.UseReference)
            {
                if (reference == null) throw new FormatException("Designe la polilínea 3D de referencia del vial principal.");
                per = JunctionSection.Superelevation(d.Axis, d.Grade, reference, 1, o.Reach);
            }
            JunctionSection.Save(path, sec, per);
            string side = jf.LeftSide ? "izquierda" : "derecha";
            return "Sección de la bocina «" + seg.Name + "» incorporada al segmento: carril de " + F(o.LaneWidth) + " m y arcén exterior de " + F(o.ShoulderWidth) + " m, taludes solo a la " + side + (per == null ? "; sin peralte (solo bombeo)." : "; peralte de " + F(per.Rows.Min(r => r.Right)) + " % a " + F(per.Rows.Max(r => r.Right)) + " % (" + per.Rows.Count + " filas).");
        }

        [CommandMethod("ITCP", "ITENLACESECCION", CommandFlags.Modal)]
        public void SectionCmd()
        {
            try
            {
                var o = Cfg.Section;
                if (!OptionsForm.Edit("Sección del enlace", ref o, "Define la sección de la bocina (un carril peraltable en el lado interior y un arcén exterior, sin firme y con taludes de desmonte y terraplén solo en el lado exterior) y calcula su peralte a partir de la polilínea 3D de referencia del vial principal. Se incorpora al segmento.")) return;
                Cfg.Section = o;
                IList<double[]> reference = null;
                if (o.UseReference)
                {
                    var ids = Prompts.Select("Seleccione la polilínea 3D de referencia en el vial principal: ", "POLYLINE,LWPOLYLINE");
                    if (ids == null || ids.Length == 0) return;
                    reference = VerticesOf(ids[0]);
                }
                CadUtil.Msg(RunSection(o, reference));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Dibujar enlace (terreno modificado)

        /// <summary>Terreno modificado de la bocina (y de otra del mismo cruce): escribe el <c>.TRA</c> del modificado y devuelve las secciones y el resumen.</summary>
        internal static string RunDraw(JunctionDrawCadOptions o, out List<KeyValuePair<PlanAxis, List<ProjectSection>>> drawings)
        {
            drawings = new List<KeyValuePair<PlanAxis, List<ProjectSection>>>();
            var surface = CrossCommands.LoadSurfaceOrCurrent(o.SurfaceFile);
            string p1; RoadSegment s1;
            var d1 = LoadBocina(o.SegmentFile, out p1, out s1);
            var r1 = JunctionTerrain.Modify(d1, surface, o.Interval);
            string tra1 = JunctionTerrain.SaveModified(r1, p1, Path.ChangeExtension(p1, ".EJE"), string.IsNullOrWhiteSpace(o.SurfaceFile) ? null : Path.GetFullPath(o.SurfaceFile.Trim()));
            drawings.Add(new KeyValuePair<PlanAxis, List<ProjectSection>>(d1.Axis, r1.Sections));
            var sb = new StringBuilder();
            sb.Append("Terreno modificado de la bocina «").Append(s1.Name).Append("»: ").Append(r1.Sections.Count).Append(" secciones (").Append(r1.ProjectSurface.TriangleCount).Append(" triángulos); .TRA en ").Append(tra1).Append(".");
            var warnings = new List<string>(r1.Warnings);
            if (!string.IsNullOrWhiteSpace(o.OtherSegmentFile))
            {
                string p2; RoadSegment s2;
                var d2 = LoadBocina(o.OtherSegmentFile, out p2, out s2);
                if (!JunctionTerrain.SameIntersection(p1, JunctionFile.Read(p1), p2, JunctionFile.Read(p2))) throw new InvalidOperationException(JunctionTerrain.NotSame + ".");
                var r2 = JunctionTerrain.Modify(d2, surface, o.Interval);
                string tra2 = JunctionTerrain.SaveModified(r2, p2, Path.ChangeExtension(p2, ".EJE"), string.IsNullOrWhiteSpace(o.SurfaceFile) ? null : Path.GetFullPath(o.SurfaceFile.Trim()));
                drawings.Add(new KeyValuePair<PlanAxis, List<ProjectSection>>(d2.Axis, r2.Sections));
                warnings.AddRange(r2.Warnings);
                var merged = JunctionTerrain.Merge(new[] { r1.ProjectSurface, r2.ProjectSurface });
                sb.Append("\n  Bocina «").Append(s2.Name).Append("»: ").Append(r2.Sections.Count).Append(" secciones; superficie unida de ").Append(merged.TriangleCount).Append(" triángulos.");
            }
            if (warnings.Count > 0) sb.Append("\n** ").Append(string.Join("\n** ", warnings.Distinct().Take(6))).Append(warnings.Distinct().Count() > 6 ? "\n** …" : "");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITENLACEDIBUJAR", CommandFlags.Modal)]
        public void DrawCmd()
        {
            try
            {
                var o = Cfg.Draw;
                if (!OptionsForm.Edit("Dibujar enlace: terreno modificado", ref o, "Calcula el terreno modificado de la bocina (plataforma y taludes de desmonte y terraplén solo en el lado exterior hasta el terreno), lo guarda como .TRA junto al segmento y dibuja la superficie de proyecto. Con otra bocina de la misma intersección se unen las dos superficies.")) return;
                Cfg.Draw = o;
                List<KeyValuePair<PlanAxis, List<ProjectSection>>> drawings;
                string msg = RunDraw(o, out drawings);
                if (o.DrawSurface)
                {
                    var db = CadUtil.Doc.Database;
                    int faces = 0;
                    using (CadUtil.Doc.LockDocument())
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (var kv in drawings) faces += SectionService.DrawSurface(tr, db, kv.Key, kv.Value, string.IsNullOrWhiteSpace(o.Layer) ? "ITENLACE-SUPERFICIE" : o.Layer.Trim());
                        tr.Commit();
                    }
                    msg += "\n  " + faces + " caras 3D dibujadas.";
                }
                CadUtil.Msg(msg);
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITENLACERASANTE", CommandFlags.Modal)]
        public void GradeCmd()
        {
            try
            {
                var o = Cfg.Grade;
                if (!OptionsForm.Edit("Rasante del enlace", ref o, "Crea la rasante del eje de la bocina: los extremos a la cota de cada vial en su tangencia, un vértice en el P.K. intermedio y vértices donde la bocina cruza los ejes de los viales; se incorpora al segmento. Después se adapta con los comandos de rasantes (acuerdo vertical).")) return;
                Cfg.Grade = o;
                GradeLine g;
                CadUtil.Msg(RunGrade(o, out g));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
