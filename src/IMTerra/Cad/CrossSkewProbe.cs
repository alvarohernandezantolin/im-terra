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

[assembly: CommandClass(typeof(IMTerra.Cad.CrossSkewProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para los perfiles transversales esviados de la spec 037a (<c>ITPRUEBAESV</c>): sobre Solera (<c>ITCP_EJEMPLOS</c>, por defecto
    /// <c>C:\REF25_Ejemplos\Ejemplo11</c>) obtiene los cortes del oráculo A a un <c>.TRE</c> con las mismas rutinas que el comando (por la tabla de grupos y por un
    /// <c>.TED</c>), los compara con el <c>.TRE</c> de el programa de referencia si está <c>ITCP_PRUEBAS25</c>, comprueba el respaldo, lista el fichero, lo dibuja con el rótulo
    /// <c>Esv=</c>, dibuja la vista previa a PNG y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>esv_probe.txt</c>).
    /// </summary>
    public class CrossSkewProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static int CountText(Database db, string prefix)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var t = tr.GetObject(id, OpenMode.ForRead) as DBText;
                    if (t != null && !t.IsErased && t.TextString.StartsWith(prefix, StringComparison.Ordinal)) n++;
                }
                tr.Commit();
            }
            return n;
        }

        static void EraseAll(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) ids.Add(id);
                foreach (var id in ids) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null && !e.IsErased) e.Erase(); }
                tr.Commit();
            }
        }

        /// <summary>Primera diferencia entre dos documentos (esviaje, PK, distancia y cota a la tolerancia); null si coinciden.</summary>
        static string Diff(TraDocument a, TraDocument b, double tol)
        {
            if (a.Profiles.Count != b.Profiles.Count) return "cortes " + a.Profiles.Count + " frente a " + b.Profiles.Count;
            for (int i = 0; i < a.Profiles.Count; i++)
            {
                var p = a.Profiles[i]; var q = b.Profiles[i];
                if (Math.Abs(p.Pk - q.Pk) > 5e-4 || Math.Abs(p.Skew - q.Skew) > 5e-4) return "corte " + (i + 1) + ": PK o esviaje";
                if (p.Points.Count != q.Points.Count) return "corte " + (i + 1) + ": " + p.Points.Count + " vértices frente a " + q.Points.Count;
                for (int k = 0; k < p.Points.Count; k++)
                    if (Math.Abs(p.Points[k].Offset - q.Points[k].Offset) > tol || Math.Abs(p.Points[k].Elevation - q.Points[k].Elevation) > tol)
                        return "corte " + (i + 1) + " vértice " + (k + 1);
            }
            return null;
        }

        [CommandMethod("ITCP", "ITPRUEBAESV", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string src = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            src = Path.Combine(string.IsNullOrWhiteSpace(src) ? @"C:\REF25_Ejemplos" : src, "Ejemplo11");
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string oracleDir = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "transversales_037");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_esv_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                string eje = Path.Combine(src, "Solera.EJE"), sup = Path.Combine(src, "Solera.SUP");
                if (!File.Exists(eje) || !File.Exists(sup)) { sb.AppendLine("OMITIDO No están Solera.EJE y Solera.SUP en " + src + " (variable ITCP_EJEMPLOS)."); return; }
                Directory.CreateDirectory(tmp);
                EraseAll(db);
                var axis = CrossCommands.LoadAxisFile(eje);
                var surface = CrossCommands.LoadSurfaceOrCurrent(sup);
                string tre = Path.Combine(tmp, "a.TRE");

                // Obtener por la tabla de grupos (oráculo A de §48.1)
                var o = new CrossSkewOptions { AxisFile = eje, SurfaceFile = sup, Groups = "10,30,10,20;40,50,5,-30", Left = 30, Right = 30, OutputFile = tre };
                string m1 = CrossCommands.RunSkew(o, axis, surface, eje);
                var doc = TreFile.Read(tre);
                Check(sb, ref bad, "Obtener: seis cortes esviados (PK 10, 20, 30, 40, 45, 50)", doc.Profiles.Select(p => p.Pk).SequenceEqual(new[] { 10.0, 20, 30, 40, 45, 50 })
                    && doc.Profiles.Select(p => p.Skew).SequenceEqual(new[] { 20.0, 20, 20, -30, -30, -30 }), m1);
                string oa = oracleDir == null ? null : Path.Combine(oracleDir, "esv_a_cortar.TRE");
                if (oa != null && File.Exists(oa))
                {
                    string d = Diff(doc, TreFile.Read(oa), 0.0015);
                    Check(sb, ref bad, "Obtener: coincide con el .TRE de el programa de referencia (±1,5 mm)", d == null, d);
                }
                else sb.AppendLine("OMITIDO Comparación con el programa de referencia: falta ITCP_PRUEBAS25\\transversales_037\\esv_a_cortar.TRE");

                // Por un .TED
                string ted = Path.Combine(tmp, "g.TED");
                TedFile.Write(new[] { new SkewGroup(10, 30, 10, 20), new SkewGroup(40, 50, 5, -30) }, ted, true);
                string tre2 = Path.Combine(tmp, "b.TRE");
                CrossCommands.RunSkew(new CrossSkewOptions { Groups = "", GroupsFile = ted, Left = 30, Right = 30, OutputFile = tre2 }, axis, surface, eje);
                Check(sb, ref bad, "Obtener por un fichero .TED: el mismo resultado que por la tabla", Diff(doc, TreFile.Read(tre2), 1e-9) == null, "");

                // Validación y sobrescritura
                bool badGroups = false;
                try { CrossCommands.RunSkew(new CrossSkewOptions { Groups = "10,10,1,0", OutputFile = Path.Combine(tmp, "c.TRE") }, axis, surface, eje); } catch (InvalidOperationException ex) { badGroups = ex.Message == "ERROR: Pks incorrectos"; }
                Check(sb, ref bad, "Validación: PK final = inicial da «ERROR: Pks incorrectos»", badGroups, "");
                bool exists = false;
                try { CrossCommands.RunSkew(o, axis, surface, eje); } catch (IOException) { exists = true; }
                Check(sb, ref bad, "Un fichero existente no se sobrescribe sin la opción", exists, "");
                o.Overwrite = true;
                CrossCommands.RunSkew(o, axis, surface, eje);
                Check(sb, ref bad, "Sobrescribir deja una copia .BAK", File.Exists(Path.ChangeExtension(tre, ".BAK")), "");

                // Listar
                ListingTable t;
                string ml = CrossCommands.RunList(new CrossListOptions { TraFile = tre, Pk = -1 }, out t);
                Check(sb, ref bad, "Listar: seis filas P.K./Esviaje", t.Rows.Count == 6 && t.Columns.Count == 2 && Convert.ToDouble(t.Rows[3][1]) == -30, ml);

                // Dibujar con el rótulo Esv=
                int e0 = CountText(db, "Esv=");
                string md = CrossDrawCommands.RunDraw(new CrossDrawCadOptions { TraFile = tre, AxisFile = eje, Title = "PRB-ESV", ShowSkew = true }, new XYZ(0, 0, 0));
                Check(sb, ref bad, "Dibujar un .TRE: seis rótulos Esv= con el esviaje de cada corte", CountText(db, "Esv=") - e0 == 6 && CountText(db, "Esv=-30") >= 3 && CountText(db, "Esv=20") >= 3, md);

                // Vista previa a PNG
                foreach (var ty in new[] { typeof(CrossSkewOptions), typeof(CrossDrawCadOptions) })
                {
                    string png = Path.Combine(outDir, "esv_preview_" + ty.Name + ".png");
                    bool okp = false;
                    try
                    {
                        var pv = Previews.For(ty);
                        object opt = Activator.CreateInstance(ty);
                        if (opt is CrossSkewOptions) ((CrossSkewOptions)opt).Groups = "10,30,10,20;40,50,5,-30";
                        if (opt is CrossDrawCadOptions) ((CrossDrawCadOptions)opt).ShowSkew = true;
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), opt);
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(png);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa de " + ty.Name, okp, png);
                }

                var st = AppSettings.Current.Transversales;
                Check(sb, ref bad, "Ajustes: la sección Transversales incluye las opciones de ITTRAESVIADOS", st != null && st.Skew != null, "");
                EraseAll(db);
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
                try { File.WriteAllText(Path.Combine(outDir, "esv_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
