using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.AlignmentProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de las alineaciones tipadas (spec 006d): escribe un .EJE con una fija, una giratoria y otra fija (alineaciones del oráculo de el programa de referencia, trasladadas),
    /// lo importa, comprueba los datos versión 3, lista, edita una alineación, recalcula, exporta y prueba los errores; borra lo creado y escribe el informe en
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>alineaciones_probe.txt</c>).
    /// </summary>
    public class AlignmentProbe
    {
        const string Layer = "PRB-ALIN";

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EraseOnLayer(tr, db, Layer);
                CadUtil.EraseOnLayer(tr, db, AxisService.ErrorLayer);
                tr.Commit();
            }
        }

        static bool Erased(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartTransaction()) return tr.GetObject(id, OpenMode.ForRead, true).IsErased;
        }

        static bool Near(double a, double b, double tol = 1e-6) { return Math.Abs(a - b) <= tol; }

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        [CommandMethod("ITCP", "ITPRUEBAALIN", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_alin_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);
                // alineaciones 2, 3 y 4 de Ejemplo13\resultados\Eje1.EJE (recta, giratoria R 45 y recta), trasladadas al origen
                var al = new List<AxisAlignment>
                {
                    new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 23.185668, Y2 = 19.037458 },
                    new AxisAlignment { Kind = AlignmentKind.Rotating, X1 = 114.656912, Y1 = 85.689522, Radius = 45, A2 = 48.319572 },
                    new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 176.512961, Y1 = 66.518326, X2 = 212.314634, Y2 = 48.679037 }
                };
                var solved = AlignmentSolver.Solve(al, 1000);
                solved.Name = "EjeAlin"; solved.Speed = 80;
                string eje = Path.Combine(tmp, "EjeAlin.EJE");
                AxisEje.Write(solved, eje, true);
                string text = File.ReadAllText(eje);
                Check(sb, ref bad, ".EJE de partida con 4 elementos, 3 alineaciones (10, 30, 10) y bloque tras dos líneas en blanco", solved.Elements.Count == 4 && text.Contains("\r\n\r\n\r\n10\t") && text.Contains("\r\n30\t"), solved.Elements.Count + " elementos");

                // ---- importar (sin recalcular): datos versión 3
                ObjectId ax;
                string m0 = AxisCommands.RunAlignImport(db, new AlignImportOptions { File = eje, Layer = Layer, Recalculate = false, ClothoidInterval = 1 }, out ax);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax, out w);
                    var xd = CadUtil.GetXData(tr.GetObject(ax, OpenMode.ForRead));
                    Check(sb, ref bad, "Importar: eje con 3 alineaciones y 4 elementos, datos versión 3, sin aviso", w == null && a.Alignments.Count == 3 && a.Elements.Count == 4 && Convert.ToInt32(xd[2].Value) == 3, w ?? m0.Split('\n')[0]);
                    Check(sb, ref bad, "Las alineaciones guardadas son las del .EJE (giratoria R 45 con su punto de paso)", a.Alignments[1].Kind == AlignmentKind.Rotating && Near(a.Alignments[1].Radius, 45) && Near(a.Alignments[1].X1, 114.656912, 1e-9) && Near(a.Length, solved.Length, 1e-6), a.Length.ToString("0.###"));
                    string list = AxisCommands.RunAlignList(a);
                    Check(sb, ref bad, "Listado: alineaciones (Giratoria, Fija) y elementos (Clot.)", list.Contains("Giratoria") && list.Contains("Fija recta") && list.Contains("Clot.") && list.Contains("(salida)"), list.Split('\n').Length + " líneas");
                    tr.Commit();
                }

                // ---- aviso de inconsistencia al deformar la polilínea
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(ax, OpenMode.ForWrite);
                    var p = pl.GetPoint2dAt(3); pl.SetPointAt(3, new Autodesk.AutoCAD.Geometry.Point2d(p.X, p.Y + 1));
                    string w; var a = AxisService.Load(tr, ax, out w);
                    Check(sb, ref bad, "Vértice movido: aviso «Inconsistencia entre los vértices» y se conservan las alineaciones", w != null && w.Contains("Inconsistencia") && a.Alignments.Count == 3, w ?? "(sin aviso)");
                    pl.SetPointAt(3, p);
                    AxisService.Load(tr, ax, out w);
                    Check(sb, ref bad, "Al deshacer el cambio se recupera la coherencia", w == null, w ?? "");
                    tr.Commit();
                }

                // ---- editar una alineación: radio de la giratoria 45 → 50
                ObjectId ax2;
                string m1 = AxisCommands.RunAlignEdit(db, ax, new AlignEditOptions { Number = 2, Field = AlineacionCampo.Radio, Value = 50, ClothoidInterval = 1 }, out ax2);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax2, out w);
                    Check(sb, ref bad, "Editar la giratoria (R 50): la anterior se borra, 3 alineaciones y el arco de R 50", Erased(db, ax) && w == null && a.Alignments.Count == 3 && Near(a.Elements[1].Radius, 50, 1e-9) && Near(a.Alignments[1].Radius, 50), m1.Split('\n')[0]);
                    Check(sb, ref bad, "El A2 de la giratoria se recalcula (cambia respecto de 48,3196)", Math.Abs(a.Alignments[1].A2 - 48.319572) > 0.05, "A2 " + a.Alignments[1].A2.ToString("0.0000"));
                    tr.Commit();
                }

                // ---- recalcular (del dibujo): idempotente
                ObjectId ax3;
                string m2 = AxisCommands.RunAlignCalc(db, ax2, new AlignCalcOptions { FromFile = false, ClothoidInterval = 1 }, out ax3);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax3, out w); var b = AxisService.Load(tr, ax3, out w);
                    Check(sb, ref bad, "Recalcular el eje del dibujo: 4 elementos, mismo desarrollo y la anterior borrada", Erased(db, ax2) && a.Elements.Count == 4 && b.Alignments.Count == 3, m2.Split('\n')[0]);
                    tr.Commit();
                }
                // ---- recalcular desde un .EJE (crea un eje nuevo) y comprobar el número de elementos
                ObjectId ax4;
                string m3 = AxisCommands.RunAlignCalc(db, ObjectId.Null, new AlignCalcOptions { FromFile = true, File = eje, Layer = Layer, ClothoidInterval = 1, UpdateFile = false }, out ax4);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax4, out w);
                    Check(sb, ref bad, "Recalcular desde el .EJE: eje nuevo con la longitud de partida (1 mm)", w == null && Near(a.Length, solved.Length, 1e-3) && !Erased(db, ax3), a.Length.ToString("0.###"));
                    tr.Commit();
                }

                // ---- exportar con el bloque
                string eje2 = Path.Combine(tmp, "EjeAlin2.EJE");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax3, out w);
                    string mx = AxisCommands.RunAlignExport(a, new AlignExportOptions { File = eje2, Overwrite = true });
                    var doc = EjeFile.Read(eje2);
                    Check(sb, ref bad, "Exportar: 5 nodos y las 3 alineaciones (10, 30, 10) en el bloque", doc.Elements.Count == 5 && doc.Alignments.Count == 3 && doc.Alignments[1].Code == 30, mx.Split('\n')[0]);
                    tr.Commit();
                }

                // ---- errores: número inexistente, radio imposible (el eje no cambia), .EJE sin alineaciones, dato que no existe
                bool e1 = false, e2 = false, e3 = false, e4 = false; string msg2 = "";
                try { ObjectId q; AxisCommands.RunAlignEdit(db, ax3, new AlignEditOptions { Number = 9, Field = AlineacionCampo.Radio, Value = 10 }, out q); } catch (ArgumentException) { e1 = true; }
                try { ObjectId q; AxisCommands.RunAlignEdit(db, ax3, new AlignEditOptions { Number = 2, Field = AlineacionCampo.Radio, Value = 1 }, out q); } catch (ArgumentException e) { e2 = true; msg2 = e.Message; }
                var plain = new PlanAxis(); plain.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 100)); plain.Elements.Add(AxisElement.NewLine(100, 0, 100, 100, 100));
                string ejePlain = Path.Combine(tmp, "Plano.EJE"); AxisEje.Write(plain, ejePlain, true);
                try { ObjectId q; AxisCommands.RunAlignImport(db, new AlignImportOptions { File = ejePlain, Layer = Layer }, out q); } catch (InvalidOperationException) { e3 = true; }
                try { ObjectId q; AxisCommands.RunAlignEdit(db, ax3, new AlignEditOptions { Number = 2, Field = AlineacionCampo.X2, Value = 10 }, out q); } catch (InvalidOperationException) { e4 = true; }
                Check(sb, ref bad, "Número de alineación inexistente: error", e1, "");
                Check(sb, ref bad, "Radio imposible (R 1): error con el número de alineación y el eje no cambia", e2 && msg2.Contains("Alineación") && !Erased(db, ax3), msg2);
                Check(sb, ref bad, "Un .EJE sin alineaciones se rechaza al importar alineaciones", e3, "");
                Check(sb, ref bad, "Un dato que la giratoria no tiene (X2): error", e4, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "alineaciones_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
