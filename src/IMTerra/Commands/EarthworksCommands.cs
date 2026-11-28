using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.EarthworksCommands))]

namespace IMTerra.Commands
{
    /// <summary>Movimientos de tierras, vaciado y fusión de superficies (spec 043).</summary>
    public class EarthworksCommands
    {
        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is System.IO.IOException || ex is SurfaceException || ex is VolumeException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static ObjectId[] PickClosed(string msg)
        {
            var ids = Prompts.Select(msg, "LWPOLYLINE,POLYLINE");
            return ids == null || ids.Length == 0 ? null : ids;
        }

        static EarthMode ModeOf(TierrasModo m)
        {
            return m == TierrasModo.PieDeDesmonte || m == TierrasModo.CabezaDeDesmonte ? EarthMode.CutOnly
                : m == TierrasModo.CabezaDeTerraplen || m == TierrasModo.PieDeTerraplen ? EarthMode.FillOnly : EarthMode.Both;
        }

        /// <summary>Verdadero si la polilínea es el contacto con el terreno (y no la explanada).</summary>
        static bool IsContact(TierrasModo m) { return m == TierrasModo.PorCotaDeTerreno || m == TierrasModo.CabezaDeDesmonte || m == TierrasModo.PieDeTerraplen; }

        static EarthVolumeOptions VolOpts(EarthworksOptions o)
        {
            return new EarthVolumeOptions { Method = o.Method == MetodoCubicacion.Mallas ? VolumeMethod.Grid : VolumeMethod.ExactTin, CellSize = o.CellSize, CutFactor = o.CutFactor, FillFactor = o.FillFactor };
        }

