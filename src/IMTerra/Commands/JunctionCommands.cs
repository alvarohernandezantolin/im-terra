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
