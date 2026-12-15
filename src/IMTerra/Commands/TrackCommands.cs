using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.TrackCommands))]

namespace IMTerra.Commands
{
    /// <summary>Delineación de pistas, caminos y viales: ambos bordes (y eje opcional).</summary>
    public class TrackCommands
    {
        static bool EditOptions()
        {
            var o = AppSettings.Current.Tracks;
            if (!OptionsForm.Edit("Pistas y viales", ref o,
                "Los bordes se buscan con perfiles transversales: cambio de pendiente (talud, cuneta), escalón (bordillo) y, si hay ortofoto bajo la pista, cambio de color.")) return false;
            AppSettings.Current.Tracks = o;
            AppSettings.Save();
            return true;
        }

        [CommandMethod("ITCP", "ITPISTA", CommandFlags.Modal)]
        public void Follow()
        {
            var doc = CadUtil.Doc;
            var ed = doc.Editor;
            var db = doc.Database;
            try
            {
                var surf = Prompts.CurrentSurface(db);
                if (surf == null) return;

                // Primer punto (u opciones)
                Point3d first;
                while (true)
                {
                    var cur = AppSettings.Current.Tracks.Sides;
                    var ppo = new PromptPointOptions("\nPrimer punto sobre la pista o [Bordes/Opciones] (bordes: " + SidesText(cur) + "): ") { AppendKeywordsToMessage = false };
                    ppo.Keywords.Add("Bordes");
                    ppo.Keywords.Add("Opciones");
                    var r = ed.GetPoint(ppo);
                    if (r.Status == PromptStatus.Keyword && r.StringResult == "Bordes") { AskSides(); continue; }
                    if (r.Status == PromptStatus.Keyword) { EditOptions(); continue; }
                    if (r.Status != PromptStatus.OK) return;
                    first = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    break;
                }
                var o = AppSettings.Current.Tracks;
                TrackAnalyzer ta;
                string imageName;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    ta = TrackService.Analyzer(tr, db, surf, o, new XYZ(first.X, first.Y, 0), out imageName);
                    tr.Commit();
                }
                CadUtil.Msg(imageName != null ? "Bordes con el modelo del terreno y la ortofoto " + imageName + "." : "Bordes con el modelo del terreno (no hay ortofoto bajo el punto).");

                var clicks = new List<XYZ> { new XYZ(first.X, first.Y, 0) };
                var segs = new List<List<XYZ>>();
                // El recorrido provisional se mantiene al hacer zoom o encuadre durante el comando
                using (var temp = new TempGraphics())
                using (var keeper = new PromptKeeper(doc))
                {
                // Se repite el mensaje si se mueve la vista (con la línea de comandos estrecha se pierde)
                keeper.Text = "Siguiente punto sobre la pista o [Deshacer] (Intro para terminar): ";
                while (true)
                {
                    var ppo = new PromptPointOptions("\nSiguiente punto sobre la pista o [Deshacer] (Intro para terminar): ")
                    {
                        AllowNone = true,
                        AppendKeywordsToMessage = false,
                        UseBasePoint = true,
                        BasePoint = CadUtil.P(clicks[clicks.Count - 1]).TransformBy(ed.CurrentUserCoordinateSystem.Inverse())
                    };
                    ppo.Keywords.Add("Deshacer");
                    var r = ed.GetPoint(ppo);
                    if (r.Status == PromptStatus.Keyword)
                    {
                        if (segs.Count > 0) { segs.RemoveAt(segs.Count - 1); clicks.RemoveAt(clicks.Count - 1); temp.RemoveLast(); }
                        continue;
                    }
                    if (r.Status != PromptStatus.OK) break;
                    var p = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    var next = new XYZ(p.X, p.Y, 0);
                    List<XYZ> seg;
                    try { seg = ta.FollowPath(clicks[clicks.Count - 1], next); }
                    catch (System.Exception ex) { CadUtil.Msg(ex.Message); continue; }
                    segs.Add(seg);
                    clicks.Add(next);
                    temp.AddPolyline(seg, 1);
                    string warn = ta.LastOffTrackLength > 5
                        ? string.Format("  AVISO: {0:F0} m por terreno con más del {1:F0} % de pendiente; compruebe que los puntos están sobre la pista (o use Deshacer).", ta.LastOffTrackLength, o.MaxSlope * 1.5)
                        : "";
                    CadUtil.Msg(string.Format("Tramo {0}: {1:F1} m.{2}", segs.Count, RasterOps.Length(seg), warn));
                }
                }
                if (segs.Count == 0) return;

                var axis = new List<XYZ>();
                foreach (var s in segs) { if (axis.Count > 0) axis.AddRange(s.Skip(1)); else axis.AddRange(s); }
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DrawPieces(tr, db, ta, axis, o, clicks);
                    tr.Commit();
                }
                ed.Regen();
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Delinea el recorrido sin repetir lo que vuelve sobre sí mismo o ya estaba dibujado.</summary>
        static string SidesText(BordesVial s) =>
            s == BordesVial.Izquierdo ? "sólo el izquierdo" : s == BordesVial.Derecho ? "sólo el derecho" : s == BordesVial.MasCercano ? "el más cercano a los puntos" : "ambos";

