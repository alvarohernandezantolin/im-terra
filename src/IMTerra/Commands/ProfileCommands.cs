using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.ProfileCommands))]

namespace IMTerra.Commands
{
    public class ProfileCommands
    {
        /// <summary>
        /// Superficie a partir de las curvas de nivel de las capas dadas que quedan cerca de la zona (extensión de los
        /// ejes más un margen). null si no hay curvas o no tienen cota.
        /// </summary>
        internal static ContourSurface ContourSurfaceFrom(Transaction tr, Database db, IList<string> layers, Bounds2 zone, double margin = 200)
        {
            var curves = new List<IList<XYZ>>();
            foreach (var id in ContourLabeler.CurvesOnLayers(tr, db, layers))
            {
                var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
                try
                {
                    var e = c.GeometricExtents;
                    if (e.MaxPoint.X < zone.MinX - margin || e.MinPoint.X > zone.MaxX + margin || e.MaxPoint.Y < zone.MinY - margin || e.MinPoint.Y > zone.MaxY + margin) continue;
                    curves.Add(CadUtil.CurveVertices(c, 2));
                }
                catch { }
            }
            if (curves.Count == 0) { CadUtil.Msg("No hay curvas de nivel en las capas " + string.Join(", ", layers) + " junto al eje."); return null; }
            if (curves.All(c => c.All(p => Math.Abs(p.Z) < 1e-9)))
            {
                CadUtil.Msg("Las curvas de las capas " + string.Join(", ", layers) + " no tienen cota (están a elevación 0): no sirven para el perfil.");
                return null;
            }
            return new ContourSurface(curves, "Curvas " + string.Join(", ", layers));
        }

        /// <summary>Extensión de las curvas designadas (ejes).</summary>
        static Bounds2 AxesExtent(Transaction tr, IEnumerable<ObjectId> ids, double margin)
        {
            var b = Bounds2.Empty;
            foreach (var id in ids)
                try
                {
                    var e = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                    b.Add(e.MinPoint.X - margin, e.MinPoint.Y - margin); b.Add(e.MaxPoint.X + margin, e.MaxPoint.Y + margin);
                }
                catch { }
            return b;
        }