        /// <summary>
        /// Movimiento de tierras con la polilínea dada (vértices X, Y; la cota se ignora): calcula el contacto y la superficie nueva, escribe el <c>.SUP</c>,
        /// lo suma al conjunto, dibuja las líneas y devuelve el resumen para la línea de comandos. <paramref name="result"/> trae los datos del cálculo.
        /// </summary>
        internal static string Run(EarthworksOptions o, IList<XYZ> vertices, out EarthSurfaceResult result, out string file)
        {
            var db = CadUtil.Doc.Database;
            var inv = CultureInfo.CurrentCulture;
            string src, label;
            var mesh = EarthworksService.LoadMesh(db, o.Source, out src, out label);
            var tin = mesh.ToTin();
            var general = new SlopePair(o.CutSlope, o.FillSlope);
            var per = EarthworksService.ParsePerSide(o.PerSide, vertices.Count);
            var mode = ModeOf(o.Mode);
            Func<double, EarthContact> contactFor = c => IsContact(o.Mode)
                ? EarthContact.ByTerreno(tin, vertices, c, general, per, mode)
                : EarthContact.ByExplanada(tin, EarthPolygon.Create(vertices, c, general, per), mode);
            var sb = new System.Text.StringBuilder();
            EarthContact ct; EarthSurfaceResult sf; EarthVolumeSummary vol;
            double cota = o.Cota;
            if (o.Target)
            {
                var to = new TargetVolumeOptions { Cota0 = o.Cota, Cota1 = o.SecondCota == 0 ? double.NaN : o.SecondCota, Target = o.TargetDifference, TolerancePercent = o.Tolerance, Volume = VolOpts(o) };
                var t = TargetVolume.Find(mesh, contactFor, to);
                ct = t.Contact; sf = t.Surface; vol = t.Volume; cota = t.Cota;
                sb.Append("Volumen objetivo: ").Append(t.Converged ? "cota " + t.Cota.ToString("0.000", inv) + " m" : "no converge tras " + t.Steps.Count + " intentos; mejor cota " + t.Cota.ToString("0.000", inv) + " m").Append(" (").Append(t.Steps.Count).Append(" intentos).");
                foreach (var s in t.Steps) sb.Append("\n    cota ").Append(s.Cota.ToString("0.000", inv)).Append(": desmonte ").Append(s.Cut.ToString("N1", inv)).Append(" m³, terraplén ").Append(s.Fill.ToString("N1", inv)).Append(" m³, diferencia ").Append(s.Difference.ToString("N1", inv)).Append(" m³");
            }
            else
            {
                ct = contactFor(cota);
                sf = EarthSurface.Build(mesh, ct, null);
                vol = EarthVolume.Summary(tin, sf.Mesh.ToTin(), sf.Contact, VolOpts(o));
                sb.Append("Movimiento de tierras a la cota ").Append(cota.ToString("0.000", inv)).Append(" m sobre «").Append(label).Append("».");
            }
            sb.Append("\n  ").Append(vol.ToText()).Append(".");
            sb.Append("\n  El contacto tiene ").Append(sf.Contact.Count).Append(" vértices; se quitaron ").Append(sf.RemovedVertices).Append(" puntos del terreno y se añadieron ").Append(sf.NewVertices).Append(".");
            foreach (string w in ct.Warnings.Concat(sf.Warnings).Distinct().Take(6)) sb.Append("\n  ** ").Append(w);
            file = string.IsNullOrWhiteSpace(o.OutputFile) ? EarthworksService.NextFile(db, src, "_MT") : System.IO.Path.GetFullPath(o.OutputFile.Trim());
            using (CadUtil.Doc.LockDocument())
            {
                sb.Append("\n").Append(EarthworksService.Finish(db, sf.Mesh, file, o.AddToSet, o.MakeCurrent));
                if (o.Draw)
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        int n = EarthworksService.DrawContact(tr, db, ct, sf);
                        tr.Commit();
                        sb.Append("\n  Dibujados ").Append(n).Append(" elementos en SUP-EXPLANADA, SUP-CONTACTOS y SUP-INFLEXION.");
                    }
            }
            result = sf;
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITMOVTIERRAS", CommandFlags.Modal)]
        public void EarthCmd()
        {
            try
            {
                var o = AppSettings.Current.Tierras.Earth;
                if (!OptionsForm.Edit("Movimientos de tierras", ref o, "Con una polilínea cerrada, una cota y unos taludes calcula la superficie resultante (explanada y taludes contra el terreno), sin eje ni segmento. Se escribe en un .SUP nuevo, se suma al conjunto de superficies del trabajo y da el desmonte y el terraplén. La polilínea es la explanada o el contacto según el modo; el talud es la relación horizontal/vertical.")) return;
                AppSettings.Current.Tierras.Earth = o;
                var ids = PickClosed("Designe la polilínea cerrada (una o varias; cada una da su superficie): ");
                if (ids == null) return;
                foreach (var id in ids)
                {
                    List<XYZ> v;
                    using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction()) { v = EarthworksService.ClosedVertices(tr, id); tr.Commit(); }
                    EarthSurfaceResult r; string file;
                    CadUtil.Msg(Run(o, v, out r, out file));
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Vaciado de la superficie de partida con la polilínea dada; escribe el <c>.SUP</c> y lo suma al conjunto.</summary>
        internal static string RunClip(SurfaceClipOptions o, IList<XYZ> vertices, out SurfaceEditResult result, out string file)
        {
            var db = CadUtil.Doc.Database;
            string src, label;
            var mesh = EarthworksService.LoadMesh(db, o.Source, out src, out label);
            var r = SurfaceClip.Clip(mesh, vertices, o.Zone == VaciarZona.Interior, new SurfaceEditOptions { BoundaryAsBreakline = o.BoundaryBreak });
            file = EarthworksService.NextFile(db, src, "_VAC");
            if (!string.IsNullOrWhiteSpace(o.OutputFile)) file = System.IO.Path.GetFullPath(o.OutputFile.Trim());
            var sb = new System.Text.StringBuilder();
            sb.Append("Vaciado ").Append(o.Zone == VaciarZona.Interior ? "interior" : "exterior").Append(" de «").Append(label).Append("»: se quitaron ").Append(r.RemovedTriangles).Append(" triángulos y ").Append(r.RemovedVertices).Append(" puntos.");
            foreach (string w in r.Warnings.Distinct().Take(4)) sb.Append("\n  ** ").Append(w);
            using (CadUtil.Doc.LockDocument()) sb.Append("\n").Append(EarthworksService.Finish(db, r.Mesh, file, o.AddToSet, o.MakeCurrent));
            result = r;
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITSUPVACIAR", CommandFlags.Modal)]
        public void ClipCmd()
        {
            try
            {
                var o = AppSettings.Current.Tierras.Clip;
                if (!OptionsForm.Edit("Vaciar una superficie", ref o, "Quita de la superficie lo que queda dentro (o fuera) de una polilínea cerrada. Los vértices del contorno se añaden sobre las aristas del terreno y el resto no cambia. Escribe un .SUP nuevo y lo suma al conjunto.")) return;
                AppSettings.Current.Tierras.Clip = o;
                var ids = PickClosed("Designe la polilínea cerrada del vaciado: ");
                if (ids == null) return;
                List<XYZ> v;
                using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction()) { v = EarthworksService.ClosedVertices(tr, ids[0]); tr.Commit(); }
                SurfaceEditResult r; string file;
                CadUtil.Msg(RunClip(o, v, out r, out file));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Fusión de las superficies indicadas (nombres del conjunto separados por «;») en la base; escribe el <c>.SUP</c> y lo suma al conjunto.</summary>
        internal static string RunMerge(SurfaceMergeOptions o, out SurfaceEditResult result, out string file)
        {
            var db = CadUtil.Doc.Database;
            string src, label;
            var mesh = EarthworksService.LoadMesh(db, o.Base, out src, out label);
            var names = (o.Include ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            if (names.Count == 0) throw new InvalidOperationException("Indique las superficies que se incluyen (nombres del conjunto separados por «;»).");
            var sb = new System.Text.StringBuilder();
            SurfaceEditResult last = null;
            var cur = mesh;
            foreach (string n in names)
            {
                string s2, l2;
                var inc = EarthworksService.LoadMesh(db, n, out s2, out l2);
                last = SurfaceMerge.Merge(cur, inc, new SurfaceEditOptions { BoundaryAsBreakline = o.BoundaryBreak });
                cur = last.Mesh;
                sb.Append("  «").Append(l2).Append("» incluida: se quitaron ").Append(last.RemovedTriangles).Append(" triángulos y ").Append(last.RemovedVertices).Append(" puntos de la base.\n");
            }
            file = EarthworksService.NextFile(db, src, "_FUS");
            if (!string.IsNullOrWhiteSpace(o.OutputFile)) file = System.IO.Path.GetFullPath(o.OutputFile.Trim());
            string head = "Fusión de " + names.Count + " superficie(s) en «" + label + "».\n";
            string tail;
            using (CadUtil.Doc.LockDocument()) tail = EarthworksService.Finish(db, cur, file, o.AddToSet, o.MakeCurrent);
            result = last;
            return head + sb + tail.TrimStart();
        }

        [CommandMethod("ITCP", "ITSUPFUSIONAR", CommandFlags.Modal)]
        public void MergeCmd()
        {
            try
            {
                var o = AppSettings.Current.Tierras.Merge;
                if (!OptionsForm.Edit("Fusionar superficies", ref o, "Incluye en una superficie base una o varias del conjunto: se vacía en la base el contorno de cada una y se copian sus triángulos. Sirve para meter una plataforma proyectada en el terreno o rellenar con otra superficie el hueco de un vaciado. Escribe un .SUP nuevo y lo suma al conjunto.")) return;
                AppSettings.Current.Tierras.Merge = o;
                SurfaceEditResult r; string file;
                CadUtil.Msg(RunMerge(o, out r, out file));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