        /// <summary>Elegir en la línea de comandos qué bordes se dibujan (se guarda en las opciones).</summary>
        static void AskSides()
        {
            var o = AppSettings.Current.Tracks;
            string def = o.Sides == BordesVial.Izquierdo ? "Izquierdo" : o.Sides == BordesVial.Derecho ? "Derecho" : o.Sides == BordesVial.MasCercano ? "Cercano" : "Ambos";
            var k = Prompts.Keyword("Bordes a dibujar (izquierdo y derecho según el sentido de avance; cercano = el más próximo a los puntos que marque)", def, "Ambos", "Izquierdo", "Derecho", "Cercano");
            if (k == null) return;
            o.Sides = k == "Izquierdo" ? BordesVial.Izquierdo : k == "Derecho" ? BordesVial.Derecho : k == "Cercano" ? BordesVial.MasCercano : BordesVial.Ambos;
            AppSettings.Save();
            CadUtil.Msg("Se dibujará " + (o.Sides == BordesVial.Ambos ? "ambos bordes" : SidesText(o.Sides)) + ".");
        }

        static int DrawPieces(Transaction tr, Database db, TrackAnalyzer ta, List<XYZ> axis, TrackSettings o, IList<XYZ> clicks = null)
        {
            var pieces = TrackService.NewPieces(tr, db, axis, o, out double removed);
            if (removed > 1)
                CadUtil.Msg(string.Format("Se omiten {0:F0} m que repiten una pista ya recorrida o dibujada.", removed));
            if (pieces.Count == 0) { CadUtil.Msg("Todo el recorrido estaba ya delineado."); return 0; }
            foreach (var piece in pieces)
            {
                var e = ta.Edges(piece, o.Recenter);
                if (o.ClassifySurface) ta.ClassifySurface(e);
                TrackService.Draw(tr, db, e, o, clicks);
                Report(e);
            }
            return pieces.Count;
        }

        static void Report(TrackEdges e)
        {
            string firme = e.Paved == null ? "" : e.Paved == true ? "; firme asfaltado (gris)" : "; firme de tierra";
            CadUtil.Msg(string.Format("Vial de {0:F1} m, ancho medio {1:F1} m; bordes encontrados en el {2:P0} de los perfiles{3}{4}{5}.",
                RasterOps.Length(e.Axis), e.MeanWidth, e.Detected, firme,
                TrackService.LastSnapped > 0 ? "; " + TrackService.LastSnapped + " extremos unidos a bordes existentes" : "",
                e.Detected < 0.6 ? " (donde no se encuentran se usa el ancho por defecto: revise)" : ""));
        }

        [CommandMethod("ITCP", "ITPISTABORDES", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void EdgesFromAxes()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var surf = Prompts.CurrentSurface(db);
                if (surf == null) return;
                if (!EditOptions()) return;
                var ids = Prompts.Select("Seleccione los ejes de los viales (polilíneas, líneas, arcos): ", Prompts.CurveTypes);
                if (ids == null || ids.Length == 0) return;
                var o = AppSettings.Current.Tracks;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = 0;
                    foreach (var id in ids)
                    {
                        var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
                        var axis = CadUtil.CurveVertices(c, 1.0).Select(p => new XYZ(p.X, p.Y, 0)).ToList();
                        if (axis.Count < 2) continue;
                        var ta = TrackService.Analyzer(tr, db, surf, o, axis[axis.Count / 2], out _);
                        n += DrawPieces(tr, db, ta, axis, o);
                    }
                    tr.Commit();
                    CadUtil.Msg(n + " viales delineados.");
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPISTADETECTAR", CommandFlags.Modal)]
        public void Detect()
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            try
            {
                var surf = Prompts.CurrentSurface(db);
                if (surf == null) return;
                if (!EditOptions()) return;
                var k = Prompts.Keyword("Ámbito de la detección", "Zona", "Zona", "Todo");
                if (k == null) return;
                List<XYZ> zone = null;
                if (k == "Zona")
                {
                    zone = Prompts.PickZone(doc.Editor, db);
                    if (zone == null) return;
                }
                var o = AppSettings.Current.Tracks;
                CadUtil.Msg("Buscando pistas...");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var b = zone != null ? zone : new List<XYZ> { new XYZ((surf.Bounds.MinX + surf.Bounds.MaxX) / 2, (surf.Bounds.MinY + surf.Bounds.MaxY) / 2, 0) };
                    var center = new XYZ(b.Average(p => p.X), b.Average(p => p.Y), 0);
                    var ta = TrackService.Analyzer(tr, db, surf, o, center, out string imageName);
                    var tracks = ta.Detect(zone);
                    foreach (var t in tracks)
                    {
                        var pieces = TrackService.NewPieces(tr, db, t.Axis, o, out double removed);
                        if (removed < 1) { if (o.ClassifySurface) ta.ClassifySurface(t); TrackService.Draw(tr, db, t, o); }
                        else foreach (var piece in pieces)
                        {
                            var pe = ta.Edges(piece, false);
                            if (o.ClassifySurface) ta.ClassifySurface(pe);
                            TrackService.Draw(tr, db, pe, o);
                        }
                    }
                    tr.Commit();
                    CadUtil.Msg(string.Format("{0} pistas detectadas, {1:F0} m en total{2}. Revise el resultado: la detección automática no encuentra pistas en terreno llano y puede marcar bermas.",
                        tracks.Count, tracks.Sum(t => RasterOps.Length(t.Axis)), imageName != null ? " (bordes con la ortofoto " + imageName + ")" : ""));
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }
    }
}