        /// <summary>Superficies a perfilar: la actual (o las curvas de nivel) y, opcionalmente, una segunda desde fichero.</summary>
        internal static bool GetSurfaces(Database db, string second, out List<ISurface> surfs, out List<string> names,
            OrigenTerreno source = OrigenTerreno.Superficie, string contourLayers = null, IList<ObjectId> axes = null, double margin = 0)
        {
            surfs = new List<ISurface>();
            names = new List<string>();
            ISurface s;
            if (source == OrigenTerreno.Curvas)
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    s = ContourSurfaceFrom(tr, db, LayerListEditor.SplitLayers(contourLayers), AxesExtent(tr, axes ?? new ObjectId[0], margin));
                    tr.Commit();
                }
                if (s == null) return false;
                CadUtil.Msg("Terreno desde " + s.Describe() + ".");
            }
            else s = Prompts.CurrentSurface(db);
            if (s == null) return false;
            surfs.Add(s);
            names.Add(string.IsNullOrEmpty(s.Name) ? "Terreno" : s.Name);
            if (!string.IsNullOrWhiteSpace(second))
            {
                try
                {
                    var s2 = SurfaceIO.Load(second);
                    surfs.Add(s2);
                    names.Add(string.IsNullOrEmpty(s2.Name) ? "Terreno 2" : s2.Name);
                }
                catch (System.Exception ex) { CadUtil.Msg("No se pudo cargar la segunda superficie: " + ex.Message); }
            }
            return true;
        }

        internal static Alignment AlignmentFrom(Transaction tr, ObjectId id, double step)
        {
            var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
            return CadUtil.ToAlignment(c, Math.Max(0.1, step));
        }

        /// <summary>true si el extremo final del eje está más cerca del punto que el inicial.</summary>
        static bool EndIsNearer(Alignment al, Point3d p)
        {
            var a = al.V[0]; var b = al.V[al.V.Count - 1];
            return Math.Pow(p.X - b.X, 2) + Math.Pow(p.Y - b.Y, 2) < Math.Pow(p.X - a.X, 2) + Math.Pow(p.Y - a.Y, 2);
        }

        /// <summary>
        /// Pone el eje en el sentido pedido. Con <see cref="SentidoPerfil.Designado"/> el origen es el extremo más cercano
        /// al punto donde se pinchó la línea al designarla (<paramref name="pick"/>). Con <see cref="SentidoPerfil.Elegir"/>
        /// se resalta la línea con una flecha en su origen actual y se pincha junto al extremo que debe ser el PK 0.
        /// </summary>
        internal static Alignment Orient(Alignment al, SentidoPerfil s, string what, Point3d? pick = null)
        {
            switch (s)
            {
                case SentidoPerfil.Invertido: return al.Reversed();
                case SentidoPerfil.Designado:
                    if (pick == null) { CadUtil.Msg(what + ": designada sin clic (ventana o captura); se usa el sentido de la polilínea."); return al; }
                    return EndIsNearer(al, pick.Value) ? al.Reversed() : al;
                case SentidoPerfil.OesteEste: return al.RunsBackwards() ? al.Reversed() : al;
                case SentidoPerfil.Elegir:
                    using (var tg = new TempGraphics())
                    {
                        double size = 0.06 * Convert.ToDouble(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("VIEWSIZE"));
                        size = Math.Min(size, 0.5 * al.Length);
                        tg.AddPolyline(al.V, 2);
                        al.PointAt(0, out double x0, out double y0, out _, out _);
                        al.PointAt(size, out double x1, out double y1, out double dx, out double dy);
                        double hx = x1 - 0.35 * size * dx, hy = y1 - 0.35 * size * dy, nx = -dy * 0.18 * size, ny = dx * 0.18 * size;
                        tg.AddPolyline(new[] { new XYZ(x0, y0, 0), new XYZ(x1, y1, 0), new XYZ(hx + nx, hy + ny, 0), new XYZ(hx - nx, hy - ny, 0), new XYZ(x1, y1, 0) }, 1);
                        if (Prompts.Point(what + ": pinche junto al extremo que será el origen (PK 0) <Intro = el de la flecha>: ", out var p) && EndIsNearer(al, p))
                        {
                            CadUtil.Msg(what + ": sentido invertido.");
                            return al.Reversed();
                        }
                    }
                    return al;
                default: return al;
            }
        }

        internal sealed class MarkLine
        {
            public ObjectId Id;
            public string Label;
            public List<XYZ> Pts;
            public short Aci = 256;
            public int Rgb = -1;

            /// <summary>Cruces del eje con esta línea, con su rótulo y su color.</summary>
            public List<ProfileMark> CrossedBy(Alignment al, string label = null)
            {
                var ms = al.Crossings(Pts, label ?? Label);
                foreach (var m in ms) { m.Aci = Aci; m.Rgb = Rgb; }
                return ms;
            }
        }

        /// <summary>
        /// Cruces del perfil i: con las demás líneas designadas (por su nombre de perfil) si se pide, y con las líneas de las
        /// capas a marcar. Su propia línea nunca; las demás designadas que ya se marcan por su nombre, tampoco dos veces.
        /// </summary>
        internal static List<ProfileMark> MarksFor(int i, IList<ObjectId> ids, IList<Alignment> als, IList<MarkLine> axisLines, IList<MarkLine> markLines, LongProfileOptions o)
        {
            var al = als[i];
            var marks = new List<ProfileMark>();
            if (o.MarkOtherAxes)
                for (int j = 0; j < als.Count; j++)
                    if (j != i) marks.AddRange(axisLines[j].CrossedBy(al, o.NamePrefix + (j + 1)));
            foreach (var ml in markLines)
                if (ml.Id != ids[i] && !(o.MarkOtherAxes && ids.Contains(ml.Id))) marks.AddRange(ml.CrossedBy(al));
            marks.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            return marks;
        }

        /// <summary>Color con que se ve la entidad: el suyo o, si es PorCapa, el de su capa.</summary>
        internal static void EffectiveColor(Transaction tr, Entity e, out short aci, out int rgb)
        {
            var c = e.Color;
            if (c.IsByLayer) c = ((LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForRead)).Color;
            aci = 7; rgb = -1;
            if (c.IsByColor) { aci = 256; rgb = (c.Red << 16) | (c.Green << 8) | c.Blue; }
            else if (c.IsByAci && c.ColorIndex > 0 && c.ColorIndex < 256) aci = c.ColorIndex;
        }

        internal static MarkLine MarkLineOf(Transaction tr, ObjectId id)
        {
            var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
            EffectiveColor(tr, c, out short aci, out int rgb);
            return new MarkLine { Id = id, Label = c.Layer, Pts = CadUtil.CurveVertices(c, 1), Aci = aci, Rgb = rgb };
        }

        /// <summary>
        /// Líneas de las capas a marcar cerca de la zona. No se excluye ningún eje designado: cada perfil descarta
        /// sólo su propia línea (ver los comandos), así que otras líneas designadas de esas capas también se marcan.
        /// </summary>
        internal static List<MarkLine> MarkLines(Transaction tr, Database db, string layers, Bounds2 zone)
        {
            var res = new List<MarkLine>();
            var ls = LayerListEditor.SplitLayers(layers);
            if (ls.Count == 0) return res;
            foreach (var id in ContourLabeler.CurvesOnLayers(tr, db, ls))
            {
                try
                {
                    var e = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                    if (e.MaxPoint.X < zone.MinX || e.MinPoint.X > zone.MaxX || e.MaxPoint.Y < zone.MinY || e.MinPoint.Y > zone.MaxY) continue;
                    res.Add(MarkLineOf(tr, id));
                }
                catch { }
            }
            CadUtil.Msg("Capas a marcar (" + string.Join(", ", ls) + "): " + res.Count + " líneas junto a los ejes.");
            return res;
        }

        [CommandMethod("ITCP", "ITPERLON", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Longitudinal()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.LongProfile;
                if (!OptionsForm.Edit("Perfil longitudinal", ref o,
                    "Se puede seleccionar un eje o varias líneas: se dibuja un perfil por cada una, apilados.")) return;
                AppSettings.Current.LongProfile = o;
                AppSettings.Save();
                if (!string.IsNullOrWhiteSpace(o.LonFile)) { LonDrawnCommands.DrawLonFile(db, o); return; } // spec 064b, D-12
                if (o.Source == OrigenTerreno.Superficie && Prompts.CurrentSurface(db) == null) return;
                var ids = Prompts.Select(o.Direction == SentidoPerfil.Designado
                    ? "Seleccione el eje o las líneas de perfil (pinche cada una cerca de su origen): "
                    : "Seleccione el eje o las líneas de perfil: ", Prompts.CurveTypes, out var picks);
                if (ids == null || ids.Length == 0) return;
                if (!GetSurfaces(db, o.SecondSurface, out var surfs, out var names, o.Source, o.ContourLayers, ids, 0)) return;
                bool breaks = o.IncludeBreaks || o.Source == OrigenTerreno.Curvas; // desde curvas: siempre por los cruces

                var als = new List<Alignment>();
                var axisLines = new List<MarkLine>();
                var axisPaths = new List<string>();
                List<MarkLine> markLines;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in ids)
                    {
                        als.Add(AlignmentFrom(tr, id, Math.Min(1.0, o.SampleInterval > 0 ? o.SampleInterval : 1.0)));
                        axisLines.Add(MarkLineOf(tr, id));
                        string ap = null;
                        try { ap = AxisService.EjePath(tr, id); } catch { }
                        axisPaths.Add(ap ?? "");
                    }
                    markLines = MarkLines(tr, db, o.MarkLayers, AxesExtent(tr, ids, 1));
                    tr.Commit();
                }
                for (int i = 0; i < als.Count; i++)
                    als[i] = Orient(als[i], o.Direction, als.Count == 1 ? "Eje" : "Línea " + (i + 1) + " de " + als.Count,
                        picks.TryGetValue(ids[i], out var pk) ? pk : (Point3d?)null);

                var items = new List<Tuple<string, Alignment, List<List<ProfilePoint>>, ProfileDrawer.LongLayout>>();
                var marksOf = new Dictionary<Alignment, List<ProfileMark>>();
                var pathOf = new Dictionary<Alignment, string>();
                for (int i = 0; i < als.Count; i++) pathOf[als[i]] = axisPaths[i];
                for (int i = 0; i < als.Count; i++)
                {
                    var al = als[i];
                    var profs = surfs.Select(s => al.Sample(s, o.SampleInterval, breaks)).ToList();
                    var lay = ProfileDrawer.ComputeLayout(profs, o);
                    if (!lay.Valid) { CadUtil.Msg("La línea " + (i + 1) + (o.Source == OrigenTerreno.Curvas ? " no pasa cerca de curvas de nivel" : " no corta la superficie") + "; se omite."); continue; }
                    string name = o.NamePrefix + (i + 1);
                    marksOf[al] = MarksFor(i, ids, als, axisLines, markLines, o);
                    items.Add(Tuple.Create(name, al, profs, lay));
                }
                if (items.Count == 0) return;
                int nMarks = marksOf.Values.Sum(m => m.Count);
                if (nMarks > 0 || markLines.Count > 0 || o.MarkOtherAxes && ids.Length > 1)
                    CadUtil.Msg(nMarks + " cruces con otras líneas marcados en los perfiles.");
                if (items.Count == 1)
                {
                    var nm = Prompts.String("Nombre del perfil", items[0].Item1);
                    if (nm == null) return;
                    items[0] = Tuple.Create(nm, items[0].Item2, items[0].Item3, items[0].Item4);
                }
                if (!Prompts.Point("Punto de inserción (origen del perfil, sobre el plano de comparación): ", out var org)) return;

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    double y = org.Y;
                    for (int i = 0; i < items.Count; i++)
                    {
                        var it = items[i];
                        if (i > 0) y -= it.Item4.Above;
                        ProfileLink link;
                        LonDrawnCommands.DrawLinked(tr, db, it.Item1, it.Item2, names, it.Item3, o, new Point3d(org.X, y, 0), it.Item4, marksOf[it.Item2],
                            "", pathOf.TryGetValue(it.Item2, out var axp) ? axp : "", o.Source == OrigenTerreno.Superficie ? (names.Count > 0 ? names[0] : "") : "", out link);
                        y -= it.Item4.Below + o.Separation;
                        CadUtil.Msg(string.Format("Perfil {0}: {1:F2} m, {2} puntos, PC={3:F2}.", it.Item1, it.Item2.Length, it.Item3[0].Count, it.Item4.Datum));
                    }
                    tr.Commit();
                }

                if (o.ExportCsv)
                {
                    using (var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "perfil_longitudinal.csv", Title = "Exportar perfil" })
                    {
                        if (dlg.ShowDialog() == DialogResult.OK)
                        {
                            for (int i = 0; i < items.Count; i++)
                            {
                                string f = items.Count == 1 ? dlg.FileName
                                    : Path.Combine(Path.GetDirectoryName(dlg.FileName), Path.GetFileNameWithoutExtension(dlg.FileName) + "_" + CadUtil.CleanSymbolName(items[i].Item1) + ".csv");
                                ProfileExport.WriteLongitudinalCsv(f, o.StartPk, names, items[i].Item3);
                            }
                            CadUtil.Msg("CSV exportado.");
                        }
                    }
                }

                // Listado (spec 009): el mismo del comando ITPERLIST, con las opciones de listados
                if (o.Listing)
                    for (int i = 0; i < items.Count; i++)
                    {
                        var lo = AppSettings.Current.Listing;
                        var listing = ProfileListing.FromProfile(items[i].Item3[0], o.StartPk, ListingCommands.ProfileOptions(lo));
                        ListingCommands.Deliver(listing, lo, "perfil_" + CadUtil.CleanSymbolName(items[i].Item1));
                    }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPERTRANS", CommandFlags.Modal)]
        public void Cross()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.Cross;
                if (!OptionsForm.Edit("Perfiles transversales", ref o)) return;
                AppSettings.Current.Cross = o;
                AppSettings.Save();
                if (o.Source == OrigenTerreno.Superficie && Prompts.CurrentSurface(db) == null) return;
                var ids = Prompts.Select(o.Direction == SentidoPerfil.Designado ? "Seleccione el eje (pínchelo cerca de su origen): " : "Seleccione el eje: ",
                    Prompts.CurveTypes, out var picks);
                if (ids == null || ids.Length == 0) return;
                if (!GetSurfaces(db, o.SecondSurface, out var surfs, out var names, o.Source, o.ContourLayers, ids.Take(1).ToList(), Math.Max(o.Left, o.Right))) return;
                bool breaks = o.IncludeBreaks || o.Source == OrigenTerreno.Curvas;

                List<CrossSection> secs;
                Alignment al;
                List<MarkLine> markLines;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    al = AlignmentFrom(tr, ids[0], 1.0);
                    markLines = MarkLines(tr, db, o.MarkLayers, AxesExtent(tr, ids.Take(1), Math.Max(o.Left, o.Right) + 1)).Where(m => m.Id != ids[0]).ToList();
                    tr.Commit();
                }
                al = Orient(al, o.Direction, "Eje", picks.TryGetValue(ids[0], out var pk) ? pk : (Point3d?)null);
                var st = al.Stations(o.Interval, o.IncludeVertices, o.IncludeEnds, o.StartPk);
                secs = st.Select(d => al.Section(d, o.Left, o.Right, surfs, o.SampleInterval, breaks)).ToList();
                CadUtil.Msg(string.Format("Eje de {0:F2} m: {1} perfiles transversales.", al.Length, secs.Count));
                if (secs.Count == 0) return;
                if (markLines.Count > 0)
                {
                    int n = 0;
                    foreach (var cs in secs)
                    {
                        var line = new Alignment(new[] { new XYZ(cs.LeftX, cs.LeftY, 0), new XYZ(cs.RightX, cs.RightY, 0) });
                        foreach (var ml in markLines)
                            foreach (var m in ml.CrossedBy(line)) { m.Dist -= o.Left; cs.Marks.Add(m); n++; }
                        cs.Marks.Sort((a, b) => a.Dist.CompareTo(b.Dist));
                    }
                    CadUtil.Msg(n + " cruces con líneas de " + o.MarkLayers + " marcados en los transversales.");
                }
                if (!Prompts.Point("Punto de inserción (esquina superior izquierda del cuadro de perfiles): ", out var org)) return;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    ProfileDrawer.DrawSections(tr, db, secs, names, o, org, o.StartPk);
                    tr.Commit();
                }
                if (o.ExportCsv)
                {
                    using (var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "transversales.csv", Title = "Exportar transversales" })
                    {
                        if (dlg.ShowDialog() == DialogResult.OK)
                        {
                            ProfileExport.WriteSectionsCsv(dlg.FileName, o.StartPk, names, secs);
                            CadUtil.Msg("CSV exportado.");
                        }
                    }
                }

                // Listado (spec 009): el mismo del comando ITPERLIST, con las opciones de listados
                if (o.Listing)
                    ListingCommands.Deliver(SectionListing.FromSections(secs, names, o.StartPk), AppSettings.Current.Listing, "transversales");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }
    }
}
