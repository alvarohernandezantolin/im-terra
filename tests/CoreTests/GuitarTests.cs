using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Guitarras definibles (spec 035): modelo, fichero propio e importación del .GTR de referencia.</summary>
    static partial class Program
    {
        /// <summary>T1.1 (RF-1): catálogo, orden y plantillas.</summary>
        static void TestGuitarModel()
        {
            Check(GuitarDefinition.Catalog.Select(c => c.Type).Distinct().Count() == GuitarDefinition.Catalog.Count, "catálogo sin tipos repetidos");
            var refData = GuitarDefinition.Template(RefProgram.CodeLower);
            Check(refData != null && refData.Elements.Select(e => e.Type).SequenceEqual(new[] { GuitarElementType.Slopes, GuitarElementType.CutRed, GuitarElementType.FillRed, GuitarElementType.Grade,
                GuitarElementType.Terrain, GuitarElementType.OriginDistance, GuitarElementType.PartialDistance }), "plantilla de referencia: orden de referencia");
            var dt = GuitarDefinition.Template("Doster");
            Check(dt.Elements.Count == 3 && dt.Elements[1].Type == GuitarElementType.Terrain && dt.Elements[1].Second && !dt.Elements[0].Second, "Doster: segundo terreno");
            Check(GuitarDefinition.Templates().Count == 6, "seis plantillas de referencia");
            Check(GuitarDefinition.LegacyTemplates().Count == 2 && GuitarDefinition.Template("IMTerra-longitudinal").Legacy == "longitudinal" && GuitarDefinition.Template("IMTerra-transversal").Legacy == "transversal" && GuitarDefinition.Templates().All(t => t.Legacy == ""), "dos guitarras propias marcadas como heredadas (RF-6)");
            Check(GuitarFile.Parse(GuitarFile.Write(GuitarDefinition.Template("IMTerra-longitudinal"))).Legacy == "longitudinal", "la marca heredada pasa por el fichero");
            Check(GuitarDefinition.Template(RefProgram.Code) != null && GuitarDefinition.Template("nada") == null, "búsqueda de plantilla sin distinguir mayúsculas");
            Check(GuitarDefinition.Entry(GuitarElementType.Slopes).NeedsGrade && !GuitarDefinition.Entry(GuitarElementType.Terrain).NeedsGrade, "las pendientes necesitan rasante");
            Check(GuitarDefinition.Entry(GuitarElementType.Curvature).NeedsAxis, "la curvatura necesita eje");
            Check(GuitarDefinition.Entry(GuitarElementType.Codes).Cross && !GuitarDefinition.Entry(GuitarElementType.Codes).Longitudinal, "códigos solo en transversales");
            Check(GuitarDefinition.NewElement(GuitarElementType.FillRed).Title == "Cotas Rojas Terraplen", "título sin tilde como la referencia");
            Check(refData.Active.Count() == 7, "elementos activos");
            var c = refData.Clone(); c.Elements[0].Title = "X";
            Check(refData.Elements[0].Title == "Pendientes", "Clone no comparte elementos");
        }

        /// <summary>T1.2 (RF-2): ida y vuelta del .ITGTR y errores.</summary>
        static void TestGuitarFile()
        {
            foreach (var t in GuitarDefinition.Templates())
            {
                var back = GuitarFile.Parse(GuitarFile.Write(t));
                Check(GuitarFile.Write(back) == GuitarFile.Write(t) && back.Elements.Count == t.Elements.Count, "ida y vuelta de la plantilla " + t.Name);
            }
            var g = GuitarDefinition.Template(RefProgram.CodeLower);
            g.Name = "Mi guitarra"; g.HScale = 500; g.Frame = true; g.Elements[2].Decimals = 2; g.Elements[4].Text = "a\tb"; g.Elements[1].Enabled = false; g.Elements[1].Color = 3;
            var r = GuitarFile.Parse(GuitarFile.Write(g));
            Check(r.Name == "Mi guitarra" && r.HScale == 500 && r.Frame && r.Elements[2].Decimals == 2 && !r.Elements[1].Enabled && r.Elements[1].Color == 3 && r.Elements[4].Text == "a b", "campos de la guitarra");
            string path = Path.Combine(Path.GetTempPath(), "t035.ITGTR");
            GuitarFile.Save(path, g);
            Check(GuitarFile.Load(path).Elements.Count == 7, "guardar y cargar de disco");
            File.Delete(path);
            Check(ThrowsFormat(() => GuitarFile.Parse("otra cosa")), "cabecera incorrecta");
            Check(ThrowsFormat(() => GuitarFile.Parse("ITGTR 1\nelement=Terrain\t1")), "elemento incompleto");
            Check(ThrowsFormat(() => GuitarFile.Parse("ITGTR 1\nelement=Nada\t0\t16\t3\t1\t7\tT\t\t")), "tipo desconocido");
            Check(ThrowsFormat(() => GuitarFile.Parse("ITGTR 1\nscales=a;b;c")), "escala no numérica");
            Check(GuitarFile.Parse("ITGTR 1\nfutura=1\nname=Z").Name == "Z", "clave futura ignorada");
        }

        /// <summary>T1.3 (RF-3, RNF-3): importación de los .GTR de referencia y casos corruptos.</summary>
        static void TestGtrImport()
        {
            // Casos corruptos (sin ficheros)
            Check(ThrowsFormat(() => GuitarFile.ImportGtr(new byte[10], "x")), "fichero demasiado corto");
            var bad = new byte[640 + 1096 * 2]; BitConverter.GetBytes(5).CopyTo(bad, 636);
            Check(ThrowsFormat(() => GuitarFile.ImportGtr(bad, "x")), "n no cuadra con el tamaño");
            var rnd = new Random(7); var junk = new byte[640 + 1096 * 3]; rnd.NextBytes(junk); BitConverter.GetBytes(3).CopyTo(junk, 636);
            var rj = GuitarFile.ImportGtr(junk, "j");
            Check(rj.Guitar.Elements.Count == 3 && rj.Guitar.Elements.All(e => e.Type == GuitarElementType.Unsupported || e.Type != 0), "basura con tamaño correcto: elementos no soportados, sin excepción");
            Check(rj.Warnings.Count >= 1, "la basura avisa");

            string dir = RefProgram.InstallX86 + @"\Config\es\guitarras";
            if (!Directory.Exists(dir)) { Console.WriteLine("  (sin guitarras de referencia en este equipo: se omiten)"); return; }
            Func<string, GuitarDefinition> imp = f => GuitarFile.ImportGtr(Path.Combine(dir, f)).Guitar;
            Func<GuitarDefinition, GuitarElementType[]> types = g => g.Elements.Select(e => e.Type).ToArray();
            var T = GuitarElementType.Terrain; var O = GuitarElementType.OriginDistance; var P = GuitarElementType.PartialDistance; var G = GuitarElementType.Grade;
            Check(types(imp("simple.GTR")).SequenceEqual(new[] { T, O, P }), "simple.GTR");
            Check(types(imp(RefProgram.CodeLower + ".GTR")).SequenceEqual(types(GuitarDefinition.Template(RefProgram.CodeLower))), "plantilla .GTR de referencia");
            var dt = imp("Doster.gtr"); Check(types(dt).SequenceEqual(new[] { T, T, O }) && dt.Elements[1].Second && !dt.Elements[0].Second, "Doster.gtr: segundo terreno");
            var dr = imp("Dosras.gtr"); Check(types(dr).SequenceEqual(new[] { G, G, O }) && dr.Elements[1].Second && !dr.Elements[0].Second, "Dosras.gtr: segunda rasante");
            Check(types(imp("chile.GTR")).SequenceEqual(types(GuitarDefinition.Template("chile"))), "chile.GTR");
            Check(types(imp("colombia.GTR")).SequenceEqual(types(GuitarDefinition.Template("colombia"))), "colombia.GTR");
            var el = GuitarFile.ImportGtr(Path.Combine(dir, "electrica.GTR"));
            Check(el.Guitar.Elements.Count == 5 && el.Guitar.Elements.Count(e => e.Type == GuitarElementType.Unsupported) == 2 && el.Warnings.Count >= 2, "electrica.GTR: apoyos y altura libre no soportados");
            var tu = GuitarFile.ImportGtr(Path.Combine(dir, "tuberia.GTR"));
            Check(tu.Guitar.Elements.Count == 5 && tu.Guitar.Elements[0].Type == GuitarElementType.Unsupported && tu.Guitar.Elements[0].SourceName.Contains("Tramos"), "tuberia.GTR: tramos no soportado");
            var refData = imp(RefProgram.CodeLower + ".GTR"); Check(refData.HScale == 1000 && refData.VScale == 500 && refData.CurvatureScale == 100, "escalas de la plantilla .GTR de referencia");
            Check(imp("Doster.gtr").VScale == 100, "escala vertical de Doster");
            Check(refData.Elements[0].RowHeight == 6 && refData.Elements.Skip(1).All(e => e.RowHeight == 16), "alto de fila: 6 en pendientes y 16 en las demás (el doble del valor del fichero)");
        }
    }
}
