using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.PondSlopeCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Talud entre superficies y relleno a cota (spec 047). Cada orden tiene su rutina sin cuadros ni clics, que usa también la sonda
    /// ITPRUEBA047.
    /// </summary>
    public class PondSlopeCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string F3(double v) { return v.ToString("0.000", Inv); }

        static string N(double v) { return v.ToString("N1", CultureInfo.CurrentCulture); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is SurfaceException || ex is VolumeException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        // ------------------------------------------------------------------ Talud entre superficies

        /// <summary>La superficie límite: la del fichero indicado o, si no hay, la del conjunto con ese nombre.</summary>
        static TriMesh LoadLimit(Database db, SlopeToSurfaceCadOptions o, out string label)
        {
            if (!string.IsNullOrWhiteSpace(o.LimitFile))
            {
                var tin = SurfaceIO.Load(Path.GetFullPath(o.LimitFile.Trim())) as Tin;
                if (tin == null) throw new InvalidOperationException("La superficie límite debe ser una triangulación (.SUP, LandXML), no una malla regular: créela antes con ITSUPDEMALLA.");
                label = Path.GetFileNameWithoutExtension(o.LimitFile.Trim());
                return SurfaceMeshCache.Get(tin);
            }
            if (string.IsNullOrWhiteSpace(o.LimitName)) throw new InvalidOperationException("Indique la superficie límite: un fichero o el nombre de una superficie del conjunto.");
            string src;
            return EarthworksService.LoadMesh(db, o.LimitName, out src, out label);
        }

        /// <summary>
        /// Talud entre superficies desde la polilínea dada (vértices X, Y; la cota se toma del terreno): calcula la superficie, escribe el
        /// <c>.SUP</c>, lo suma al conjunto, dibuja los contornos y devuelve el resumen.
        /// </summary>
        internal static string RunSlope(SlopeToSurfaceCadOptions o, IList<XYZ> vertices, out SlopeToSurfaceResult result, out string file)
        {
            var db = CadUtil.Doc.Database;
            string src, label, limitLabel;
            var mesh = EarthworksService.LoadMesh(db, o.Source, out src, out label);
            var limit = LoadLimit(db, o, out limitLabel);
            bool outward = o.Direction == TaludHacia.Exterior;
            var r = SlopeToSurface.Build(mesh, limit, vertices, new SlopeToSurfaceOptions
            {
                General = new SlopePair(o.DownSlope, o.UpSlope),
                PerSide = EarthworksService.ParsePerSide(o.PerSide, vertices.Count),
                Outward = outward
            });
            var tin = mesh.ToTin();
            var volume = new EarthVolumeOptions { Method = o.Method == MetodoCubicacion.Mallas ? VolumeMethod.Grid : VolumeMethod.ExactTin, CellSize = o.CellSize, CutFactor = o.CutFactor, FillFactor = o.FillFactor };
            var sb = new System.Text.StringBuilder();
            sb.Append("Talud entre «").Append(label).Append("» y «").Append(limitLabel).Append("», hacia el ").Append(outward ? "exterior" : "interior").Append(".");
            if (!outward)
                sb.Append("\n  ").Append(EarthVolume.Summary(tin, r.Mesh.ToTin(), r.Contact, volume).ToText()).Append(". Zona que cambia: ").Append(N(r.NewArea)).Append(" m² (").Append(N(r.SlopeArea)).Append(" en talud).");
            else
            {
                sb.Append("\n  Solo el talud (").Append(N(r.SlopeArea)).Append(" m²): ")
                  .Append(r.SlopePart == null ? "no hay talud: la superficie límite coincide con el terreno en el contorno" : EarthVolume.Summary(tin, r.SlopePart, null, volume).ToText()).Append(".");
                sb.Append("\n  Total de la superficie nueva (").Append(N(r.NewArea)).Append(" m²): ").Append(EarthVolume.Summary(tin, r.NewPart, null, volume).ToText()).Append(".");
            }
            sb.Append("\n  La polilínea toma la cota del terreno en ").Append(r.Contact.Count).Append(" vértices; ").Append(r.Meetings.Count).Append(" línea(s) de encuentro con la superficie límite.");
            foreach (string w in r.Warnings.Distinct().Take(6)) sb.Append("\n  ** ").Append(w);
            file = string.IsNullOrWhiteSpace(o.OutputFile) ? EarthworksService.NextFile(db, src, "_TAL") : Path.GetFullPath(o.OutputFile.Trim());
            using (CadUtil.Doc.LockDocument())
            {
                sb.Append("\n").Append(EarthworksService.Finish(db, r.Mesh, file, o.AddToSet, o.MakeCurrent));
                if (o.Draw)
                {
                    var layers = new EarthSurfaceOptions();
                    var lines = new List<IList<XYZ>> { r.Contact };
                    var closed = new List<bool> { true };
                    for (int i = 0; i < r.Meetings.Count; i++) { lines.Add(r.Meetings[i]); closed.Add(r.MeetingClosed[i]); }
                    int n = EarthworksService.DrawLines(db, layers.ContactLayer, (short)layers.ContactColor, lines, closed);
                    sb.Append("\n  Polilíneas 3D dibujadas en ").Append(layers.ContactLayer).Append(": ").Append(n).Append(".");
                }
            }
            result = r;
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITTALUDSUP", CommandFlags.Modal)]
        public void SlopeCmd()
        {
            try
            {
                var o = AppSettings.Current.Tierras.Slope;
                if (!OptionsForm.Edit("Talud entre superficies", ref o, "Desde una polilínea cerrada, que toma la cota del terreno, salen taludes hasta otra superficie (la límite) y a partir de ahí se sigue la límite: excavar hasta el muro de una capa o apoyar un relleno en una base. En cada punto el talud baja o sube según el terreno quede por encima o por debajo.")) return;
                AppSettings.Current.Tierras.Slope = o;
                AppSettings.Save();
                if (string.IsNullOrWhiteSpace(o.LimitFile) && string.IsNullOrWhiteSpace(o.LimitName))
                {
                    using (var dlg = new OpenFileDialog { Filter = SurfaceIO.OpenFilter, Title = "Superficie límite" })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        o.LimitFile = dlg.FileName;
                        AppSettings.Save();
                    }
                }
                var ids = Prompts.Select("Designe la polilínea cerrada (una o varias; cada una da su superficie): ", "LWPOLYLINE,POLYLINE");
                if (ids == null) return;
                foreach (var id in ids)
                {
                    List<XYZ> v;
                    using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction()) { v = EarthworksService.ClosedVertices(tr, id); tr.Commit(); }
                    SlopeToSurfaceResult r; string file;
                    CadUtil.Msg(RunSlope(o, v, out r, out file));
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Relleno a cota

        /// <summary>Relleno hasta <paramref name="level"/> del hueco que rodea al punto: escribe el <c>.SUP</c>, lo suma al conjunto y dibuja la orilla.</summary>
        internal static string RunPond(PondFillCadOptions o, double x, double y, double level, out PondResult result, out string file)
        {
            var db = CadUtil.Doc.Database;
            string src, label;
            var mesh = EarthworksService.LoadMesh(db, o.Source, out src, out label);
            var r = PondFill.Fill(mesh, x, y, level);
            var grid = VolumeEngine.Compute(mesh.ToTin(), r.Mesh.ToTin(), new VolumeOptions { Method = VolumeMethod.Grid, CellSize = o.CellSize, Contour = new List<List<XYZ>> { r.Shore } });
            var sb = new System.Text.StringBuilder();
            sb.Append("Relleno a la cota ").Append(F3(level)).Append(" m sobre «").Append(label).Append("» (terreno en el punto: ").Append(F3(r.Ground)).Append(" m).");
            sb.Append("\n  Volumen ").Append(N(r.Volume)).Append(" m³ (exacto); por mallas de ").Append(o.CellSize.ToString("0.###", CultureInfo.CurrentCulture)).Append(" m: ").Append(N(grid.Fill)).Append(" m³.");
            sb.Append("\n  Área ").Append(N(r.Area)).Append(" m², profundidad máxima ").Append(F3(r.MaxDepth)).Append(" m, orilla de ").Append(r.Shore.Count).Append(" vértices y ").Append(r.Islands.Count).Append(" isla(s).");
            foreach (string w in r.Warnings.Distinct().Take(4)) sb.Append("\n  ** ").Append(w);
            file = string.IsNullOrWhiteSpace(o.OutputFile) ? EarthworksService.NextFile(db, src, "_REL") : Path.GetFullPath(o.OutputFile.Trim());
            using (CadUtil.Doc.LockDocument())
            {
                sb.Append("\n").Append(EarthworksService.Finish(db, r.Mesh, file, o.AddToSet, o.MakeCurrent));
                if (o.Draw)
                {
                    var layers = new EarthSurfaceOptions();
                    var lines = new List<IList<XYZ>> { r.Shore };
                    lines.AddRange(r.Islands.Cast<IList<XYZ>>());
                    int n = EarthworksService.DrawLines(db, layers.ExplanadaLayer, (short)layers.ExplanadaColor, lines, lines.Select(l => true).ToList());
                    sb.Append("\n  Polilíneas 3D dibujadas en ").Append(layers.ExplanadaLayer).Append(": ").Append(n).Append(".");
                }
            }
            result = r;
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITRELLENOCOTA", CommandFlags.Modal)]
        public void PondCmd()
        {
            try
            {
                var o = AppSettings.Current.Tierras.Pond;
                if (!OptionsForm.Edit("Relleno a cota", ref o, "Señale un punto dentro de un hueco y dé la cota hasta la que se llena: se obtiene la orilla, el volumen que cabe y una superficie nueva con el relleno plano. Si el relleno se sale de la superficie, se dice hasta qué cota se puede llenar.")) return;
                AppSettings.Current.Tierras.Pond = o;
                AppSettings.Save();
                var db = CadUtil.Doc.Database;
                string src, label;
                var mesh = EarthworksService.LoadMesh(db, o.Source, out src, out label);
                Point3d at;
                if (!Prompts.Point("Señale un punto dentro del hueco: ", out at)) return;
                double ground;
                if (!mesh.TryGetZ(at.X, at.Y, out ground)) { CadUtil.Msg("** El punto no tiene cota en la superficie «" + label + "»."); return; }
                while (true)
                {
                    double level;
                    if (!Prompts.DoubleOrSkip("Cota de relleno (terreno en el punto: " + F3(ground) + "): ", out level)) return;
                    try
                    {
                        PondResult r; string file;
                        CadUtil.Msg(RunPond(o, at.X, at.Y, level, out r, out file));
                        return;
                    }
                    // cota demasiado baja o relleno que rebosa: se explica y se vuelve a pedir
                    catch (SurfaceException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
