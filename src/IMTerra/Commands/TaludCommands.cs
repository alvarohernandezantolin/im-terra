using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.TaludCommands))]

namespace IMTerra.Commands
{
    /// <summary>Líneas de rotura: Calcular Talud (spec 052).</summary>
    public class TaludCommands
    {
        static TaludSettings Cfg { get { return AppSettings.Current.LineasRotura.Talud; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is System.IO.IOException || ex is SurfaceException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string F(double v) { return v.ToString("0.###", CultureInfo.CurrentCulture); }

        /// <summary>Vértices a redondear de «1,3,4» (desde 1); vacío = todos. Devuelve un valor por vértice.</summary>
        internal static bool[] ParseRound(string text, int n)
        {
            var r = new bool[n];
            if (string.IsNullOrWhiteSpace(text)) { for (int i = 0; i < n; i++) r[i] = true; return r; }
            foreach (string part in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int v;
                if (!int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) throw new FormatException("«" + part.Trim() + "» no es un número de vértice.");
                if (v < 1 || v > n) throw new FormatException("La polilínea tiene " + n + " vértices: el vértice " + v + " no existe.");
                r[v - 1] = true;
            }
            return r;
        }

        /// <summary>Las opciones del cálculo con los taludes por tramo y la cota de partida aplicados a la polilínea.</summary>
        internal static ContactOptions Options(TaludSettings o, IList<XYZ> pts, bool closed, ContactSide side)
        {
            int segs = closed ? pts.Count : pts.Count - 1;
            var per = EarthworksService.ParsePerSide(o.PerSegment, segs);
            var cut = new double[segs]; var fill = new double[segs];
            for (int i = 0; i < segs; i++) { cut[i] = per[i] != null ? per[i].Cut : o.CutSlope; fill[i] = per[i] != null ? per[i].Fill : o.FillSlope; }
            var z = new List<XYZ>();
            foreach (var p in pts) z.Add(new XYZ(p.X, p.Y, o.OwnCota ? p.Z : o.Cota));
            return new ContactOptions
            {
                Points = z, Closed = closed, Side = side, CutSlopes = cut, FillSlopes = fill, UseCut = o.Ascending, UseFill = o.Descending,
                Round = o.Round ? ParseRound(o.RoundVertices, pts.Count) : null
            };
        }

        /// <summary>
        /// Calcula y dibuja el talud de la polilínea dada sobre la superficie actual (la ejecuta <c>ITROTTALUD</c> y la sonda) y devuelve el texto
        /// para la línea de comandos.
        /// </summary>
        internal static string Run(Database db, TaludSettings o, IList<XYZ> pts, bool closed, ContactSide side, out SlopeContactResult result)
        {
            string src, label;
            var tin = EarthworksService.LoadMesh(db, "", out src, out label).ToTin();
            var co = Options(o, pts, closed, side);
            var res = SlopeContact.Calculate(tin, co);
            result = res;
            var sb = new System.Text.StringBuilder();
            sb.Append("Calcular talud sobre «").Append(label).Append("».");
            foreach (string w in res.Warnings) sb.Append("\n  ** ").Append(w);
            if (res.Chains.Count == 0) return sb.ToString();
            int contacts, lines, combs;
            using (CadUtil.Doc.LockDocument()) TaludService.Draw(db, res, co, o, out contacts, out lines, out combs);
            sb.Append("\n  ").Append(contacts).Append(contacts == 1 ? " polilínea de contacto" : " polilíneas de contacto").Append(" (").Append(res.Chains.Sum(c => c.Count)).Append(" vértices) en ").Append(TaludService.ContactLayer).Append(".");
            if (o.DrawLines) sb.Append("\n  ").Append(lines).Append(" líneas de rotura en ").Append(TaludService.LinesLayer).Append(".");
            if (o.DrawCombs) sb.Append("\n  ").Append(combs).Append(" peines en ").Append(string.IsNullOrWhiteSpace(o.CombLayer) ? "SUP-TALUD-PEINES" : o.CombLayer.Trim()).Append(".");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITROTTALUD", CommandFlags.Modal)]
        public void TaludCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = SurfaceManager.Get(db);
                if (s == null) { CadUtil.Msg("** No hay superficie actual: use ITSUPACT."); return; }
                // un clic, como el programa de referencia
                var pe = new PromptEntityOptions("\nSeleccione una polilínea");
                pe.SetRejectMessage("\nTiene que ser una polilínea.");
                pe.AddAllowedClass(typeof(Polyline), true); pe.AddAllowedClass(typeof(Polyline2d), true); pe.AddAllowedClass(typeof(Polyline3d), true);
                var er = CadUtil.Ed.GetEntity(pe);
                if (er.Status != PromptStatus.OK) return;
                List<XYZ> pts; bool closed;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { pts = TaludService.ReadVertices(tr, er.ObjectId, out closed); tr.Commit(); }
                if (pts.Count < 2) { CadUtil.Msg("** La polilínea necesita al menos 2 vértices."); return; }
                var po = new PromptPointOptions("\nSeleccione punto exterior (dirección de los taludes)") { AllowNone = false };
                if (!closed) po.Keywords.Add("Ambos");
                var pr = CadUtil.Ed.GetPoint(po);
                if (pr.Status == PromptStatus.Cancel || (pr.Status != PromptStatus.OK && pr.Status != PromptStatus.Keyword)) return;
                ContactSide side;
                if (pr.Status == PromptStatus.Keyword) side = ContactSide.Both;
                else { var w = pr.Value.TransformBy(CadUtil.Ed.CurrentUserCoordinateSystem); side = TaludService.SideOf(pts, closed, w.X, w.Y); }
                var cotas = TaludService.TerrainCotas(s, pts, closed);
                if (cotas != null) CadUtil.Msg("Cotas del terreno bajo la polilínea: mínima " + F(cotas[0]) + ", media " + F(cotas[1]) + ", máxima " + F(cotas[2]) + ".");
                var o = Cfg;
                if (!OptionsForm.Edit("Calcular talud", ref o, "Calcula la polilínea de contacto de los taludes de una polilínea con la superficie actual: el talud ascendente donde el terreno queda por encima de la cota de partida y el descendente donde queda por debajo (relación horizontal/vertical). Opcionalmente dibuja las líneas de rotura entre la polilínea y el contacto y los peines. No cambia la superficie.")) return;
                AppSettings.Current.LineasRotura.Talud = o;
                SlopeContactResult res;
                CadUtil.Msg(Run(db, o, pts, closed, side, out res));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
