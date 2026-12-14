using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.StakeProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las bases y el replanteo de la spec 027a (<c>ITPRUEBAREP</c>): con el eje de Ejemplo10 y las bases de el programa de referencia (<c>ITCP_PRUEBAS25\replanteo_027</c>) ejerce las mismas rutinas
    /// que los comandos: bases (importar, exportar, listar, editar, cota, borrar, desde eje, desde puntos y puntos desde bases) con el bloque BASE y sus atributos, y los cuatro replanteos con sus
    /// salidas; comprueba los mensajes de error y la vista previa (PNG). El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>rep_probe.txt</c>).
    /// </summary>
    public class StakeProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Attr(Transaction tr, StakeBaseRef r, string tag)
        {
            var br = (BlockReference)tr.GetObject(r.Id, OpenMode.ForRead);
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                if (string.Equals(ar.Tag, tag, StringComparison.OrdinalIgnoreCase)) return ar.TextString;
            }
            return null;
        }

        [CommandMethod("ITCP", "ITPRUEBAREP", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "replanteo_027");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_rep_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                if (src == null || !File.Exists(Path.Combine(src, "firme.EJE")) || !File.Exists(Path.Combine(src, "bases1.BSE")) || !File.Exists(Path.Combine(src, "pkd1.PKD"))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo10 en ITCP_PRUEBAS25\\replanteo_027."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string f in new[] { "firme.EJE", "bases1.BSE", "pkd1.PKD" }) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f));
                string eje = Path.Combine(tmp, "firme.EJE"), bse = Path.Combine(tmp, "bases1.BSE"), pkd = Path.Combine(tmp, "pkd1.PKD");

                // dibujo limpio de bases y puntos de otras pruebas
                if (StakeCommon.ReadBases().Count > 0) StakeBaseCommands.Delete(null);

                // 1. Importar el .BSE de el programa de referencia
                string m = StakeBaseCommands.Import(bse);
                var all = StakeCommon.ReadBases();
                Check(sb, ref bad, "Importar bases1.BSE: 4 bases BR1…BR4", all.Count == 4 && StakeOut.OrderByName(all.Select(r => r.Base)).Select(b => b.Name).SequenceEqual(new[] { "BR1", "BR2", "BR3", "BR4" }), m.Replace("\n", " "));
                var br1 = all.First(r => r.Base.Name == "BR1");
                var db = CadUtil.Doc.Database;
                string layer, blk, cota, ana, com, nom;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var b = (BlockReference)tr.GetObject(br1.Id, OpenMode.ForRead);
                    layer = b.Layer; blk = ((BlockTableRecord)tr.GetObject(b.DynamicBlockTableRecord.IsNull ? b.BlockTableRecord : b.DynamicBlockTableRecord, OpenMode.ForRead)).Name;
                    nom = Attr(tr, br1, "NOMBRE"); cota = Attr(tr, br1, "COTA"); ana = Attr(tr, br1, "ANAMORF"); com = Attr(tr, br1, "COMENT");
                    tr.Commit();
                }
                Check(sb, ref bad, "El bloque es BASE en la capa TOPO-BASES con los atributos de el programa de referencia", blk == "BASE" && layer == "TOPO-BASES" && nom == "BR1" && cota == "50.00" && ana == "1.00000000" && com == "PK100,-5", blk + " " + layer + " " + nom + " " + cota + " " + ana + " " + com);
                Check(sb, ref bad, "La base se dibuja a su cota (3D)", Math.Abs(br1.Base.Z - 50) < 1e-9 && Math.Abs(br1.Base.X - 335139.421) < 1e-6 && Math.Abs(br1.Base.Y - 4084662.823) < 1e-6, br1.Base.X.ToString(Inv) + " " + br1.Base.Y.ToString(Inv) + " " + br1.Base.Z.ToString(Inv));
                string m2 = StakeBaseCommands.Import(bse);
                Check(sb, ref bad, "Importar otra vez no repite ninguna", StakeCommon.ReadBases().Count == 4 && m2.Contains("No se ha importado ninguna"), m2.Replace("\n", " "));

                // 2. Exportar: idéntico al de el programa de referencia
                string outBse = Path.Combine(tmp, "salida.BSE");
                StakeBaseCommands.Export(outBse);
                Check(sb, ref bad, "Exportar da un .BSE idéntico al de el programa de referencia", File.ReadAllBytes(outBse).SequenceEqual(File.ReadAllBytes(bse)), "");

                // 3. Listar
                var lt = StakeBaseCommands.BasesTable();
                Check(sb, ref bad, "Listar: 4 filas y 6 columnas", lt.Rows.Count == 4 && lt.Columns.Count == 6 && (string)lt.Rows[0][0] == "BR1", "");

                // 4. Editar, cota y borrar
                var br2 = StakeCommon.ReadBases().First(r => r.Base.Name == "BR2");
                var nb = br2.Base.Clone(); nb.Name = "ESTA2"; nb.Code = "EDITADA"; nb.Z = 123.456; nb.Scale = 2;
                StakeBaseCommands.Edit(br2.Id, nb);
                var ed = StakeCommon.ReadBases().First(r => r.Id == br2.Id);
                string cotaEd, anaEd;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { cotaEd = Attr(tr, ed, "COTA"); anaEd = Attr(tr, ed, "ANAMORF"); tr.Commit(); }
                Check(sb, ref bad, "Editar: nombre, código, cota y anamorfosis cambian en el bloque", ed.Base.Name == "ESTA2" && ed.Base.Code == "EDITADA" && Math.Abs(ed.Base.Z - 123.456) < 1e-9 && ed.Base.Scale == 2 && cotaEd == "123.46" && anaEd == "2.00000000", cotaEd + " " + anaEd);
                bool dupName = false, dupPos = false;
                try { var x = ed.Base.Clone(); x.Name = "BR1"; StakeBaseCommands.Edit(ed.Id, x); } catch (InvalidOperationException ex) { dupName = ex.Message.Contains("Base existente"); }
                try { var x = ed.Base.Clone(); x.X = br1.Base.X; x.Y = br1.Base.Y; StakeBaseCommands.Edit(ed.Id, x); } catch (InvalidOperationException ex) { dupPos = ex.Message.Contains("Base existente"); }
                Check(sb, ref bad, "Editar rechaza un nombre o una posición repetidos", dupName && dupPos, "");
                StakeBaseCommands.ChangeZ(null, 1.5, TipoCotaBase.Relativa);
                var z1 = StakeCommon.ReadBases().First(r => r.Base.Name == "BR1").Base.Z;
                Check(sb, ref bad, "Cota relativa: +1,5 en todas las bases", Math.Abs(z1 - 51.5) < 1e-9, z1.ToString(Inv));
                StakeBaseCommands.ChangeZ(new[] { br1.Id }, 10, TipoCotaBase.Absoluta);
                Check(sb, ref bad, "Cota absoluta de una base", Math.Abs(StakeCommon.ReadBases().First(r => r.Base.Name == "BR1").Base.Z - 10) < 1e-9, "");
                string del = StakeBaseCommands.Delete(new[] { br1.Id });
                Check(sb, ref bad, "Borrar una base", StakeCommon.ReadBases().Count == 3 && del.Contains("1 base"), del);
                StakeBaseCommands.Delete(null);
                Check(sb, ref bad, "Borrar todas", StakeCommon.ReadBases().Count == 0, "");
                bool e0 = false;
                try { StakeBaseCommands.Delete(null); } catch (InvalidOperationException ex) { e0 = ex.Message.Contains("No hay bases"); }
                Check(sb, ref bad, "Sin bases: «No hay bases definidas»", e0, "");

                // 5. Crear desde el eje: las del oráculo (una fuera del eje con aviso) y el .BSE idéntico
                string m3 = StakeBaseCommands.CreateFromAxis(new BaseAxisCadOptions { AxisFile = eje, FirstNumber = 1, Offset = -5, PkZ = "100 50; 8 250.5; 60 0; 495.2 70; 900 1" });
                string fromAxis = Path.Combine(tmp, "desde_eje.BSE");
                StakeBaseCommands.Export(fromAxis);
                Check(sb, ref bad, "Crear desde el eje: 4 bases idénticas a las de el programa de referencia y aviso del PK 900", StakeCommon.ReadBases().Count == 4 && File.ReadAllBytes(fromAxis).SequenceEqual(File.ReadAllBytes(bse)) && m3.Contains("no pertenece al eje"), m3.Replace("\n", " "));

                // 6. Puntos desde bases y bases desde puntos
                string m4 = StakeBaseCommands.CreatePointsFromBases();
                string m5 = StakeBaseCommands.CreatePointsFromBases();
                Check(sb, ref bad, "Puntos desde bases: 4 y a la segunda ninguno", m4.StartsWith("4 puntos") && m5.StartsWith("0 puntos"), m4 + " / " + m5);
                var pts = StakeCommon.CollectPoints(FuentePuntos.Dibujo, "");
                Check(sb, ref bad, "Los puntos tienen el nombre y el código de la base", pts.Count == 4 && pts.Any(p => p.Name == "BR1" && p.Code == "PK100,-5" && Math.Abs(p.Z - 50) < 1e-9), pts.Count + " puntos");
                string m6 = StakeBaseCommands.CreateFromPoints(pts);
                Check(sb, ref bad, "Bases desde esos puntos: todas repetidas, ninguna nueva", StakeCommon.ReadBases().Count == 4 && m6.Contains("No se ha creado ninguna") && m6.Contains("4 puntos repetidos"), m6.Replace("\n", " "));

                // 7. Los cuatro replanteos
                string txt = Path.Combine(tmp, "rep_eje.txt"), csv = Path.Combine(tmp, "rep_eje.csv"), pun = Path.Combine(tmp, "rep_eje.pun");
                StakeTable t;
                string r1 = StakeoutCommands.RunAxis(new StakeAxisCadOptions { AxisFile = eje, StationName = "BR1", ReferenceName = "BR2", PkStart = 100, PkEnd = 120, Interval = 10, Offset = 5, Side = LadoReplanteo.Ambos, OutputFile = txt }, out t);
                string oraculo = Path.Combine(src, "rep_eje_pol.txt");
                bool same = t.Rows.Count == 6 && File.Exists(txt);
                if (same && File.Exists(oraculo))
                {
                    var exp = File.ReadAllLines(oraculo).Where(l => l.Trim().Length > 0).ToArray();
                    var got = File.ReadAllLines(txt);
                    for (int i = 1; i < exp.Length && same; i++)
                    {
                        var a = exp[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var b = got[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int k = 0; k < 7 && same; k++) same = Math.Abs(double.Parse(a[k], Inv) - double.Parse(b[k], Inv)) < (k == 5 ? 0.005 : 0.0011);
                    }
                }
                Check(sb, ref bad, "Puntos del eje (polar, BR1 y BR2, ambos lados): 6 filas como las de el programa de referencia", same && r1.Contains("Estación BR1"), r1.Replace("\n", " ").Substring(0, Math.Min(160, r1.Replace("\n", " ").Length)));
                StakeoutCommands.RunAxis(new StakeAxisCadOptions { AxisFile = eje, StationName = "BR1", ReferenceName = "BR2", Method = MetodoReplanteo.CeroReciproco, PkStart = 100, PkEnd = 110, Interval = 10, Offset = 5, Side = LadoReplanteo.Ambos, OutputFile = csv }, out t);
                Check(sb, ref bad, "Cero recíproco: cabecera C.H en el CSV", File.ReadAllText(csv).Contains("C.H 160.80") && File.ReadAllText(csv).Contains("C.H 1 (g)"), "");
                StakeoutCommands.RunAxis(new StakeAxisCadOptions { AxisFile = eje, Singular = true, Interval = 10, OutputFile = pun }, out t);
                Check(sb, ref bad, "Sin bases y con singulares: 67 filas, 15 con *", t.Rows.Count == 67 && t.Rows.Count(r => r.Singular) == 15 && !t.HasFrame, t.Rows.Count + " filas");
                StakeoutCommands.RunAxis(new StakeAxisCadOptions { AxisFile = eje, StationName = "BR1", Unit = UnidadAzimut.Grados, PkStart = 100, PkEnd = 110, Offset = 5 }, out t);
                Check(sb, ref bad, "Azimut en grados decimales", Math.Abs(t.Rows[0].Reading.Az1 * 0.9 - Staking.Convert(t.Rows[0].Reading.Az1, AngleUnit.Degrees)) < 1e-12 && t.Unit == AngleUnit.Degrees, "");
                string outPkd = Path.Combine(tmp, "pkd.txt");
                StakeoutCommands.RunPkDesp(new StakePkDespCadOptions { AxisFile = eje, PkdFile = pkd, Pairs = "300 4", OutputFile = outPkd }, out t);
                Check(sb, ref bad, "PK y desplazamiento: el .PKD y las parejas escritas (6 filas, el PK 600 con aviso)", t.Rows.Count == 6 && t.Warnings.Count == 1 && File.ReadAllLines(outPkd).Length == 6, t.Rows.Count + " filas");
                StakeoutCommands.RunPoints(new StakePointsCadOptions { Source = FuentePuntos.Dibujo, StationName = "BR3" }, out t);
                Check(sb, ref bad, "Replanteo de puntos del dibujo con estación BR3", t.Rows.Count == 4 && t.Rows.Any(r => r.Code == "BR1,PK100,-5" && r.Reading != null && Math.Abs(r.Reading.Dist1 - 42.368) < 0.002), t.Rows.Count + " filas");
                StakeoutCommands.RunPointsAxis(new StakePointsAxisCadOptions { AxisFile = eje, Source = FuentePuntos.Dibujo, StationName = "BR3" }, out t);
                Check(sb, ref bad, "Puntos respecto al eje: PK 8, 60, 100 y 495,2 con desplazamiento −5", t.Rows.Count == 4 && Math.Abs(t.Rows[0].Pk - 8) < 0.002 && Math.Abs(t.Rows[3].Pk - 495.2) < 0.002 && t.Rows.All(r => Math.Abs(r.Offset + 5) < 0.002), "");
                string filePts = Path.Combine(tmp, "pts.PUN");
                File.WriteAllText(filePts, "1 335139.421 4084662.823 50\r\n2 335000 4084000 3\r\n");
                StakeoutCommands.RunPointsAxis(new StakePointsAxisCadOptions { AxisFile = eje, Source = FuentePuntos.Fichero, PointsFile = filePts }, out t);
                Check(sb, ref bad, "Puntos de un fichero respecto al eje: el que no proyecta se omite con aviso", t.Rows.Count == 1 && t.Warnings.Count == 1, t.Rows.Count + " filas, " + t.Warnings.Count + " avisos");

                // 8. Errores
                bool x1 = false, x2 = false, x3 = false, x4 = false;
                try { StakeoutCommands.RunPoints(new StakePointsCadOptions { Source = FuentePuntos.Dibujo, StationName = "NOEXISTE" }, out t); } catch (InvalidOperationException ex) { x1 = ex.Message.Contains("no existe"); }
                try { StakeoutCommands.RunPoints(new StakePointsCadOptions { Source = FuentePuntos.Dibujo, Method = MetodoReplanteo.Biseccion }, out t); } catch (InvalidOperationException ex) { x2 = ex.Message.Contains("base estación"); }
                try { StakeoutCommands.RunAxis(new StakeAxisCadOptions { AxisFile = eje, Interval = 0 }, out t); } catch (ArgumentException ex) { x3 = ex.Message.Contains("Intervalo"); }
                try { StakeoutCommands.RunPkDesp(new StakePkDespCadOptions { AxisFile = eje }, out t); } catch (FormatException ex) { x4 = ex.Message.Contains("PKD"); }
                Check(sb, ref bad, "Errores: base inexistente, bisección sin estación, intervalo 0 y sin parejas", x1 && x2 && x3 && x4, x1 + " " + x2 + " " + x3 + " " + x4);

                // 9. Ajustes, vista previa y tabla de comandos
                var st = AppSettings.Current.Replanteo;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección Replanteo se copia", st != null && copy.Axis != null && copy.Draw.Layer == st.Draw.Layer, "");
                bool okp = true;
                foreach (var ty in new[] { typeof(StakeAxisCadOptions), typeof(StakePkDespCadOptions), typeof(StakePointsCadOptions), typeof(StakePointsAxisCadOptions), typeof(BaseAxisCadOptions), typeof(BaseFileCadOptions), typeof(BaseCotaCadOptions), typeof(BaseEditCadOptions), typeof(StakeDrawOptions) })
                {
                    string png = Path.Combine(outDir, "rep_preview_" + ty.Name + ".png");
                    try
                    {
                        var pv = Previews.For(ty);
                        if (pv == null) { okp = false; sb.AppendLine("  sin vista previa: " + ty.Name); continue; }
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            var o = Activator.CreateInstance(ty);
                            if (o is StakeBasesOptions) { var bo = (StakeBasesOptions)o; bo.StationName = "BR1"; bo.ReferenceName = "BR2"; bo.Method = MetodoReplanteo.CeroReciproco; }
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), o);
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp &= File.Exists(png);
                    }
                    catch (System.Exception ex) { okp = false; sb.AppendLine("  " + ty.Name + ": " + ex.Message); }
                }
                Check(sb, ref bad, "Vista previa de las nueve clases de opciones", okp, outDir);
                var cmds = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
                Check(sb, ref bad, "Los 14 comandos están en la tabla de comandos del menú", new[] { "ITBASEINSERTAR", "ITBASEEJE", "ITBASEPUNTOS", "ITBASEAPUNTOS", "ITBASEIMPORTAR", "ITBASEEXPORTAR", "ITBASELISTAR", "ITBASEEDITAR", "ITBASECOTA", "ITBASEBORRAR", "ITREPEJE", "ITREPPKDESP", "ITREPPUNTOS", "ITREPPUNTOSEJE" }.All(c => cmds.Contains(c)), "");

                // limpieza: bases y puntos de la prueba
                try { StakeBaseCommands.Delete(null); } catch { }
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "rep_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
