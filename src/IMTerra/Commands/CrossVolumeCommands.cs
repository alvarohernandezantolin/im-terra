using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.CrossVolumeCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Cubicación por perfiles (spec 036): volumen entre dos <c>.TRA</c> con los mismos P.K., como «Diferencia de Perfiles» de el programa de referencia. El cálculo está en
    /// <c>IMTerra.Core</c> (<c>Volume/CrossVolume*</c>); aquí se piden los datos, se leen las fronteras del dibujo y se entrega el listado (ventana, tabla o CSV) y el dibujo.
    /// </summary>
    public class CrossVolumeCommands
    {
        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static CrossSettings Cfg { get { return AppSettings.Current.Transversales; } }

        /// <summary>Polilíneas de las capas dadas como polígonos de planta (distancias y cotas no intervienen).</summary>
        internal static List<IList<double[]>> ReadBoundaries(Transaction tr, Database db, string layers)
        {
            var set = new HashSet<string>((layers ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0), StringComparer.OrdinalIgnoreCase);
            var res = new List<IList<double[]>>();
            if (set.Count == 0) return res;
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (c == null || !set.Contains(c.Layer)) continue;
                var v = CadUtil.CurveVertices(c, 0.5);
                if (v.Count >= 3) res.Add(v.Select(p => new[] { p.X, p.Y }).ToList());
            }
            return res;
        }

        /// <summary>Calcula la cubicación y devuelve el resultado; las fronteras se pasan ya leídas (o <c>null</c>).</summary>
        internal static CrossVolumeResult Compute(CrossVolumeCadOptions o, IList<IList<double[]>> boundaries, out TraDocument first, out TraDocument second, out CrossVolumeOptions core)
        {
            string p1 = Path.GetFullPath(Require(o.FirstFile, "primer fichero .TRA")), p2 = Path.GetFullPath(Require(o.SecondFile, "segundo fichero .TRA"));
            first = TraFile.Read(p1); second = TraFile.Read(p2);
            core = o.ToCore();
            bool needAxis = o.Curvature || (boundaries != null && boundaries.Count > 0);
            if (needAxis)
            {
                if (string.IsNullOrWhiteSpace(o.AxisFile)) throw new FormatException("La corrección por curvatura y las fronteras necesitan el eje (.EJE).");
                core.Axis = CrossCommands.LoadAxisFile(o.AxisFile);
                if (boundaries != null && boundaries.Count > 0) core.Limits = CrossVolumeBoundary.LimitFunction(core.Axis, boundaries);
            }
            return CrossVolumeCalc.Run(first, second, core);
        }

        static string Require(string path, string what)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el " + what + ".");
            return path.Trim();
        }

        /// <summary>Texto resumen del cálculo.</summary>
        internal static string Summary(CrossVolumeResult r)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string s = r.Rows.Count + " P.K. cubicados: desmonte " + r.TotalCut.ToString("0.000", inv) + ", terraplén " + r.TotalFill.ToString("0.000", inv) + ", tierra vegetal " + r.TotalVeg.ToString("0.000", inv) + ", neto (desmonte − terraplén) " + r.Net.ToString("0.000", inv) + " m³.";
            if (r.Warnings.Count > 0) s += "\n** " + string.Join("\n** ", r.Warnings.Distinct());
            return s;
        }

        /// <summary>Escribe el listado y los totales en el fichero de salida (CSV si termina en .csv, texto si no).</summary>
        internal static void WriteOutput(CrossVolumeResult r, CrossVolumeCadOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.OutputFile)) return;
            string path = Path.GetFullPath(o.OutputFile.Trim());
            bool perInterval = o.Listing == ListadoCubPerfiles.PorIntervalo;
            if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                ListingCsv.Write(path, CrossVolumeReport.Table(r, o.Decimals, perInterval), FieldSeparator.PuntoYComa, true, true);
                string totals = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_totales.csv");
                ListingCsv.Write(totals, CrossVolumeReport.Totals(r, o.Decimals), FieldSeparator.PuntoYComa, true, true);
            }
            else File.WriteAllText(path, CrossVolumeReport.Text(r, true, perInterval), System.Text.Encoding.GetEncoding(1252));
        }

        [CommandMethod("ITCP", "ITTRAVOLUMEN", CommandFlags.Modal)]
        public void VolumeCmd()
        {
            try
            {
                var o = Cfg.Volume;
                if (!OptionsForm.Edit("Cubicación por perfiles", ref o, "Volumen entre dos .TRA con los mismos P.K. (Diferencia de Perfiles de el programa de referencia): superficies de desmonte y terraplén por P.K. y volúmenes acumulados por áreas medias o prismatoides, con tierra vegetal, factores, taludes, fronteras y corrección por curvatura aproximada. Entrega el listado en ventana, tabla o CSV y, si se pide, dibuja los perfiles.")) return;
                Cfg.Volume = o;
                List<IList<double[]>> boundaries = null;
                if (!string.IsNullOrWhiteSpace(o.BoundaryLayers))
                {
                    var db0 = CadUtil.Doc.Database;
                    using (var tr = db0.TransactionManager.StartOpenCloseTransaction()) { boundaries = ReadBoundaries(tr, db0, o.BoundaryLayers); tr.Commit(); }
                    if (boundaries.Count == 0) CadUtil.Msg("** No hay polilíneas en las capas de las fronteras: se cubica sin fronteras.");
                }
                TraDocument a, b; CrossVolumeOptions core;
                var res = Compute(o, boundaries, out a, out b, out core);
                CadUtil.Msg(Summary(res));
                WriteOutput(res, o);
                if (res.Rows.Count > 0)
                {
                    var lo = AppSettings.Current.Listing;
                    ListingCommands.Deliver(CrossVolumeReport.Table(res, o.Decimals, o.Listing == ListadoCubPerfiles.PorIntervalo), lo, "cubicacion_por_perfiles");
                    if (o.Draw)
                    {
                        Point3d pt; XYZ origin;
                        if (Prompts.Point("Origen del dibujo (esquina superior izquierda) o Intro para la esquina de la vista: ", out pt)) origin = new XYZ(pt.X, pt.Y, 0);
                        else origin = CrossDrawCommands.ViewTopLeftPublic();
                        var plan = CrossVolumeDraw.Build(a, b, res, core, origin, string.IsNullOrWhiteSpace(o.Prefix) ? "CUBIC" : o.Prefix.Trim(), o.TextHeight);
                        List<string> warnings;
                        var db = CadUtil.Doc.Database;
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            CrossDrawService.Write(tr, db, plan, "", new Dictionary<int, double>(), out warnings);
                            tr.Commit();
                        }
                        CadUtil.Msg("Dibujados " + plan.OfKind(DrawKind.Polyline).Count(p => p.Closed) + " superficies en " + plan.OnLayer((string.IsNullOrWhiteSpace(o.Prefix) ? "CUBIC" : o.Prefix.Trim()) + "-INICIAL").Count() + " perfiles.");
                    }
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
