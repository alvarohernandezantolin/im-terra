using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.CodeCommands))]

namespace IMTerra.Commands
{
    /// <summary>Dibujo a partir de códigos de punto (spec 010): líneas, cierres, arcos y bloques según la BDC de el programa de referencia.</summary>
    public class CodeCommands
    {
        [CommandMethod("ITCP", "ITPUNCOD", CommandFlags.Modal)]
        public void DrawByCodes()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                var o = s.Codes;
                if (!OptionsForm.Edit("Dibujar a partir de códigos", ref o, "Dibuja líneas, cierres, arcos y bloques a partir de los códigos de los puntos de IM-Terra y de la BDC de el programa de referencia: ' I' abre una línea, ' F' la termina, ' C' la cierra y CI, CC y CF hacen un arco.")) return;
                s.Codes = o;
                AppSettings.Save();

                var pts = new List<PointRecord>();
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (ObjectId id in PointService.AllPointIds(tr, db))
                    {
                        var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                        if (br != null && PointService.IsPoint(tr, br)) pts.Add(PointService.Read(tr, br));
                    }
                    tr.Commit();
                }
                if (pts.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo: impórtelos con ITPUNIMP."); return; }
                DrawFromPoints(db, pts, o);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>
        /// Dibuja por códigos los puntos dados: lee la BDC, prepara el plan en el núcleo, garantiza tipos de línea y bloques, borra lo anterior de las
        /// capas (si se pide) y dibuja líneas y símbolos; al final cuenta lo hecho y lo que no se pudo dibujar. Lo usan <c>ITPUNCOD</c> e <c>ITPUNIMP</c>.
        /// </summary>
        public static CodeDrawResult DrawFromPoints(Database db, IList<PointRecord> pts, CodeOptions o)
        {
            var result = new CodeDrawResult();
            string dataDir = Path.GetDirectoryName(AppSettings.FilePath);
            var roots = BdcLocator.Defaultel programa de referenciaRoots();
            var langs = BdcLocator.DefaultLanguages();

            var loc = BdcLocator.Resolve(o.BdcPath, roots, langs, dataDir);
            foreach (string w in loc.Warnings) CadUtil.Msg(w);
            if (loc.Source == BdcSource.None) { CadUtil.Msg(loc.Error ?? "No hay BDC."); return result; }
            if (loc.Created) CadUtil.Msg("Se ha creado una BDC de ejemplo en " + loc.Path + ": edítela o indique la suya en las opciones.");
            var bdc = BdcFile.Read(loc.Path);
            foreach (var i in bdc.Issues.Take(10)) CadUtil.Msg("BDC " + i);
            if (bdc.Issues.Count > 10) CadUtil.Msg("... y " + (bdc.Issues.Count - 10) + " avisos más de la BDC.");
            if (bdc.Entries.Count == 0) { CadUtil.Msg("La BDC " + loc.Path + " no tiene ningún código."); return result; }

            var plan = CodePlanner.Build(pts, bdc.Entries, o.ToPlanOptions());
            result.Warnings.AddRange(plan.Report.Warnings);

            // Tipos de línea y bloques, antes de la transacción de dibujo
            var linetypes = CodeDrawService.ResolveLinetypes(db, plan.Lines.Select(l => l.Entry.Element), result.Warnings);
            var folders = BlockLocator.Folders(o.BlocksFolder, roots, langs);
            var blocks = CodeDrawService.ResolveBlocks(db, plan.Symbols, folders, result.Warnings);

            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (o.EraseLayers) CodeDrawService.EraseLayers(tr, db, plan.Layers, result);
                CodeDrawService.DrawLines(tr, db, plan.Lines, linetypes, result);
                CodeDrawService.DrawSymbols(tr, db, plan.Symbols, blocks, result);
                tr.Commit();
            }

            var r = plan.Report;
            CadUtil.Msg(string.Format("Dibujo por códigos ({0}): {1} líneas ({2} cerradas, {3} arcos) y {4} bloques de {5} puntos{6}.",
                Path.GetFileName(loc.Path), result.Lines, r.ClosedLines, r.Arcs, result.Symbols, r.PointsSelected,
                o.EraseLayers ? "; " + result.Erased + " entidades anteriores borradas" : ""));
            if (r.Excluded > 0) CadUtil.Msg(r.Excluded + " puntos fuera del rango o de los conjuntos elegidos.");
            if (r.DiscardedLines > 0) CadUtil.Msg(r.DiscardedLines + " líneas de un solo punto no se dibujan.");
            foreach (var u in r.Unknown.Take(15)) CadUtil.Msg("Código sin definición en la BDC (no se dibuja): " + u.Code + " (" + u.Points + " puntos)");
            if (r.Unknown.Count > 15) CadUtil.Msg("... y " + (r.Unknown.Count - 15) + " códigos más sin definición.");
            foreach (var u in r.Unsupported.Take(10)) CadUtil.Msg("Tipo de fila de la BDC no admitido todavía (bloque de 2 o 3 puntos): " + u.Code + " (" + u.Points + " puntos)");
            foreach (string w in result.Warnings.Distinct().Take(20)) CadUtil.Msg(w);
            return result;
        }
    }
}
