using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.SuperProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para los peraltes y sobreanchos de la spec 028 (<c>ITPRUEBAPERAL</c>): con un eje con curvas generado desde una polilínea genera el .PER y el .SOB
    /// con tablas propias, los lista, edita e invierte con las mismas rutinas que los comandos, dibuja la vista previa a PNG, borra lo creado y escribe el informe
    /// en <c>ITCP_PRUEBA_SALIDA</c> (<c>peralte_probe.txt</c>).
    /// </summary>
    public class SuperProbe
    {
        const string ELayer = "PRB-PERAL-EJE";

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && e.Layer.StartsWith("PRB-PERAL", StringComparison.OrdinalIgnoreCase)) ids.Add(id);
                }
                foreach (var id in ids) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
        }

        [CommandMethod("ITCP", "ITPRUEBAPERAL", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_peral_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);
                // eje en L con una curva de R 300 insertada por ITEJE
                ObjectId eid;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CadUtil.EnsureLayer(tr, db, ELayer, 3);
                    var pl = new Polyline { Layer = ELayer };
                    pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(400, 0), 0, 0, 0);
                    pl.AddVertexAt(2, new Point2d(400, 300), 0, 0, 0);
                    eid = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), pl);
                    tr.Commit();
                }
                ObjectId axId;
                AxisCommands.RunConvert(db, eid, new AxisConvertOptions { Name = "EjePeral", StartPk = 0, InsertCurves = true, Radius = 300, KeepOriginal = false, Layer = ELayer }, out axId);

                string per = Path.Combine(tmp, "Prueba.PER"), sob = Path.Combine(tmp, "Prueba.SOB");
                string mp = SuperCommands.RunPeralGen(db, axId, new PeralGenOptions { Speed = 80, Bombeo = 2, OwnTable = "80 50 7; 80 300 7; 80 3000 2", OutputFile = per });
                var pd = PerFile.Read(per);
                Check(sb, ref bad, "Generar peralte: vértices con bombeo al principio y pleno de 7 % en la curva", pd.Rows.Count >= 6 && pd.Rows[0].Mark == "B" && pd.Rows.Any(r => Math.Abs(Math.Abs(r.Left) - 7) < 1e-9), mp.Split('\n')[0]);
                string ms = SuperCommands.RunSobGen(db, axId, new SobGenOptions { Speed = 80, OwnTable = "80 25 0.46; 80 100 0.12; 80 250 0.06", OutputFile = sob });
                var sd = SobFile.Read(sob);
                Check(sb, ref bad, "Generar sobreancho: vértices, 0 en los extremos y positivo en la curva", sd.Rows.Count >= 4 && sd.Rows[0].Left == 0 && sd.Rows.Any(r => r.Left > 0), ms.Split('\n')[0]);

                string lp = SuperCommands.RunPeralEdit(new PeralEditOptions { File = per, Operation = OperacionPeralte.Listar, Interval = 100 });
                Check(sb, ref bad, "Listar el peralte con intervalo de 100 m (interpolado)", lp.Contains("PK") && lp.Split('\n').Length >= 5, lp.Split('\n')[0]);
                string ls = SuperCommands.RunPeralEdit(new PeralEditOptions { File = per, Operation = OperacionPeralte.Listar });
                Check(sb, ref bad, "Listar los vértices del peralte", ls.Contains(pd.Rows.Count + " vértices"), ls.Split('\n')[0]);

                string before = File.ReadAllText(per);
                SuperCommands.RunPeralEdit(new PeralEditOptions { File = per, Operation = OperacionPeralte.Insertar, Pk = 1.5, Left = -2, Right = -1 });
                Check(sb, ref bad, "Insertar un vértice", PerFile.Read(per).Rows.Count == pd.Rows.Count + 1, "");
                SuperCommands.RunPeralEdit(new PeralEditOptions { File = per, Operation = OperacionPeralte.Borrar, Pk = 1.5 });
                Check(sb, ref bad, "Borrar el vértice: el fichero vuelve al original", File.ReadAllText(per) == before, "");
                bool dup = false; try { SuperCommands.RunPeralEdit(new PeralEditOptions { File = per, Operation = OperacionPeralte.Insertar, Pk = 0 }); } catch (ArgumentException) { dup = true; }
                Check(sb, ref bad, "Insertar en un PK que ya existe: error", dup, "");
                SuperCommands.RunPeralInvert(new PeralInvertOptions { File = per });
                SuperCommands.RunPeralInvert(new PeralInvertOptions { File = per });
                Check(sb, ref bad, "Invertir dos veces devuelve el original", File.ReadAllText(per) == before, "");
                SuperCommands.RunSobEdit(new SobEditOptions { File = sob, Operation = OperacionPeralte.Desplazar, NewStart = 1000 });
                Check(sb, ref bad, "Desplazar el PK inicial del .SOB", Math.Abs(SobFile.Read(sob).Rows[0].Pk - 1000) < 1e-9, "");

                foreach (bool sobPrev in new[] { false, true })
                {
                    string png = Path.Combine(outDir, "peralte_preview_" + (sobPrev ? "SOB" : "PER") + ".png");
                    bool okp = false;
                    try
                    {
                        var pv = Previews.For(sobPrev ? typeof(SobGenOptions) : typeof(PeralGenOptions));
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            object opt = sobPrev ? (object)new SobGenOptions() : new PeralGenOptions();
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), opt);
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(png);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa " + (sobPrev ? "del sobreancho" : "del peralte") + " dibujada", okp, png);
                }

                bool noTable = false; try { SuperCommands.RunPeralGen(db, axId, new PeralGenOptions { OutputFile = Path.Combine(tmp, "x.PER") }); } catch (InvalidOperationException) { noTable = true; }
                Check(sb, ref bad, "Sin tabla de peraltes: error", noTable, "");
                bool noSpeed = false; try { SuperCommands.RunSobGen(db, axId, new SobGenOptions { Speed = 60, OwnTable = "80 25 0.46", OutputFile = Path.Combine(tmp, "y.SOB") }); } catch (ArgumentException) { noSpeed = true; }
                Check(sb, ref bad, "Velocidad que no está en la tabla de sobreancho: error", noSpeed, "");
                bool noOver = false; try { SuperCommands.RunPeralGen(db, axId, new PeralGenOptions { OwnTable = "80 50 7; 80 300 7", OutputFile = per, Overwrite = false }); } catch (IOException) { noOver = true; }
                Check(sb, ref bad, "No sobrescribe un .PER existente", noOver, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "peralte_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
